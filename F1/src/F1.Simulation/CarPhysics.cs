namespace F1.Simulation;

/// <summary>
/// Suavizador progresivo de dirección para teclado (flechas / WASD):
/// evita saltos binarios ±1 en un solo fotograma manteniendo respuesta rápida al soltar o contravolantear.
/// </summary>
public sealed class KeyboardSteeringSmoother
{
    public const double RampInRatePerSec = 3.4;
    public const double SelfCenterRatePerSec = 7.5;
    public const double CounterSteerRatePerSec = 8.5;

    private double _linearSteer;

    public double CurrentSteer => ApplyResponseCurve(_linearSteer);

    public double Update(double rawTarget, double dt)
    {
        double target = Math.Clamp(rawTarget, -1.0, 1.0);
        if (dt <= 0.0)
        {
            return CurrentSteer;
        }

        double rate;
        if (Math.Abs(target) < 1e-4)
        {
            rate = SelfCenterRatePerSec;
        }
        else if (target * _linearSteer < 0.0)
        {
            rate = CounterSteerRatePerSec;
        }
        else
        {
            rate = RampInRatePerSec;
        }

        double maxDelta = rate * dt;
        double delta = target - _linearSteer;
        if (Math.Abs(delta) <= maxDelta)
        {
            _linearSteer = target;
        }
        else
        {
            _linearSteer += Math.Sign(delta) * maxDelta;
        }

        _linearSteer = Math.Clamp(_linearSteer, -1.0, 1.0);
        return CurrentSteer;
    }

    public void Reset() => _linearSteer = 0.0;

    private static double ApplyResponseCurve(double s)
    {
        double abs = Math.Abs(s);
        return Math.Sign(s) * (0.45 * abs + 0.55 * abs * abs);
    }
}

/// <summary>
/// Física 2D top-down Pacejka-lite con carga aerodinámica v², densidad por altitud,
/// ventana térmica y desgaste de 5 compuestos, MGU-K ERS, DRS, rebufo y pit limiter.
/// </summary>
public static class CarPhysics
{
    public const double CarMassBaseKg = 798.0;
    public const double Gravity = 9.81;
    public const double BaseDragCoeff = 0.62;
    public const double BaseDownforceCoeff = 1.85;
    public const double DrsDragMultiplier = 0.72;
    public const double SlipstreamDragMultiplier = 0.84;
    public const double PitSpeedLimitKmh = 80.0;
    public const double MaxSteerAngleRad = 0.48;
    public const double WheelbaseM = 3.6;

    // Velocidades máximas aproximadas por marcha (km/h)
    private static readonly double[] GearShiftSpeedsKmh = { 0, 92, 134, 174, 212, 248, 282, 316, 365 };

    public static double ComputeDownforceN(double speedMs, double airDensityRatio, double aeroRating = 1.0)
    {
        double rho = 1.225 * airDensityRatio;
        return 0.5 * rho * BaseDownforceCoeff * aeroRating * speedMs * speedMs;
    }

    public static double ComputeDragN(
        double speedMs,
        double airDensityRatio,
        bool drsActive,
        bool inSlipstream)
    {
        double rho = 1.225 * airDensityRatio;
        double cd = BaseDragCoeff;
        if (drsActive)
        {
            cd *= DrsDragMultiplier;
        }
        if (inSlipstream)
        {
            cd *= SlipstreamDragMultiplier;
        }
        return 0.5 * rho * cd * speedMs * speedMs;
    }

    public static double ComputeThermalFactor(TireSpec spec, double tempC)
    {
        if (tempC >= spec.OptimalTempMinC && tempC <= spec.OptimalTempMaxC)
        {
            return 1.0;
        }
        double dist = tempC < spec.OptimalTempMinC
            ? spec.OptimalTempMinC - tempC
            : tempC - spec.OptimalTempMaxC;
        return Math.Clamp(1.0 - dist * 0.0085, 0.70, 1.0);
    }

    public static double ComputeWearFactor(double wear)
    {
        // Degradación progresiva con caída notable ("cliff") por encima de 75%
        double w = Math.Clamp(wear, 0.0, 100.0);
        if (w <= 65.0)
        {
            return 1.0 - w * 0.0028;
        }
        return Math.Clamp(0.818 - (w - 65.0) * 0.0115, 0.42, 0.818);
    }

    public static double ComputeWetGripMultiplier(TireSpec spec, double wetness)
    {
        double w = Math.Clamp(wetness, 0.0, 1.0);
        if (w < 0.08)
        {
            // En seco, los neumáticos de lluvia se sobrecalientan y tienen menos agarre
            return spec.IsWetCompound ? 0.82 : 1.0;
        }

        if (!spec.IsWetCompound)
        {
            // Hidroplaneo severo en slicks sobre pista mojada
            double target = spec.WetGripFactor;
            return Math.Clamp(1.0 - w * (1.0 - target) * 1.15, 0.28, 1.0);
        }

        if (spec.Compound == TireCompound.Intermediate)
        {
            // Óptimo en lluvia ligera (wetness ~0.35-0.65)
            return w < 0.72 ? spec.WetGripFactor : spec.WetGripFactor - (w - 0.72) * 0.45;
        }

        // Wet extremo: rinde al máximo con pista empapada
        return w < 0.35 ? 0.86 : Math.Min(spec.WetGripFactor, 0.90 + w * 0.22);
    }

    public static double ComputeTireGrip(CarState car, double wetness)
    {
        var spec = TireCatalog.Get(car.Compound);
        double wearFactor = ComputeWearFactor(car.AverageWear);
        double tempFactor = ComputeThermalFactor(spec, car.AverageTempC);
        double wetFactor = ComputeWetGripMultiplier(spec, wetness);
        return spec.BaseGrip * wearFactor * tempFactor * wetFactor;
    }

    public static (int Gear, double Rpm) ComputeGearAndRpm(double speedKmh)
    {
        double s = Math.Max(0.0, speedKmh);
        int gear = 1;
        for (int g = 1; g <= 8; g++)
        {
            if (s <= GearShiftSpeedsKmh[g] || g == 8)
            {
                gear = g;
                break;
            }
        }

        double low = GearShiftSpeedsKmh[gear - 1];
        double high = GearShiftSpeedsKmh[gear];
        double frac = high > low ? Math.Clamp((s - low) / (high - low), 0.0, 1.0) : 0.0;
        double rpm = gear == 1 && s < 25.0
            ? 4200.0 + (s / 25.0) * 3200.0
            : 8200.0 + frac * 4300.0;
        rpm = Math.Clamp(rpm, 4000.0, 12500.0);
        return (gear, rpm);
    }

    public static void Step(
        CarState car,
        DriverInput input,
        CircuitDefinition circuit,
        TrackSpline spline,
        double wetness,
        RaceFlag flag,
        bool canMove,
        double dt)
    {
        if (dt <= 0.0)
        {
            return;
        }

        if (!canMove)
        {
            car.Velocity = Vec2.Zero;
            car.SpeedKmh = 0.0;
            car.SlipAngleDeg = 0.0;
            car.Throttle = Math.Clamp(input.Throttle, 0.0, 1.0);
            car.Brake = 1.0;
            car.Gear = 1;
            car.Rpm = 4200.0 + car.Throttle * 5800.0;
            return;
        }

        // Si está detenido en su box realizando el cambio de neumáticos
        if (car.PitTimer > 0.0)
        {
            car.Velocity = Vec2.Zero;
            car.SpeedKmh = 0.0;
            car.SlipAngleDeg = 0.0;
            car.Gear = 1;
            car.Rpm = 4100.0;
            car.DrsActive = false;
            return;
        }

        double throttle = Math.Clamp(input.Throttle, 0.0, 1.0);
        double brake = Math.Clamp(input.Brake, 0.0, 1.0);
        double steer = Math.Clamp(input.Steer, -1.0, 1.0);
        car.Throttle = throttle;
        car.Brake = brake;
        car.Steer = steer;

        // Bandera amarilla / VSC / Safety Car limitan velocidad
        double flagSpeedCapKmh = flag switch
        {
            RaceFlag.Vsc => 205.0,
            RaceFlag.SafetyCar => 145.0,
            RaceFlag.Yellow => 230.0,
            _ => double.MaxValue
        };

        // Activar DRS solo si está disponible y la bandera/clima lo permiten
        bool drsAllowedByConditions = wetness < 0.25 && flag is RaceFlag.Green or RaceFlag.Blue && !car.InPitLane;
        bool wantDrs = input.RequestDrs || car.DrsRequested;
        car.DrsActive = car.DrsAvailable && drsAllowedByConditions && wantDrs && throttle > 0.2 && brake < 0.15;

        // ERS / MGU-K
        ErsMode activeErs = input.ErsOvertakeHold ? ErsMode.Overtake : car.ErsMode;
        double ersPowerBoost = 0.0;
        if (brake > 0.12 && car.SpeedKmh > 35.0)
        {
            // Recuperación de energía en frenada (MGU-K)
            car.ErsCharge = Math.Min(100.0, car.ErsCharge + brake * 18.0 * dt);
        }

        if (activeErs == ErsMode.Overtake && throttle > 0.4 && car.ErsCharge > 1.0 && !car.InPitLane)
        {
            double drain = 11.5 * dt;
            car.ErsCharge = Math.Max(0.0, car.ErsCharge - drain);
            ersPowerBoost = 1.0;
        }
        else if (activeErs == ErsMode.Balanced && throttle > 0.5 && car.ErsCharge > 25.0)
        {
            car.ErsCharge = Math.Max(0.0, car.ErsCharge - 2.2 * dt);
            ersPowerBoost = 0.35;
        }
        else if (activeErs == ErsMode.Build)
        {
            car.ErsCharge = Math.Min(100.0, car.ErsCharge + throttle * 3.8 * dt);
        }

        double mass = CarMassBaseKg + Math.Max(0.0, car.FuelKg);
        double airDensity = circuit.AirDensityRatio;
        var forward = Vec2.FromAngle(car.HeadingRad);
        var right = forward.PerpRight;

        double vLong = car.Velocity.Dot(forward);
        double vLat = car.Velocity.Dot(right);
        double speedMs = car.Velocity.Length;

        double downforceN = ComputeDownforceN(speedMs, airDensity, car.Team.AeroRating);
        double normalLoadN = mass * Gravity + downforceN;
        var proj = spline.ProjectPoint(car.Position);
        double halfTrack = circuit.TrackWidthM * 0.5;
        var surface = SurfaceModel.Classify(proj.LateralOffsetM, halfTrack, car.InPitLane, proj.Curvature);
        car.Surface = surface;
        double surfaceGrip = SurfaceModel.GripMultiplier(surface, wetness);
        double tireGrip = ComputeTireGrip(car, wetness) * surfaceGrip;

        // Fuerza del motor (suavizada en salida para control progresivo de marchas 1→4)
        double altitudeEngineFactor = 0.96 + 0.04 * airDensity;
        double baseEngineForce = 9600.0 * car.Team.EngineRating * altitudeEngineFactor;
        double ersForce = ersPowerBoost * 2450.0;
        // Curva de par decreciente a alta velocidad + rampa progresiva de tracción en arrancada
        double speedTaper = Math.Clamp(1.0 - Math.Max(0.0, speedMs - 25.0) / 145.0, 0.38, 1.0);
        double launchFactor = Math.Clamp(0.66 + (speedMs / 34.0) * 0.34, 0.66, 1.0);
        double slipstreamBoost = (car.InSlipstream && !car.InPitLane && speedMs > 25.0) ? 1.045 : 1.0;
        double driveForce = throttle * (baseEngineForce * speedTaper * launchFactor * slipstreamBoost + ersForce);

        // Frenada hidráulica + regeneración
        double brakeForce = brake * Math.Min(normalLoadN * tireGrip * 1.45, 29500.0);

        // Resistencia aerodinámica + rodadura
        double dragN = ComputeDragN(speedMs, airDensity, car.DrsActive, car.InSlipstream);
        double rollingN = 165.0 + mass * 0.14;

        double fLong = driveForce - Math.Sign(vLong == 0 ? 1 : vLong) * (dragN + rollingN);
        bool reversing = false;
        if (brake > 0.0)
        {
            if (vLong <= 0.45 && brake > 0.5 && throttle < 0.1)
            {
                // Marcha atrás suave para despegarse si queda detenido contra una barrera
                fLong = -4200.0;
                reversing = true;
            }
            else if (Math.Abs(vLong) > 0.4)
            {
                fLong -= Math.Sign(vLong) * brakeForce;
            }
            else
            {
                vLong = 0.0;
            }
        }

        // Dirección y modelo Pacejka-lite de ángulo de deriva lateral (con asistencia de giro a baja velocidad)
        bool manoeuvring = Math.Abs(vLong) < 6.0 && Math.Abs(steer) > 0.05 && (throttle > 0.05 || brake > 0.05);
        double effectiveSteerV = manoeuvring
            ? (vLong < -0.1 ? -1.0 : 1.0) * Math.Max(Math.Abs(vLong), 5.5)
            : vLong;
        double speedFactor = manoeuvring
            ? Math.Clamp(Math.Max(speedMs, 5.5) / 18.0, 0.32, 1.0)
            : Math.Clamp(speedMs / 18.0, 0.15, 1.0);
        double highSpeedSteerLimit = Math.Clamp(1.0 - speedMs / 95.0, 0.24, 1.0);
        // Daño en el alerón delantero provoca subviraje leve
        double wingHealth = Math.Clamp(car.FrontWingHealth, 0.0, 1.0);
        double wingSteerFactor = 0.78 + 0.22 * wingHealth;
        double steerAngle = steer * MaxSteerAngleRad * highSpeedSteerLimit * wingSteerFactor;
        double angularVel = (effectiveSteerV / WheelbaseM) * Math.Tan(steerAngle) * (0.85 + 0.15 * tireGrip);
        double maxYawRate = Math.Clamp(2.45 - (speedMs / 95.0) * 1.25, 1.15, 2.45) * speedFactor * wingSteerFactor;
        angularVel = Math.Clamp(angularVel, -maxYawRate, maxYawRate);
        car.HeadingRad += angularVel * dt;

        forward = Vec2.FromAngle(car.HeadingRad);
        right = forward.PerpRight;

        // Reproyectar velocidad en el marco del chasis actualizado
        vLong = car.Velocity.Dot(forward) + (fLong / mass) * dt;
        vLat = car.Velocity.Dot(right);

        // Ángulo de deriva (slip angle)
        double slipRad = Math.Abs(vLong) > 1.5 ? Math.Atan2(vLat, Math.Abs(vLong)) : 0.0;
        double maxLatGrip = normalLoadN * tireGrip * 1.18;
        // Pacejka-lite: sin(1.5 * atan(8 * slip))
        double pacejka = Math.Sin(1.45 * Math.Atan(7.5 * Math.Abs(slipRad)));
        double fLatMag = Math.Min(maxLatGrip * 1.15, maxLatGrip * pacejka);
        double latDamp = vLat == 0.0 ? 0.0 : -Math.Sign(vLat) * fLatMag;
        vLat += (latDamp / mass) * dt;

        // Evitar oscilaciones laterales numéricas en baja velocidad y dar sobreviraje controlable al acelerar en curva
        if (Math.Abs(vLat) < 0.08 && Math.Abs(steer) < 0.05)
        {
            vLat = 0.0;
        }
        else
        {
            double latDampRate = (throttle > 0.7 && Math.Abs(steer) > 0.45 && speedMs > 18.0) ? 5.0 : 6.8;
            vLat *= Math.Clamp(1.0 - (latDampRate * tireGrip) * dt, 0.0, 1.0);
        }

        // Frenar fuera de pista (escapatorias de grava/hierba) sin atascar el coche
        bool offTrack = SurfaceModel.IsOffTrack(surface);
        if (offTrack)
        {
            double cruiseMs = surface == SurfaceType.Gravel ? 22.0 : 17.0;
            double resist = SurfaceModel.ExtraResistance(surface);
            if (vLong > cruiseMs)
            {
                vLong -= (vLong - cruiseMs) * Math.Clamp(resist * dt, 0.0, 0.35);
            }
            vLat *= Math.Clamp(1.0 - 2.0 * dt, 0.5, 1.0);
            car.OffTrackSeconds += dt;
            if (car.SpeedKmh < 25.0 && !reversing) car.StuckSeconds += dt; else car.StuckSeconds = 0.0;
        }
        else
        {
            car.OffTrackSeconds = 0.0;
            car.StuckSeconds = 0.0;
        }

        // Recuperación suave: nunca se queda atascado fuera de pista (no interrumpe marcha atrás manual)
        if (!car.InPitLane && !reversing && (car.StuckSeconds > 1.6 || car.OffTrackSeconds > 7.0))
        {
            car.Recovering = true;
        }
        if (car.Recovering && !(reversing && car.StuckSeconds < 3.0))
        {
            double targetLat = Math.Sign(proj.LateralOffsetM) * Math.Max(0.0, halfTrack - 2.5);
            double err = proj.LateralOffsetM - targetLat;
            double pull = Math.Clamp(Math.Abs(err), 0.0, 6.0);
            car.Position -= proj.Normal * (Math.Sign(err) * pull * Math.Min(1.0, 1.4 * dt));
            double yawDiff = NormalizeAngle(proj.Tangent.AngleRad - car.HeadingRad);
            car.HeadingRad += yawDiff * Math.Clamp(3.0 * dt, 0.0, 0.3);
            double crawl = 14.0;
            if (vLong < crawl) vLong += 9.0 * dt;
            vLat *= Math.Clamp(1.0 - 4.0 * dt, 0.0, 1.0);
            if (Math.Abs(err) < 0.6 && Math.Abs(yawDiff) < 0.35)
            {
                car.Recovering = false;
                car.OffTrackSeconds = 0.0;
                car.StuckSeconds = 0.0;
            }
        }

        // Pit limiter & banderas (con ligero bono de velocidad punta por rebufo)
        double baseTopSpeedKmh = (car.InSlipstream ? 386.0 : 372.0) * (1.0 - 0.12 * Math.Clamp(car.BodyDamage, 0.0, 1.0));
        double maxSpeedKmh = car.InPitLane ? PitSpeedLimitKmh : Math.Min(baseTopSpeedKmh, flagSpeedCapKmh);
        double maxSpeedMs = maxSpeedKmh / 3.6;
        if (vLong > maxSpeedMs)
        {
            vLong = car.InPitLane ? Math.Max(maxSpeedMs, vLong - 24.0 * dt) : maxSpeedMs;
        }
        if (reversing || vLong < 0.0)
        {
            double minReverseMs = (reversing || (brake > 0.5 && throttle < 0.1)) ? -7.0 : 0.0;
            if (vLong < minReverseMs)
            {
                vLong = minReverseMs;
            }
        }

        car.Velocity = forward * vLong + right * vLat;
        car.Position += car.Velocity * dt;

        // Barrera exterior deslizante: contiene el vehículo dentro de la escapatoria sin dejarlo pegado
        if (!car.InPitLane)
        {
            var postProj = spline.ProjectPoint(car.Position);
            double barrierDist = halfTrack + 9.5;
            double absLat = Math.Abs(postProj.LateralOffsetM);
            if (absLat > barrierDist)
            {
                double side = Math.Sign(postProj.LateralOffsetM);
                car.Position = postProj.ClosestPoint + postProj.Normal * (side * (barrierDist - 0.15));

                double outComp = car.Velocity.Dot(postProj.Normal) * side;
                if (outComp > 0.0)
                {
                    car.Velocity -= postProj.Normal * (side * outComp);
                    // Pequeño rebote elástico hacia adentro para evitar rozamiento perpetuo contra el borde
                    double bounce = Math.Min(outComp * 0.12, 1.2);
                    car.Velocity -= postProj.Normal * (side * bounce);
                    if (outComp > 8.0)
                    {
                        double impactDamp = Math.Clamp(1.0 - Math.Min(outComp - 8.0, 20.0) * 0.006, 0.88, 1.0);
                        car.Velocity *= impactDamp;
                        double wingDamage = Math.Clamp((outComp - 8.0) * 0.012, 0.02, 0.18);
                        car.FrontWingHealth = Math.Clamp(car.FrontWingHealth - wingDamage, 0.0, 1.0);
                        car.BodyDamage = Math.Clamp(car.BodyDamage + wingDamage * 0.6, 0.0, 1.0);
                        car.ImpactFlash = 1.0;
                    }
                }

                // Fricción tangencial dependiente de dt (no mata la velocidad exponencialmente por frame)
                double scrapeDrag = Math.Clamp(1.0 - 0.9 * dt, 0.88, 1.0);
                double tangSpeed = car.Velocity.Dot(postProj.Tangent);
                double normSpeed = car.Velocity.Dot(postProj.Normal);
                car.Velocity = postProj.Tangent * (tangSpeed * scrapeDrag) + postProj.Normal * normSpeed;
            }

            // Deflexión suave del morro hacia la dirección de la pista si roza la barrera apuntando afuera
            if (absLat > barrierDist - 0.5)
            {
                double side = Math.Sign(postProj.LateralOffsetM);
                double noseOut = Vec2.FromAngle(car.HeadingRad).Dot(postProj.Normal) * side;
                if (noseOut > 0.05)
                {
                    double diff = NormalizeAngle(postProj.Tangent.AngleRad - car.HeadingRad);
                    double deflectRate = noseOut > 0.4 ? 10.0 : 5.5;
                    car.HeadingRad += diff * Math.Clamp(deflectRate * dt, 0.0, 0.35);
                }
            }

            // Límite anti-trompo en movimiento (>15 km/h) para evitar quedar en sentido contrario en Arcade 3D
            if (car.Velocity.Length * 3.6 > 15.0)
            {
                double yawErr = NormalizeAngle(car.HeadingRad - postProj.Tangent.AngleRad);
                const double maxYawRad = 1.31; // ~75°
                if (Math.Abs(yawErr) > maxYawRad)
                {
                    car.HeadingRad = postProj.Tangent.AngleRad + Math.Sign(yawErr) * maxYawRad;
                }
            }
        }

        car.ImpactFlash = Math.Max(0.0, car.ImpactFlash - 2.5 * dt);
        car.SpeedKmh = car.Velocity.Length * 3.6;
        car.SlipAngleDeg = Math.Abs(slipRad * 180.0 / Math.PI);

        var (gear, rpm) = ComputeGearAndRpm(car.SpeedKmh);
        car.Gear = gear;
        car.Rpm = rpm;

        // Consumo de combustible (kg/s)
        if (!car.InPitLane)
        {
            car.FuelKg = Math.Max(0.5, car.FuelKg - (0.012 + 0.028 * throttle) * dt);
        }

        // Desgaste y temperatura por rueda
        UpdateTires(car, circuit, wetness, Math.Abs(slipRad), throttle, brake, steer, offTrack, dt);
    }

    private static void UpdateTires(
        CarState car,
        CircuitDefinition circuit,
        double wetness,
        double slipRad,
        double throttle,
        double brake,
        double steer,
        bool offTrack,
        double dt)
    {
        var spec = TireCatalog.Get(car.Compound);
        double speedNorm = Math.Clamp(car.SpeedKmh / 280.0, 0.0, 1.3);
        double loadStress = 0.25 + speedNorm * 0.55 + Math.Abs(steer) * 0.65 + slipRad * 3.8 + brake * 0.55 + throttle * 0.25;
        double surfaceFactor = offTrack ? 1.85 : 1.0;
        double driverMgmt = 1.0 / Math.Clamp(car.Profile.TireManagementSkill, 0.78, 1.15);
        double wearBase = spec.WearRatePerSec * loadStress * surfaceFactor * driverMgmt * 0.28 * dt;

        // Transferencia de carga lateral (mayor desgaste en neumáticos exteriores)
        double leftBias = steer > 0 ? 1.18 : 0.88;
        double rightBias = steer < 0 ? 1.18 : 0.88;
        double frontBias = brake > 0.2 ? 1.24 : 0.96;
        double rearBias = throttle > 0.5 ? 1.22 : 0.95;

        // Pista seca calienta más; lluvia enfría los slicks y mantiene los de lluvia
        double ambientTemp = wetness > 0.2 ? 62.0 : 88.0;
        double heatGain = (throttle * 4.2 + brake * 7.8 + slipRad * 26.0 + Math.Abs(steer) * 5.2) * (spec.IsWetCompound ? 0.65 : 1.0);
        if (spec.IsWetCompound && wetness < 0.08)
        {
            heatGain += 12.0 * speedNorm; // Sobrecalentamiento de lluvia en seco
        }
        double targetTemp = ambientTemp + heatGain * 2.2 - wetness * (spec.IsWetCompound ? 6.0 : 18.0);
        double tempRate = 0.22 * dt;

        car.FL.Wear = Math.Clamp(car.FL.Wear + wearBase * leftBias * frontBias, 0.0, 100.0);
        car.FR.Wear = Math.Clamp(car.FR.Wear + wearBase * rightBias * frontBias, 0.0, 100.0);
        car.RL.Wear = Math.Clamp(car.RL.Wear + wearBase * leftBias * rearBias, 0.0, 100.0);
        car.RR.Wear = Math.Clamp(car.RR.Wear + wearBase * rightBias * rearBias, 0.0, 100.0);

        foreach (var w in car.Wheels)
        {
            w.TempC += (targetTemp - w.TempC) * tempRate;
            w.TempC = Math.Clamp(w.TempC, 30.0, 138.0);
        }

        _ = circuit;
    }

    private static double NormalizeAngle(double rad)
    {
        while (rad > Math.PI) rad -= Math.PI * 2.0;
        while (rad < -Math.PI) rad += Math.PI * 2.0;
        return rad;
    }
}
