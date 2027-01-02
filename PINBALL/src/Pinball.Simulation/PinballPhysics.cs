namespace Pinball.Simulation;

/// <summary>
/// Rutinas puras de física 2D de Pinball diseñadas para sub-stepping fijo a 240 Hz.
/// </summary>
public static class PinballPhysics
{
    public const double FixedStepSeconds = 1.0 / 240.0;

    public static Vec2 ClosestPointOnSegment(Vec2 point, Vec2 a, Vec2 b, out double t)
    {
        Vec2 ab = b - a;
        double lenSq = ab.LengthSquared;
        if (lenSq < 1e-12)
        {
            t = 0.0;
            return a;
        }
        t = Math.Clamp((point - a).Dot(ab) / lenSq, 0.0, 1.0);
        return a + ab * t;
    }

    public static void StepFlipper(FlipperState flipper, double dt, bool disabledByTilt)
    {
        double target = (flipper.IsPressed && !disabledByTilt) ? flipper.ActiveAngle : flipper.RestAngle;
        double diff = target - flipper.CurrentAngle;
        double maxSpeed = (flipper.IsPressed && !disabledByTilt) ? flipper.UpSpeed : flipper.DownSpeed;
        double maxDelta = maxSpeed * dt;

        if (Math.Abs(diff) <= maxDelta)
        {
            flipper.AngularVelocity = dt > 1e-9 ? diff / dt : 0.0;
            flipper.CurrentAngle = target;
        }
        else
        {
            double step = Math.Sign(diff) * maxDelta;
            flipper.CurrentAngle += step;
            flipper.AngularVelocity = step / dt;
        }
    }

    public static bool ResolveBallVsSegment(BallState ball, WallSegment seg, out Vec2 normal, out double impactSpeed)
    {
        normal = Vec2.Zero;
        impactSpeed = 0.0;

        Vec2 closest = ClosestPointOnSegment(ball.Position, seg.A, seg.B, out _);
        Vec2 delta = ball.Position - closest;
        double distSq = delta.LengthSquared;
        double radius = ball.Radius;

        if (distSq >= radius * radius)
        {
            return false;
        }

        // Lógica de compuerta unidireccional (ej. salida del carril del émbolo)
        if (seg.OneWayNormal.HasValue)
        {
            Vec2 allowed = seg.OneWayNormal.Value.Normalized();
            double velAlongAllowed = ball.Velocity.Dot(allowed);
            // Si la bola se mueve hacia el lado permitido (saliendo), dejar pasar
            if (velAlongAllowed >= -5.0)
            {
                return false;
            }
            // Solo bloquear si el centro de la bola está del lado del playfield (bloqueando reentrada)
            double side = (ball.Position - seg.A).Dot(allowed);
            if (side < -radius * 0.45)
            {
                return false;
            }
            normal = allowed;
            double dist = Math.Sqrt(distSq);
            double penetration = radius - Math.Max(0.0, (ball.Position - closest).Dot(allowed));
            if (penetration > 0.0)
            {
                ball.Position += normal * Math.Max(penetration, radius - dist);
            }
        }
        else
        {
            double dist = Math.Sqrt(distSq);
            if (dist > 1e-9)
            {
                normal = delta / dist;
            }
            else
            {
                Vec2 segDir = (seg.B - seg.A).Normalized();
                normal = new Vec2(-segDir.Y, segDir.X);
            }
            double penetration = radius - dist;
            ball.Position += normal * penetration;
        }

        double vn = ball.Velocity.Dot(normal);
        if (vn < 0.0)
        {
            impactSpeed = -vn;
            double restitution = seg.Restitution;
            // Evitar micro-rebotes infinitos en superficies planas lentas
            if (impactSpeed < 22.0)
            {
                restitution = 0.0;
            }
            ball.Velocity -= normal * ((1.0 + restitution) * vn);
            // Evitar que la bola quede equilibrada verticalmente sobre la punta de un poste
            if (impactSpeed < 22.0 && normal.Y < -0.94 && Math.Abs(normal.X) < 0.12 && Math.Abs(ball.Velocity.X) < 12.0)
            {
                double pushSign = Math.Abs(delta.X) >= 1e-4 ? Math.Sign(delta.X) : (ball.Position.X < 276.0 ? 1.0 : -1.0);
                ball.Velocity = new Vec2(ball.Velocity.X + pushSign * 18.0, ball.Velocity.Y);
            }
            // Fricción tangencial leve para realismo al rodar por arcos e inlanes
            Vec2 tangent = new(-normal.Y, normal.X);
            double vt = ball.Velocity.Dot(tangent);
            ball.Velocity -= tangent * (vt * 0.004);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Colisión bola vs cápsula de flipper con velocidad angular real (ω × r) para tiros precisos
    /// y amortiguamiento suave cuando el flipper se mantiene arriba (cradling / trampa).
    /// </summary>
    public static bool ResolveBallVsFlipper(BallState ball, FlipperState flipper, double maxBallSpeed, out double impactSpeed)
    {
        impactSpeed = 0.0;
        Vec2 pivot = flipper.Pivot;
        Vec2 tip = flipper.Tip;
        Vec2 closest = ClosestPointOnSegment(ball.Position, pivot, tip, out _);
        Vec2 delta = ball.Position - closest;
        double distSq = delta.LengthSquared;
        double combinedRadius = ball.Radius + flipper.Radius;

        if (distSq >= combinedRadius * combinedRadius)
        {
            return false;
        }

        double dist = Math.Sqrt(distSq);
        Vec2 normal = dist > 1e-9
            ? delta / dist
            : new Vec2(0.0, -1.0);

        double penetration = combinedRadius - dist;
        bool isSwinging = Math.Abs(flipper.AngularVelocity) > 0.5;
        ball.Position += normal * (isSwinging ? penetration + 0.05 : penetration);

        // Brazo de palanca r desde el pivote hasta el punto de contacto Q
        Vec2 rVec = closest - pivot;
        // Velocidad superficial del flipper en coordenadas (+X derecha, +Y abajo): v = (-ω·ry, ω·rx)
        Vec2 flipperVel = new(-flipper.AngularVelocity * rVec.Y, flipper.AngularVelocity * rVec.X);

        Vec2 relVel = ball.Velocity - flipperVel;
        double vn = relVel.Dot(normal);

        if (vn < 0.0)
        {
            impactSpeed = -vn;
            bool swingingUp = Math.Abs(flipper.AngularVelocity) > 0.5 && flipperVel.Dot(normal) > 0.0;
            bool isRaisedCradle = flipper.IsPressed && Math.Abs(flipper.CurrentAngle - flipper.ActiveAngle) < 0.15;
            double restitution;
            if (swingingUp)
            {
                restitution = 0.42;
            }
            else if (isRaisedCradle)
            {
                restitution = impactSpeed < 30.0 ? 0.0 : 0.12;
            }
            else
            {
                restitution = impactSpeed < 28.0 ? 0.0 : 0.18;
            }

            ball.Velocity -= normal * ((1.0 + restitution) * vn);

            Vec2 tangent = new(-normal.Y, normal.X);
            if (swingingUp)
            {
                // Al golpear subiendo, añadir componente sutil de agarre para apuntar mejor con la punta
                double vt = relVel.Dot(tangent);
                ball.Velocity -= tangent * (vt * 0.08);
            }
            else if (isRaisedCradle)
            {
                // Cuando el flipper está levantado y quieto, amortiguar moderadamente para permitir cradle/trampa
                double vt = ball.Velocity.Dot(tangent);
                ball.Velocity -= tangent * (vt * 0.06);
            }
            else
            {
                // Flipper en reposo o bajando: fricción mínima para rodar fluidamente por gravedad hacia la salida
                double vt = ball.Velocity.Dot(tangent);
                ball.Velocity -= tangent * (vt * 0.004);
            }

            ball.Velocity = ball.Velocity.ClampedLength(maxBallSpeed);
            return true;
        }

        return false;
    }

    public static bool ResolveBallVsBumper(BallState ball, PopBumper bumper, bool activeKickers)
    {
        Vec2 delta = ball.Position - bumper.Position;
        double combined = ball.Radius + bumper.Radius;
        double distSq = delta.LengthSquared;

        if (distSq >= combined * combined)
        {
            return false;
        }

        double dist = Math.Sqrt(distSq);
        Vec2 normal = dist > 1e-9 ? delta / dist : new Vec2(0.0, -1.0);
        ball.Position = bumper.Position + normal * (combined + 0.5);

        if (activeKickers)
        {
            double outgoingSpeed = Math.Max(ball.Velocity.Length * 0.85, bumper.KickSpeed);
            ball.Velocity = normal * outgoingSpeed;
            bumper.FlashTimer = 0.22;
            return true;
        }

        // En TILT el bumper actúa como poste muerto
        double vn = ball.Velocity.Dot(normal);
        if (vn < 0.0)
        {
            ball.Velocity -= normal * (1.35 * vn);
        }
        return false;
    }

    public static bool ResolveBallVsSlingshot(BallState ball, Slingshot sling, bool activeKickers)
    {
        bool kicked = false;
        // Tres lados: A->C es la cara activa con impulso diagonal
        var activeSeg = new WallSegment(sling.A, sling.C, Restitution: activeKickers ? 0.9 : 0.45);
        if (ResolveBallVsSegment(ball, activeSeg, out Vec2 n, out _))
        {
            // Solo patear si el golpe entra por la cara activa (mismo sentido que ActiveNormal)
            if (activeKickers && n.Dot(sling.ActiveNormal) > 0.35)
            {
                Vec2 dir = sling.ActiveNormal.Normalized();
                double speed = Math.Max(ball.Velocity.Length * 0.7, sling.KickSpeed);
                ball.Velocity = dir * speed;
                sling.FlashTimer = 0.20;
                kicked = true;
            }
        }

        ResolveBallVsSegment(ball, new WallSegment(sling.A, sling.B, Restitution: 0.48), out _, out _);
        ResolveBallVsSegment(ball, new WallSegment(sling.B, sling.C, Restitution: 0.48), out _, out _);
        return kicked;
    }

    public static bool ResolveBallVsDropTarget(BallState ball, DropTarget target)
    {
        if (target.IsDown)
        {
            return false;
        }

        var seg = new WallSegment(target.A, target.B, Restitution: 0.62);
        if (ResolveBallVsSegment(ball, seg, out _, out _))
        {
            target.IsDown = true;
            target.FlashTimer = 0.30;
            return true;
        }
        return false;
    }

    public static bool ResolveBallVsBall(BallState a, BallState b, double restitution = 0.94)
    {
        if (!a.Active || !b.Active)
        {
            return false;
        }

        Vec2 delta = b.Position - a.Position;
        double minDist = a.Radius + b.Radius;
        double distSq = delta.LengthSquared;

        if (distSq >= minDist * minDist || distSq < 1e-12)
        {
            return false;
        }

        double dist = Math.Sqrt(distSq);
        Vec2 normal = delta / dist;
        double overlap = (minDist - dist) * 0.5;
        a.Position -= normal * overlap;
        b.Position += normal * overlap;

        Vec2 relVel = b.Velocity - a.Velocity;
        double vn = relVel.Dot(normal);
        if (vn >= 0.0)
        {
            return false;
        }

        // Masas iguales: impulso elástico conserva momento lineal y energía (con e <= 1)
        double impulse = -(1.0 + restitution) * vn * 0.5;
        Vec2 impulseVec = normal * impulse;
        a.Velocity -= impulseVec;
        b.Velocity += impulseVec;
        return true;
    }
}
