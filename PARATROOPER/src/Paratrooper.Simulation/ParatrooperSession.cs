namespace Paratrooper.Simulation;

public sealed class ParatrooperSession
{
    public const double ArenaWidth = 960.0;
    public const double ArenaHeight = 600.0;
    public const double GroundY = 556.0;
    public const double TurretPivotX = 480.0;
    public const double TurretPivotY = 540.0;
    public const double TurretBaseHalfWidth = 34.0;
    public const double TurretHitRadius = 26.0;
    public const double BarrelLength = 34.0;
    public const double MinBarrelAngle = -80.0;
    public const double MaxBarrelAngle = 80.0;
    public const double AimTurnRateDegreesPerSec = 155.0;

    public const double BulletSpeed = 620.0;
    public const double BulletRadius = 4.0;
    public const double FireCooldownSeconds = 0.14;
    public const double FlakBlastRadius = 72.0;

    public const double Gravity = 420.0;
    public const double ParachuteDescentSpeed = 64.0;
    public const double FatalFallHeight = 65.0;
    public const double CanopyOffsetY = -24.0;
    public const double CanopyRadius = 17.0;
    public const double BodyRadius = 12.0;
    public const double HelicopterHalfWidth = 28.0;
    public const double HelicopterHalfHeight = 14.0;
    public const double JetHalfWidth = 26.0;
    public const double JetHalfHeight = 12.0;
    public const double BombRadius = 11.0;
    public const double BombBaseSpeed = 88.0;
    public const double BombWaveSpeedStep = 7.0;
    public const double BombMaxSpeed = 135.0;
    public const double PowerUpRadius = 16.0;
    public const double LandedCrushHalfWidth = 22.0;
    public const int PyramidThreshold = 4;
    public const double PyramidDurationSeconds = 2.6;
    public const double ComboWindowSeconds = 4.0;
    public const double FlakDurationSeconds = 10.0;
    public const double DoubleCannonDurationSeconds = 10.0;

    private const int ClassicPointsShotCost = 1;
    private const int PointsHelicopter = 10;
    private const int PointsParatrooper = 5;
    private const int PointsCrushBonus = 5;
    private const int PointsJet = 30;
    private const int PointsBomb = 15;

    private readonly Random _rng;
    private readonly ParatrooperConfig _config;

    private readonly List<Bullet> _bullets = new();
    private readonly List<Helicopter> _helicopters = new();
    private readonly List<ParatrooperUnit> _paratroopers = new();
    private readonly List<JetBomber> _jets = new();
    private readonly List<BombProjectile> _bombs = new();
    private readonly List<LandedSoldier> _leftLanded = new();
    private readonly List<LandedSoldier> _rightLanded = new();
    private readonly List<PowerUpDrop> _powerUps = new();
    private readonly List<ExplosionEvent> _explosions = new();
    private readonly List<ParatrooperAudioEvent> _audioEvents = new();

    private int _nextId = 1;
    private GamePhase _phase = GamePhase.Playing;
    private int _wave = 1;
    private int _waveKills;
    private int _score;
    private int _highScore;
    private int _lives;
    private int _maxLives;
    private double _barrelAngle;
    private double _fireCooldown;
    private double _elapsedSeconds;

    private int _comboCount;
    private int _comboMultiplier = 1;
    private int _maxCombo = 1;
    private double _comboTimer;

    private bool _hasShield;
    private double _flakRemaining;
    private double _doubleCannonRemaining;

    private PyramidPhase _pyramidState = PyramidPhase.None;
    private TurretSide? _pyramidSide;
    private double _pyramidProgress;
    private readonly Dictionary<int, double> _pyramidStartX = new();

    private double _helicopterSpawnTimer = 0.8;
    private double _jetSpawnTimer = 8.0;
    private double _powerUpSpawnTimer = 11.0;

    private int _helicoptersDestroyed;
    private int _paratroopersDefeated;
    private int _chutesCut;
    private int _landedCrushed;
    private int _jetsDestroyed;
    private int _bombsIntercepted;
    private int _shotsFired;
    private int _powerUpsCollected;
    private string _endReason = "";
    private string _statusNote = "Defiende la torreta";

    public static readonly Vec2 TurretPivot = new(TurretPivotX, TurretPivotY);

    public ParatrooperSession(ParatrooperConfig? config = null)
    {
        _config = config ?? new ParatrooperConfig();
        _rng = new Random(_config.Seed);
        _maxLives = _config.Mode == ParatrooperMode.Clasico1982 ? 1 : 3;
        _lives = _maxLives;
    }

    public ParatrooperMode Mode => _config.Mode;
    public GamePhase Phase => _phase;
    public SkyCycle CurrentSky => GetSkyForWave(_wave);
    public int Wave => _wave;
    public int Score => _score;
    public int Lives => _lives;
    public double BarrelAngleDegrees => _barrelAngle;
    public PyramidPhase PyramidState => _pyramidState;
    public TurretSide? PyramidSide => _pyramidSide;
    public int LeftLandedCount => _leftLanded.Count;
    public int RightLandedCount => _rightLanded.Count;
    public bool HasShield => _hasShield;
    public double FlakRemaining => _flakRemaining;
    public double DoubleCannonRemaining => _doubleCannonRemaining;
    public int ComboMultiplier => _comboMultiplier;

    public static SkyCycle GetSkyForWave(int wave) => ((Math.Max(1, wave) - 1) % 3) switch
    {
        0 => SkyCycle.Dia,
        1 => SkyCycle.Atardecer,
        _ => SkyCycle.NocheRadar
    };

    public static int GetWaveTarget(int wave) => 10 + (Math.Max(1, wave) - 1) * 4;

    public void Step(double dt, ParatrooperInput input)
    {
        if (dt <= 0.0 || _phase != GamePhase.Playing)
        {
            return;
        }

        _elapsedSeconds += dt;

        // Barrel rotation
        if (input.DirectAimDegrees.HasValue)
        {
            _barrelAngle = ClampAngle(input.DirectAimDegrees.Value);
        }
        else if (Math.Abs(input.AimDeltaDegrees) > 1e-9)
        {
            _barrelAngle = ClampAngle(_barrelAngle + input.AimDeltaDegrees);
        }

        // Timers
        if (_fireCooldown > 0.0)
        {
            _fireCooldown = Math.Max(0.0, _fireCooldown - dt);
        }
        if (_flakRemaining > 0.0)
        {
            _flakRemaining = Math.Max(0.0, _flakRemaining - dt);
        }
        if (_doubleCannonRemaining > 0.0)
        {
            _doubleCannonRemaining = Math.Max(0.0, _doubleCannonRemaining - dt);
        }
        if (_comboTimer > 0.0)
        {
            _comboTimer = Math.Max(0.0, _comboTimer - dt);
            if (_comboTimer <= 0.0)
            {
                _comboCount = 0;
                _comboMultiplier = 1;
            }
        }

        // Firing
        if (input.FirePressed && _fireCooldown <= 0.0)
        {
            FireTurret();
        }

        // Wave spawning
        UpdateSpawners(dt);

        // Update entities
        UpdateBullets(dt);
        UpdateHelicopters(dt);
        UpdateParatroopers(dt);
        UpdateJets(dt);
        UpdateBombs(dt);
        UpdatePowerUps(dt);
        UpdateExplosions(dt);

        // Collision resolution
        ResolveBulletCollisions();

        // Check pyramid escalation
        UpdatePyramid(dt);
    }

    public ParatrooperSnapshot GetSnapshot()
    {
        var audioCopy = new List<ParatrooperAudioEvent>(_audioEvents);
        _audioEvents.Clear();

        return new ParatrooperSnapshot(
            Mode: _config.Mode,
            Phase: _phase,
            Sky: CurrentSky,
            Wave: _wave,
            WaveKills: _waveKills,
            WaveTarget: GetWaveTarget(_wave),
            Score: _score,
            HighScore: _highScore,
            Lives: _lives,
            MaxLives: _maxLives,
            ComboMultiplier: _comboMultiplier,
            ComboTimer: _comboTimer,
            BarrelAngleDegrees: _barrelAngle,
            TurretPivot: TurretPivot,
            GroundY: GroundY,
            ArenaWidth: ArenaWidth,
            ArenaHeight: ArenaHeight,
            HasShield: _hasShield,
            FlakRemaining: _flakRemaining,
            DoubleCannonRemaining: _doubleCannonRemaining,
            PyramidState: _pyramidState,
            PyramidSide: _pyramidSide,
            PyramidProgress: _pyramidProgress,
            ElapsedSeconds: _elapsedSeconds,
            Bullets: _bullets.ToList(),
            Helicopters: _helicopters.ToList(),
            Paratroopers: _paratroopers.ToList(),
            Jets: _jets.ToList(),
            Bombs: _bombs.ToList(),
            LeftLanded: _leftLanded.ToList(),
            RightLanded: _rightLanded.ToList(),
            PowerUps: _powerUps.ToList(),
            Explosions: _explosions.ToList(),
            AudioEvents: audioCopy,
            StatusNote: _statusNote);
    }

    public ParatrooperSummary GetSummary()
    {
        return new ParatrooperSummary(
            Mode: _config.Mode,
            FinalScore: _score,
            WaveReached: _wave,
            FinalSky: CurrentSky,
            HelicoptersDestroyed: _helicoptersDestroyed,
            ParatroopersDefeated: _paratroopersDefeated,
            ChutesCut: _chutesCut,
            LandedCrushed: _landedCrushed,
            JetsDestroyed: _jetsDestroyed,
            BombsIntercepted: _bombsIntercepted,
            ShotsFired: _shotsFired,
            PowerUpsCollected: _powerUpsCollected,
            MaxCombo: _maxCombo,
            SurvivalSeconds: _elapsedSeconds,
            EndReason: string.IsNullOrEmpty(_endReason) ? "Partida finalizada" : _endReason);
    }

    private void FireTurret()
    {
        Vec2 dir = Vec2.FromAngleDegrees(_barrelAngle);
        Vec2 muzzle = TurretPivot + (dir * BarrelLength);
        bool isFlak = _config.Mode == ParatrooperMode.TacticoModerno && _flakRemaining > 0.0;
        bool doubleShot = _config.Mode == ParatrooperMode.TacticoModerno && _doubleCannonRemaining > 0.0;

        if (doubleShot)
        {
            var perp = new Vec2(-dir.Y, dir.X) * 7.0;
            _bullets.Add(new Bullet(_nextId++, muzzle + perp, dir * BulletSpeed, isFlak, 2.2));
            _bullets.Add(new Bullet(_nextId++, muzzle - perp, dir * BulletSpeed, isFlak, 2.2));
        }
        else
        {
            _bullets.Add(new Bullet(_nextId++, muzzle, dir * BulletSpeed, isFlak, 2.2));
        }

        _shotsFired++;
        _fireCooldown = FireCooldownSeconds;

        if (_config.Mode == ParatrooperMode.Clasico1982)
        {
            _score = Math.Max(0, _score - ClassicPointsShotCost);
        }

        EmitAudio(isFlak ? ParatrooperAudioEvent.FireFlak : ParatrooperAudioEvent.Fire);
    }

    private void UpdateSpawners(double dt)
    {
        _helicopterSpawnTimer -= dt;
        if (_helicopterSpawnTimer <= 0.0)
        {
            SpawnRandomHelicopter();
            double baseInterval = Math.Max(1.15, 2.85 - ((_wave - 1) * 0.22));
            _helicopterSpawnTimer = baseInterval + (_rng.NextDouble() * 0.85);
        }

        if (_wave >= 2)
        {
            _jetSpawnTimer -= dt;
            if (_jetSpawnTimer <= 0.0)
            {
                SpawnRandomJet();
                double baseJet = Math.Max(3.6, 8.5 - ((_wave - 2) * 0.65));
                _jetSpawnTimer = baseJet + (_rng.NextDouble() * 2.5);
            }
        }

        if (_config.Mode == ParatrooperMode.TacticoModerno)
        {
            _powerUpSpawnTimer -= dt;
            if (_powerUpSpawnTimer <= 0.0)
            {
                SpawnRandomPowerUp();
                _powerUpSpawnTimer = 11.5 + (_rng.NextDouble() * 5.0);
            }
        }
    }

    private void SpawnRandomHelicopter()
    {
        int dir = _rng.Next(2) == 0 ? 1 : -1;
        double startX = dir > 0 ? -42.0 : ArenaWidth + 42.0;
        double[] lanes = { 82.0, 128.0, 174.0, 220.0 };
        double y = lanes[_rng.Next(lanes.Length)];
        double speed = 82.0 + ((_wave - 1) * 11.0) + (_rng.NextDouble() * 32.0);
        int drops = _wave >= 3 ? 2 : 1;
        double dropTimer = 0.8 + (_rng.NextDouble() * 1.4);

        _helicopters.Add(new Helicopter(_nextId++, new Vec2(startX, y), speed * dir, dir, _rng.NextDouble() * Math.PI * 2.0, dropTimer, drops));
    }

    private void SpawnRandomJet()
    {
        int dir = _rng.Next(2) == 0 ? 1 : -1;
        double startX = dir > 0 ? -50.0 : ArenaWidth + 50.0;
        double y = 66.0 + (_rng.NextDouble() * 48.0);
        double speed = Math.Min(255.0, 175.0 + ((_wave - 2) * 14.0) + (_rng.NextDouble() * 25.0));
        double dropX = dir > 0 ? 130.0 + (_rng.NextDouble() * 250.0) : 580.0 + (_rng.NextDouble() * 250.0);

        _jets.Add(new JetBomber(_nextId++, new Vec2(startX, y), speed * dir, dir, false, dropX));
        EmitAudio(ParatrooperAudioEvent.JetSiren);
        _statusNote = "¡Caza bombardero detectado!";
    }

    private void SpawnRandomPowerUp()
    {
        PowerUpType type = (PowerUpType)_rng.Next(3);
        double x = 140.0 + (_rng.NextDouble() * (ArenaWidth - 280.0));
        if (Math.Abs(x - TurretPivotX) < 60.0)
        {
            x = x < TurretPivotX ? 340.0 : 620.0;
        }
        _powerUps.Add(new PowerUpDrop(_nextId++, type, new Vec2(x, -20.0), 58.0, _rng.NextDouble() * Math.PI * 2.0));
    }

    private void UpdateBullets(double dt)
    {
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            Bullet b = _bullets[i];
            Vec2 nextPos = b.Position + (b.Velocity * dt);
            double life = b.LifeRemaining - dt;
            if (life <= 0.0 || nextPos.X < -20.0 || nextPos.X > ArenaWidth + 20.0 || nextPos.Y < -20.0 || nextPos.Y > ArenaHeight + 20.0)
            {
                _bullets.RemoveAt(i);
            }
            else
            {
                _bullets[i] = b with { Position = nextPos, LifeRemaining = life };
            }
        }
    }

    private void UpdateHelicopters(double dt)
    {
        for (int i = _helicopters.Count - 1; i >= 0; i--)
        {
            Helicopter h = _helicopters[i];
            Vec2 nextPos = new(h.Position.X + (h.SpeedX * dt), h.Position.Y);
            double rotor = h.RotorPhase + (dt * 22.0);
            double dropTimer = h.DropTimer - dt;
            int dropsLeft = h.DropsRemaining;

            bool insideDropZone = nextPos.X >= 70.0 && nextPos.X <= ArenaWidth - 70.0 && Math.Abs(nextPos.X - TurretPivotX) > 64.0;
            if (dropsLeft > 0 && dropTimer <= 0.0 && insideDropZone)
            {
                _paratroopers.Add(new ParatrooperUnit(
                    Id: _nextId++,
                    Position: new Vec2(nextPos.X, nextPos.Y + 22.0),
                    VelocityY: ParachuteDescentSpeed,
                    HasParachute: true,
                    FallStartY: nextPos.Y + 22.0,
                    SwayPhase: _rng.NextDouble() * Math.PI * 2.0,
                    IsFallingFast: false));
                dropsLeft--;
                dropTimer = 1.45 + (_rng.NextDouble() * 0.9);
            }

            if ((h.Direction > 0 && nextPos.X > ArenaWidth + 64.0) || (h.Direction < 0 && nextPos.X < -64.0))
            {
                _helicopters.RemoveAt(i);
            }
            else
            {
                _helicopters[i] = h with { Position = nextPos, RotorPhase = rotor, DropTimer = dropTimer, DropsRemaining = dropsLeft };
            }
        }
    }

    private void UpdateParatroopers(double dt)
    {
        for (int i = _paratroopers.Count - 1; i >= 0; i--)
        {
            ParatrooperUnit p = _paratroopers[i];
            double sway = p.SwayPhase + (dt * 2.8);
            double vy = p.VelocityY;
            double dx = 0.0;

            if (p.HasParachute)
            {
                vy = ParachuteDescentSpeed;
                dx = Math.Sin(sway) * 14.0 * dt;
            }
            else
            {
                vy += Gravity * dt;
            }

            double nextX = Math.Clamp(p.Position.X + dx, 24.0, ArenaWidth - 24.0);
            double nextY = p.Position.Y + (vy * dt);

            // Check if a falling unit crushes an already-landed soldier
            if (!p.HasParachute && nextY >= GroundY - 26.0)
            {
                int crushedCount = CrushLandedAt(nextX);
                if (crushedCount > 0)
                {
                    AddExplosion(new Vec2(nextX, GroundY - 12.0), 32.0, 0.35, "crush");
                    AwardPoints(PointsCrushBonus * crushedCount, isAerialCombo: true);
                    _landedCrushed += crushedCount;
                    _paratroopersDefeated++;
                    RegisterWaveKill();
                    _paratroopers.RemoveAt(i);
                    EmitAudio(ParatrooperAudioEvent.LandedCrushed);
                    _statusNote = $"¡Impacto en tierra! +{crushedCount} neutralizado(s)";
                    continue;
                }
            }

            if (nextY >= GroundY - 10.0)
            {
                double fallDistance = GroundY - p.FallStartY;
                bool fatalFall = !p.HasParachute && fallDistance >= FatalFallHeight;
                if (fatalFall)
                {
                    AddExplosion(new Vec2(nextX, GroundY - 6.0), 26.0, 0.30, "fall");
                    AwardPoints(PointsParatrooper, isAerialCombo: false);
                    _paratroopersDefeated++;
                    RegisterWaveKill();
                    EmitAudio(ParatrooperAudioEvent.FallImpact);
                    _statusNote = "Paracaídas cortado: caída fatal";
                }
                else
                {
                    AddLandedSoldier(nextX);
                    EmitAudio(ParatrooperAudioEvent.UnitLanded);
                }

                _paratroopers.RemoveAt(i);
            }
            else
            {
                _paratroopers[i] = p with
                {
                    Position = new Vec2(nextX, nextY),
                    VelocityY = vy,
                    SwayPhase = sway,
                    IsFallingFast = !p.HasParachute
                };
            }
        }
    }

    private int CrushLandedAt(double x)
    {
        int crushed = 0;
        for (int i = _leftLanded.Count - 1; i >= 0; i--)
        {
            if (Math.Abs(_leftLanded[i].X - x) <= LandedCrushHalfWidth)
            {
                _pyramidStartX.Remove(_leftLanded[i].Id);
                _leftLanded.RemoveAt(i);
                crushed++;
            }
        }
        for (int i = _rightLanded.Count - 1; i >= 0; i--)
        {
            if (Math.Abs(_rightLanded[i].X - x) <= LandedCrushHalfWidth)
            {
                _pyramidStartX.Remove(_rightLanded[i].Id);
                _rightLanded.RemoveAt(i);
                crushed++;
            }
        }
        if (crushed > 0)
        {
            // If a side drops below threshold before pyramid completes, cancel pyramid and keep survivors in place
            if (_pyramidState == PyramidPhase.Climbing)
            {
                if (_pyramidSide == TurretSide.Left && _leftLanded.Count < PyramidThreshold)
                {
                    ResetLandedToGround(_leftLanded);
                    _pyramidState = PyramidPhase.None;
                    _pyramidSide = null;
                    _pyramidProgress = 0.0;
                    _pyramidStartX.Clear();
                }
                else if (_pyramidSide == TurretSide.Right && _rightLanded.Count < PyramidThreshold)
                {
                    ResetLandedToGround(_rightLanded);
                    _pyramidState = PyramidPhase.None;
                    _pyramidSide = null;
                    _pyramidProgress = 0.0;
                    _pyramidStartX.Clear();
                }
            }
        }
        return crushed;
    }

    private static void ResetLandedToGround(List<LandedSoldier> list)
    {
        for (int i = 0; i < list.Count; i++)
        {
            list[i] = list[i] with { Y = GroundY - 12.0 };
        }
    }

    private void AddLandedSoldier(double rawX)
    {
        TurretSide side = rawX < TurretPivotX ? TurretSide.Left : TurretSide.Right;
        double clampedX = side == TurretSide.Left
            ? Math.Clamp(rawX, 34.0, TurretPivotX - TurretBaseHalfWidth - 18.0)
            : Math.Clamp(rawX, TurretPivotX + TurretBaseHalfWidth + 18.0, ArenaWidth - 34.0);

        // Los paracaidistas aterrizados permanecen exactamente donde cayeron hasta que haya 4 en un mismo lado.
        var soldier = new LandedSoldier(_nextId++, side, clampedX, GroundY - 12.0);
        if (side == TurretSide.Left)
        {
            _leftLanded.Add(soldier);
        }
        else
        {
            _rightLanded.Add(soldier);
        }

        if (_pyramidState == PyramidPhase.None)
        {
            if (_leftLanded.Count >= PyramidThreshold)
            {
                StartPyramid(TurretSide.Left);
            }
            else if (_rightLanded.Count >= PyramidThreshold)
            {
                StartPyramid(TurretSide.Right);
            }
        }
        else if (_pyramidSide == side)
        {
            _pyramidStartX[soldier.Id] = soldier.X;
        }
    }

    private void StartPyramid(TurretSide side)
    {
        List<LandedSoldier> list = side == TurretSide.Left ? _leftLanded : _rightLanded;
        list.Sort((a, b) => Math.Abs(a.X - TurretPivotX).CompareTo(Math.Abs(b.X - TurretPivotX)));
        _pyramidStartX.Clear();
        foreach (var s in list)
        {
            _pyramidStartX[s.Id] = s.X;
        }

        _pyramidState = PyramidPhase.Climbing;
        _pyramidSide = side;
        _pyramidProgress = 0.0;
        EmitAudio(ParatrooperAudioEvent.PyramidAlarm);
        _statusNote = "¡ALERTA! 4 paracaidistas se juntan hacia el cañón";
    }

    private void UpdatePyramid(double dt)
    {
        if (_pyramidState != PyramidPhase.Climbing || !_pyramidSide.HasValue)
        {
            return;
        }

        const double marchSplit = 0.55;
        TurretSide side = _pyramidSide.Value;
        List<LandedSoldier> list = side == TurretSide.Left ? _leftLanded : _rightLanded;
        double dir = side == TurretSide.Left ? -1.0 : 1.0;
        double wallX = TurretPivotX + (dir * (TurretBaseHalfWidth + 14.0));
        double groundY = GroundY - 12.0;

        _pyramidProgress = Math.Min(1.0, _pyramidProgress + (dt / PyramidDurationSeconds));

        if (_pyramidProgress <= marchSplit)
        {
            double t = Math.Clamp(_pyramidProgress / marchSplit, 0.0, 1.0);
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                double startX = _pyramidStartX.TryGetValue(s.Id, out double sx) ? sx : s.X;
                double gatherX = i switch
                {
                    0 => wallX,
                    1 => wallX + (dir * 24.0),
                    2 => wallX + (dir * 12.0),
                    3 => wallX + (dir * 24.0),
                    _ => wallX + (dir * (36.0 + ((i - 4) * 18.0)))
                };
                list[i] = s with { X = startX + ((gatherX - startX) * t), Y = groundY };
            }
        }
        else
        {
            double t = Math.Clamp((_pyramidProgress - marchSplit) / (1.0 - marchSplit), 0.0, 1.0);
            _statusNote = "¡ALERTA! ¡Escalan el cañón!";
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (i == 0)
                {
                    list[i] = s with { X = wallX, Y = groundY };
                }
                else if (i == 1)
                {
                    list[i] = s with { X = wallX + (dir * 24.0), Y = groundY };
                }
                else if (i == 2)
                {
                    list[i] = s with { X = wallX + (dir * 12.0), Y = groundY - (22.0 * t) };
                }
                else if (i == 3)
                {
                    double startClimbX = wallX + (dir * 24.0);
                    double targetClimbX = TurretPivotX + (dir * 4.0);
                    double targetClimbY = TurretPivotY - 24.0;
                    list[i] = s with
                    {
                        X = startClimbX + ((targetClimbX - startClimbX) * t),
                        Y = groundY + ((targetClimbY - groundY) * t)
                    };
                }
                else
                {
                    list[i] = s with { X = wallX + (dir * (36.0 + ((i - 4) * 18.0))), Y = groundY };
                }
            }
        }

        if (_pyramidProgress >= 1.0)
        {
            _pyramidState = PyramidPhase.Completed;
            list.Clear();
            _pyramidStartX.Clear();

            AddExplosion(TurretPivot, 92.0, 0.80, "base");
            AddExplosion(TurretPivot + new Vec2(0.0, -24.0), 60.0, 0.65, "base");
            AddExplosion(TurretPivot + new Vec2(dir * 24.0, -4.0), 50.0, 0.58, "base");
            _lives--;
            EmitAudio(ParatrooperAudioEvent.BaseDestroyed);

            if (_lives <= 0)
            {
                _lives = 0;
                _phase = GamePhase.GameOver;
                _endReason = "4 paracaidistas se juntaron e hicieron explotar el cañón";
                EmitAudio(ParatrooperAudioEvent.GameOver);
            }
            else
            {
                _pyramidState = PyramidPhase.None;
                _pyramidSide = null;
                _pyramidProgress = 0.0;
                _statusNote = $"¡El cañón recibió una explosión! Vidas: {_lives}";
            }
        }
    }

    private void UpdateJets(double dt)
    {
        for (int i = _jets.Count - 1; i >= 0; i--)
        {
            JetBomber j = _jets[i];
            Vec2 nextPos = new(j.Position.X + (j.SpeedX * dt), j.Position.Y);
            bool dropped = j.HasDroppedBomb;

            if (!dropped && ((j.Direction > 0 && nextPos.X >= j.DropX) || (j.Direction < 0 && nextPos.X <= j.DropX)))
            {
                ReleaseBombFrom(nextPos);
                dropped = true;
            }

            if ((j.Direction > 0 && nextPos.X > ArenaWidth + 70.0) || (j.Direction < 0 && nextPos.X < -70.0))
            {
                _jets.RemoveAt(i);
            }
            else
            {
                _jets[i] = j with { Position = nextPos, HasDroppedBomb = dropped };
            }
        }
    }

    private void ReleaseBombFrom(Vec2 origin)
    {
        Vec2 toTurret = TurretPivot - origin;
        double speed = Math.Min(BombMaxSpeed, BombBaseSpeed + ((_wave - 1) * BombWaveSpeedStep));
        Vec2 velocity = toTurret.Normalized() * speed;
        _bombs.Add(new BombProjectile(_nextId++, origin + new Vec2(0.0, 12.0), velocity));
    }

    private void UpdateBombs(double dt)
    {
        for (int i = _bombs.Count - 1; i >= 0; i--)
        {
            BombProjectile b = _bombs[i];
            Vec2 nextPos = b.Position + (b.Velocity * dt);

            if (Vec2.Distance(nextPos, TurretPivot) <= TurretHitRadius + BombRadius)
            {
                _bombs.RemoveAt(i);
                HandleTurretBombImpact(nextPos);
                continue;
            }

            if (nextPos.Y >= GroundY)
            {
                _bombs.RemoveAt(i);
                AddExplosion(new Vec2(nextPos.X, GroundY), 30.0, 0.35, "bomb");
            }
            else
            {
                _bombs[i] = b with { Position = nextPos };
            }
        }
    }

    private void HandleTurretBombImpact(Vec2 impactPos)
    {
        if (_config.Mode == ParatrooperMode.TacticoModerno && _hasShield)
        {
            _hasShield = false;
            AddExplosion(impactPos, 54.0, 0.45, "shield");
            EmitAudio(ParatrooperAudioEvent.ShieldAbsorb);
            _statusNote = "¡Escudo absorbió el impacto!";
            return;
        }

        AddExplosion(TurretPivot, 82.0, 0.65, "base");
        _lives--;
        EmitAudio(ParatrooperAudioEvent.BaseDestroyed);

        if (_lives <= 0)
        {
            _lives = 0;
            _phase = GamePhase.GameOver;
            _endReason = "Proyectil aéreo impactó la torreta";
            EmitAudio(ParatrooperAudioEvent.GameOver);
        }
        else
        {
            _statusNote = $"Impacto en torreta. Vidas restantes: {_lives}";
        }
    }

    private void UpdatePowerUps(double dt)
    {
        for (int i = _powerUps.Count - 1; i >= 0; i--)
        {
            PowerUpDrop p = _powerUps[i];
            double sway = p.SwayPhase + (dt * 3.1);
            Vec2 nextPos = new(
                Math.Clamp(p.Position.X + (Math.Sin(sway) * 20.0 * dt), 40.0, ArenaWidth - 40.0),
                p.Position.Y + (p.VelocityY * dt));

            if (nextPos.Y >= GroundY + 12.0)
            {
                _powerUps.RemoveAt(i);
            }
            else
            {
                _powerUps[i] = p with { Position = nextPos, SwayPhase = sway };
            }
        }
    }

    private void UpdateExplosions(double dt)
    {
        for (int i = _explosions.Count - 1; i >= 0; i--)
        {
            ExplosionEvent ex = _explosions[i];
            double age = ex.Age + dt;
            if (age >= ex.Duration)
            {
                _explosions.RemoveAt(i);
            }
            else
            {
                _explosions[i] = ex with { Age = age };
            }
        }
    }

    private void ResolveBulletCollisions()
    {
        for (int bi = _bullets.Count - 1; bi >= 0; bi--)
        {
            Bullet b = _bullets[bi];
            bool hit = false;

            // 1. Bombs
            for (int i = _bombs.Count - 1; i >= 0; i--)
            {
                if (Vec2.Distance(b.Position, _bombs[i].Position) <= BombRadius + BulletRadius + 4.0)
                {
                    Vec2 pos = _bombs[i].Position;
                    _bombs.RemoveAt(i);
                    AddExplosion(pos, 34.0, 0.36, "bomb");
                    AwardPoints(PointsBomb, isAerialCombo: true);
                    _bombsIntercepted++;
                    RegisterWaveKill();
                    EmitAudio(ParatrooperAudioEvent.BombIntercepted);
                    hit = true;
                    if (b.IsFlak) TriggerFlakBlast(pos);
                    break;
                }
            }
            if (hit)
            {
                _bullets.RemoveAt(bi);
                continue;
            }

            // 2. Jets
            for (int i = _jets.Count - 1; i >= 0; i--)
            {
                JetBomber j = _jets[i];
                if (Math.Abs(b.Position.X - j.Position.X) <= JetHalfWidth + BulletRadius &&
                    Math.Abs(b.Position.Y - j.Position.Y) <= JetHalfHeight + BulletRadius)
                {
                    _jets.RemoveAt(i);
                    AddExplosion(j.Position, 54.0, 0.50, "jet");
                    AwardPoints(PointsJet, isAerialCombo: true);
                    _jetsDestroyed++;
                    RegisterWaveKill();
                    EmitAudio(ParatrooperAudioEvent.JetDestroyed);
                    hit = true;
                    if (b.IsFlak) TriggerFlakBlast(j.Position);
                    break;
                }
            }
            if (hit)
            {
                _bullets.RemoveAt(bi);
                continue;
            }

            // 3. Helicopters
            for (int i = _helicopters.Count - 1; i >= 0; i--)
            {
                Helicopter h = _helicopters[i];
                if (Math.Abs(b.Position.X - h.Position.X) <= HelicopterHalfWidth + BulletRadius &&
                    Math.Abs(b.Position.Y - h.Position.Y) <= HelicopterHalfHeight + BulletRadius)
                {
                    _helicopters.RemoveAt(i);
                    AddExplosion(h.Position, 48.0, 0.45, "heli");
                    AwardPoints(PointsHelicopter, isAerialCombo: true);
                    _helicoptersDestroyed++;
                    RegisterWaveKill();
                    EmitAudio(ParatrooperAudioEvent.HelicopterDestroyed);
                    hit = true;
                    if (b.IsFlak) TriggerFlakBlast(h.Position);
                    break;
                }
            }
            if (hit)
            {
                _bullets.RemoveAt(bi);
                continue;
            }

            // 4. Paratroopers (check canopy first to sever cords, then body)
            for (int i = _paratroopers.Count - 1; i >= 0; i--)
            {
                ParatrooperUnit p = _paratroopers[i];
                if (p.HasParachute)
                {
                    Vec2 canopyCenter = new(p.Position.X, p.Position.Y + CanopyOffsetY);
                    if (Vec2.Distance(b.Position, canopyCenter) <= CanopyRadius + BulletRadius)
                    {
                        _paratroopers[i] = p with
                        {
                            HasParachute = false,
                            FallStartY = p.Position.Y,
                            VelocityY = 40.0,
                            IsFallingFast = true
                        };
                        _chutesCut++;
                        AddExplosion(canopyCenter, 22.0, 0.25, "chute");
                        EmitAudio(ParatrooperAudioEvent.ChuteCut);
                        hit = true;
                        if (b.IsFlak) TriggerFlakBlast(canopyCenter);
                        break;
                    }
                }

                if (Vec2.Distance(b.Position, p.Position) <= BodyRadius + BulletRadius)
                {
                    _paratroopers.RemoveAt(i);
                    AddExplosion(p.Position, 24.0, 0.28, "unit");
                    AwardPoints(PointsParatrooper, isAerialCombo: true);
                    _paratroopersDefeated++;
                    RegisterWaveKill();
                    EmitAudio(ParatrooperAudioEvent.ParatrooperHit);
                    hit = true;
                    if (b.IsFlak) TriggerFlakBlast(p.Position);
                    break;
                }
            }
            if (hit)
            {
                _bullets.RemoveAt(bi);
                continue;
            }

            // 5. Power-ups (TacticoModerno)
            for (int i = _powerUps.Count - 1; i >= 0; i--)
            {
                PowerUpDrop pu = _powerUps[i];
                if (Vec2.Distance(b.Position, pu.Position) <= PowerUpRadius + BulletRadius + 4.0)
                {
                    _powerUps.RemoveAt(i);
                    ActivatePowerUp(pu.Type, pu.Position);
                    hit = true;
                    break;
                }
            }
            if (hit)
            {
                _bullets.RemoveAt(bi);
            }
        }
    }

    private void TriggerFlakBlast(Vec2 center)
    {
        AddExplosion(center, FlakBlastRadius, 0.42, "flak");

        for (int i = _bombs.Count - 1; i >= 0; i--)
        {
            if (Vec2.Distance(center, _bombs[i].Position) <= FlakBlastRadius)
            {
                _bombs.RemoveAt(i);
                AwardPoints(PointsBomb, isAerialCombo: true);
                _bombsIntercepted++;
                RegisterWaveKill();
            }
        }
        for (int i = _jets.Count - 1; i >= 0; i--)
        {
            if (Vec2.Distance(center, _jets[i].Position) <= FlakBlastRadius)
            {
                _jets.RemoveAt(i);
                AwardPoints(PointsJet, isAerialCombo: true);
                _jetsDestroyed++;
                RegisterWaveKill();
            }
        }
        for (int i = _helicopters.Count - 1; i >= 0; i--)
        {
            if (Vec2.Distance(center, _helicopters[i].Position) <= FlakBlastRadius)
            {
                _helicopters.RemoveAt(i);
                AwardPoints(PointsHelicopter, isAerialCombo: true);
                _helicoptersDestroyed++;
                RegisterWaveKill();
            }
        }
        for (int i = _paratroopers.Count - 1; i >= 0; i--)
        {
            if (Vec2.Distance(center, _paratroopers[i].Position) <= FlakBlastRadius)
            {
                _paratroopers.RemoveAt(i);
                AwardPoints(PointsParatrooper, isAerialCombo: true);
                _paratroopersDefeated++;
                RegisterWaveKill();
            }
        }
    }

    private void ActivatePowerUp(PowerUpType type, Vec2 pos)
    {
        if (_config.Mode != ParatrooperMode.TacticoModerno)
        {
            return;
        }

        _powerUpsCollected++;
        AddExplosion(pos, 38.0, 0.35, "powerup");
        EmitAudio(ParatrooperAudioEvent.PowerUpCollected);

        switch (type)
        {
            case PowerUpType.Flak:
                _flakRemaining = FlakDurationSeconds;
                _statusNote = "¡Munición FLAK explosiva activa!";
                break;
            case PowerUpType.DobleCanon:
                _doubleCannonRemaining = DoubleCannonDurationSeconds;
                _statusNote = "¡Doble cañón activo!";
                break;
            case PowerUpType.Escudo:
                _hasShield = true;
                if (_lives < _maxLives)
                {
                    _lives++;
                }
                _statusNote = "¡Escudo protector restaurado!";
                break;
        }
    }

    private void AwardPoints(int basePoints, bool isAerialCombo)
    {
        int mult = 1;
        if (_config.Mode == ParatrooperMode.TacticoModerno && isAerialCombo)
        {
            _comboCount++;
            _comboTimer = ComboWindowSeconds;
            _comboMultiplier = Math.Clamp(1 + (_comboCount / 3), 1, 5);
            if (_comboMultiplier > _maxCombo)
            {
                _maxCombo = _comboMultiplier;
            }
            mult = _comboMultiplier;
        }

        _score += basePoints * mult;
        if (_score > _highScore)
        {
            _highScore = _score;
        }
    }

    private void RegisterWaveKill()
    {
        _waveKills++;
        int target = GetWaveTarget(_wave);
        if (_waveKills >= target)
        {
            _waveKills -= target;
            _wave++;
            EmitAudio(ParatrooperAudioEvent.WaveCleared);
            _statusNote = $"Oleada {_wave} — Ciclo: {CurrentSky}";
        }
    }

    private void AddExplosion(Vec2 pos, double radius, double duration, string kind)
    {
        _explosions.Add(new ExplosionEvent(_nextId++, pos, radius, 0.0, duration, kind));
    }

    private void EmitAudio(ParatrooperAudioEvent evt) => _audioEvents.Add(evt);

    private static double ClampAngle(double deg) => Math.Clamp(deg, MinBarrelAngle, MaxBarrelAngle);

    // Minimal deterministic helpers for unit tests
    internal void DebugClearAll()
    {
        _bullets.Clear();
        _helicopters.Clear();
        _paratroopers.Clear();
        _jets.Clear();
        _bombs.Clear();
        _leftLanded.Clear();
        _rightLanded.Clear();
        _pyramidStartX.Clear();
        _powerUps.Clear();
        _explosions.Clear();
        _helicopterSpawnTimer = 999.0;
        _jetSpawnTimer = 999.0;
        _powerUpSpawnTimer = 999.0;
    }

    internal void DebugSetScore(int score) => _score = Math.Max(0, score);
    internal void DebugSetWave(int wave)
    {
        _wave = Math.Max(1, wave);
        _waveKills = 0;
    }
    internal void DebugSetFireCooldown(double seconds) => _fireCooldown = Math.Max(0.0, seconds);
    internal void DebugAddHelicopter(Vec2 pos, double speedX = 0.0, int dropsRemaining = 0)
        => _helicopters.Add(new Helicopter(_nextId++, pos, speedX, speedX >= 0 ? 1 : -1, 0.0, 999.0, dropsRemaining));
    internal void DebugAddParatrooper(Vec2 pos, bool hasParachute = true, double? fallStartY = null)
        => _paratroopers.Add(new ParatrooperUnit(_nextId++, pos, hasParachute ? ParachuteDescentSpeed : 0.0, hasParachute, fallStartY ?? pos.Y, 0.0, !hasParachute));
    internal void DebugAddJet(Vec2 pos, double speedX, double dropX, bool hasDropped = false)
        => _jets.Add(new JetBomber(_nextId++, pos, speedX, speedX >= 0 ? 1 : -1, hasDropped, dropX));
    internal void DebugAddBomb(Vec2 pos, Vec2 velocity)
        => _bombs.Add(new BombProjectile(_nextId++, pos, velocity));
    internal void DebugAddLanded(TurretSide side, double? x = null)
        => AddLandedSoldier(x ?? (side == TurretSide.Left
            ? 380.0 - (_leftLanded.Count * 36.0)
            : 580.0 + (_rightLanded.Count * 36.0)));
    internal void DebugAddPowerUp(PowerUpType type, Vec2 pos)
        => _powerUps.Add(new PowerUpDrop(_nextId++, type, pos, 0.0, 0.0));
    internal void DebugAddBullet(Vec2 pos, Vec2 vel, bool isFlak = false)
        => _bullets.Add(new Bullet(_nextId++, pos, vel, isFlak, 2.0));
}
