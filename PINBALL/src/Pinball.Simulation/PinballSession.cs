namespace Pinball.Simulation;

/// <summary>
/// Sesión determinista de Pinball con física fija a 240 Hz, multibola, carriles A-I-G,
/// blancos abatibles, Ball Save (8 s), Nudge/Tilt y resumen final.
/// </summary>
public sealed class PinballSession
{
    public const double FixedDt = PinballPhysics.FixedStepSeconds;
    public const int TotalBallsPerGame = 3;
    public const double BallSaveDurationSeconds = 8.0;
    public const long ExtraBallThreshold = 50_000;
    public const long JackpotPoints = 10_000;
    public const double TiltWarningWindowSeconds = 4.5;
    public const int TiltThresholdWarnings = 3;
    public const double PlungerChargeRate = 1.25;
    private static readonly int[] MultiplierLadder = { 1, 2, 3, 5, 8 };

    private readonly Random _rng;
    private readonly List<PinballEvent> _pendingEvents = new();
    private readonly List<string> _highlights = new();
    private readonly Queue<double> _nudgeTimestamps = new();
    private double _accumulator;
    private int _nextBallId = 1;
    private int _multiplierIndex;
    private int _endOfBallBonusAccumulator;
    private bool _extraBallAwarded;
    private bool _ballSaveArmed;
    private double _skillShotWindow;

    public TableDefinition Table { get; }
    public int Seed { get; }
    public bool IsPaused { get; private set; }
    public bool IsGameOver { get; private set; }

    public long Score { get; private set; }
    public long HighScore { get; private set; }
    public int CurrentBallNumber { get; private set; } = 1;
    public int BallsRemaining { get; private set; } = TotalBallsPerGame;
    public int ExtraBalls { get; private set; }
    public int Multiplier => MultiplierLadder[_multiplierIndex];
    public int MaxMultiplierReached { get; private set; } = 1;

    public double ElapsedSeconds { get; private set; }
    public double BallSaveTimer { get; private set; }
    public double PlungerCharge { get; private set; }
    public bool PlungerCharging { get; private set; }
    public bool IsMultiballActive => Balls.Count(b => b.Active) > 1;
    public bool JackpotLit { get; private set; }
    public bool KickbackLit { get; private set; }
    public double KickbackFlashTimer { get; private set; }
    public int KickbacksTriggered { get; private set; }
    public int TiltWarnings { get; private set; }
    public bool IsTilted { get; private set; }
    public double NudgeShakeTimer { get; private set; }
    public Vec2 NudgeShakeVector { get; private set; }
    public string DmdMessage { get; private set; } = "PULSA ESPACIO";
    public string DmdSubMessage { get; private set; } = "MANTÉN PARA LANZAR";
    public double DmdMessageTimer { get; private set; }

    // Estadísticas de resumen
    public int BallsPlayed { get; private set; }
    public int BumperHits { get; private set; }
    public int DropBanksCompleted { get; private set; }
    public int MultiballsTriggered { get; private set; }
    public int RolloversCompleted { get; private set; }
    public int BallSavesCount { get; private set; }
    public int TiltsCount { get; private set; }

    public FlipperState LeftFlipper { get; }
    public FlipperState RightFlipper { get; }
    public List<BallState> Balls { get; } = new();
    public List<PopBumper> Bumpers { get; }
    public List<Slingshot> Slingshots { get; }
    public List<DropTarget> DropTargets { get; }
    public List<RolloverLane> Rollovers { get; }

    public bool HasBallInShooterLane => Balls.Any(b => b.Active && b.InShooterLane);

    public PinballSession(TableDefinition table, int seed = 2026, long initialHighScore = 0)
    {
        Table = table;
        Seed = seed;
        HighScore = initialHighScore;
        _rng = new Random(seed);

        LeftFlipper = table.CreateLeftFlipper();
        RightFlipper = table.CreateRightFlipper();

        Bumpers = table.BumperTemplates.Select(b => new PopBumper
        {
            Id = b.Id,
            Position = b.Position,
            Radius = b.Radius,
            KickSpeed = b.KickSpeed,
            BasePoints = b.BasePoints
        }).ToList();

        Slingshots = table.SlingshotTemplates.Select(s => new Slingshot
        {
            Id = s.Id,
            A = s.A,
            B = s.B,
            C = s.C,
            ActiveNormal = s.ActiveNormal,
            KickSpeed = s.KickSpeed,
            BasePoints = s.BasePoints
        }).ToList();

        DropTargets = table.DropTargetTemplates.Select(d => new DropTarget
        {
            Id = d.Id,
            Index = d.Index,
            A = d.A,
            B = d.B,
            Normal = d.Normal,
            BasePoints = d.BasePoints
        }).ToList();

        Rollovers = table.RolloverTemplates.Select(r => new RolloverLane
        {
            Id = r.Id,
            Label = r.Label,
            Position = r.Position,
            Radius = r.Radius
        }).ToList();

        SpawnShooterBall();
        SetDmd("PULSA ESPACIO", $"{table.Name.ToUpperInvariant()}", 4.0);
    }

    public void SetPaused(bool paused) => IsPaused = paused;

    public void SetLeftFlipperPressed(bool pressed)
    {
        if (pressed && !LeftFlipper.IsPressed && !IsTilted && !IsGameOver && !IsPaused)
        {
            RotateRolloverLanes(-1);
            Emit(PinballEventKind.FlipperUp, "Flipper Izquierdo");
        }
        LeftFlipper.IsPressed = pressed;
    }

    public void SetRightFlipperPressed(bool pressed)
    {
        if (pressed && !RightFlipper.IsPressed && !IsTilted && !IsGameOver && !IsPaused)
        {
            RotateRolloverLanes(+1);
            Emit(PinballEventKind.FlipperUp, "Flipper Derecho");
        }
        RightFlipper.IsPressed = pressed;
    }

    /// <summary>
    /// Lane change arcade: rota el estado encendido de los carriles A-I-G hacia izquierda (-1) o derecha (+1).
    /// </summary>
    public void RotateRolloverLanes(int direction)
    {
        int n = Rollovers.Count;
        if (n <= 1) return;

        bool[] snapshot = Rollovers.Select(r => r.IsLit).ToArray();
        for (int i = 0; i < n; i++)
        {
            int src = ((i - direction) % n + n) % n;
            Rollovers[i].IsLit = snapshot[src];
        }
    }

    public void SetPlungerCharging(bool charging)
    {
        if (IsGameOver || IsPaused) return;
        if (charging)
        {
            if (HasBallInShooterLane)
            {
                PlungerCharging = true;
            }
        }
        else if (PlungerCharging)
        {
            ReleasePlunger();
        }
    }

    public void ReleasePlunger(double? forcedCharge = null)
    {
        PlungerCharging = false;
        double charge = Math.Clamp(forcedCharge ?? PlungerCharge, 0.0, 1.0);
        PlungerCharge = 0.0;

        if (IsGameOver) return;

        var ball = Balls.FirstOrDefault(b => b.Active && b.InShooterLane);
        if (ball == null) return;

        // Pequeña variación aleatoria determinista para evitar bucles idénticos
        double speed = Table.PlungerMinSpeed + (Table.PlungerMaxSpeed - Table.PlungerMinSpeed) * Math.Max(0.18, charge);
        double jitterX = (_rng.NextDouble() - 0.5) * 8.0;
        ball.Velocity = new Vec2(jitterX, -speed);
        ball.SleepTimer = 0.0;

        if (!_ballSaveArmed)
        {
            BallSaveTimer = BallSaveDurationSeconds;
            _ballSaveArmed = true;
        }

        bool isSkillShotCharge = charge >= Table.SkillShotSpeedMin && charge <= Table.SkillShotSpeedMax;
        _skillShotWindow = isSkillShotCharge ? 4.5 : 0.0;

        SetDmd(isSkillShotCharge ? "TIRO DE HABILIDAD" : "¡EN JUEGO!", "BALL SAVE 8s", 2.0);
        Emit(PinballEventKind.Launch, $"Lanzamiento {(int)(charge * 100)}%");
    }

    public void Nudge(double directionX = 0.0, double directionY = -1.0)
    {
        if (IsGameOver || IsPaused) return;

        // Limpiar avisos fuera de la ventana temporal móvil
        while (_nudgeTimestamps.Count > 0 && ElapsedSeconds - _nudgeTimestamps.Peek() > TiltWarningWindowSeconds)
        {
            _nudgeTimestamps.Dequeue();
        }

        _nudgeTimestamps.Enqueue(ElapsedSeconds);
        TiltWarnings = _nudgeTimestamps.Count;

        NudgeShakeTimer = 0.16;
        Vec2 dir = new Vec2(directionX, directionY).Normalized();
        if (dir == Vec2.Zero) dir = new Vec2(0.0, -1.0);
        NudgeShakeVector = dir * 9.0;

        if (IsTilted) return;

        if (TiltWarnings >= TiltThresholdWarnings)
        {
            IsTilted = true;
            TiltsCount++;
            LeftFlipper.IsPressed = false;
            RightFlipper.IsPressed = false;
            SetDmd("¡TILT!", "FLIPPERS DESACTIVADOS", 4.0);
            AddHighlight($"TILT en bola {CurrentBallNumber}");
            Emit(PinballEventKind.Tilt, "¡TILT!");
            return;
        }

        // Aplicar impulso físico a todas las bolas activas fuera del carril de lanzamiento
        foreach (var ball in Balls.Where(b => b.Active && !b.InShooterLane))
        {
            ball.Velocity = (ball.Velocity + dir * 135.0).ClampedLength(Table.MaxBallSpeed);
        }

        SetDmd($"AVISO TILT {TiltWarnings}/{TiltThresholdWarnings - 1}", "CUIDADO CON EL GOLPE", 1.8);
        Emit(PinballEventKind.NudgeWarning, $"TILT WARNING {TiltWarnings}/{TiltThresholdWarnings - 1}");
    }

    public void Update(double deltaSeconds)
    {
        if (IsPaused || IsGameOver) return;

        double clamped = Math.Clamp(deltaSeconds, 0.0, 0.1);
        _accumulator += clamped;

        while (_accumulator >= FixedDt)
        {
            FixedUpdate(FixedDt);
            _accumulator -= FixedDt;
            if (IsGameOver) break;
        }
    }

    public void StepFixedTicks(int ticks)
    {
        if (IsPaused || IsGameOver) return;
        for (int i = 0; i < ticks; i++)
        {
            FixedUpdate(FixedDt);
            if (IsGameOver) break;
        }
    }

    public List<PinballEvent> DrainEvents()
    {
        if (_pendingEvents.Count == 0) return new List<PinballEvent>();
        var copy = new List<PinballEvent>(_pendingEvents);
        _pendingEvents.Clear();
        return copy;
    }

    public void AddDirectScore(long points, string reason = "Bonus")
    {
        if (points <= 0) return;
        Score += points;
        if (Score > HighScore) HighScore = Score;

        if (!_extraBallAwarded && Score >= ExtraBallThreshold)
        {
            _extraBallAwarded = true;
            ExtraBalls++;
            BallsRemaining++;
            SetDmd("¡BOLA EXTRA!", $"{ExtraBallThreshold:N0} PUNTOS", 3.0);
            AddHighlight($"Bola extra obtenida en {Score:N0} pts");
            Emit(PinballEventKind.ExtraBall, "¡BOLA EXTRA!");
        }
    }

    public void TriggerMultiball(int targetTotalBalls = 3)
    {
        int activeCount = Balls.Count(b => b.Active);
        int toSpawn = Math.Max(0, targetTotalBalls - activeCount);
        if (toSpawn == 0) return;

        for (int i = 0; i < toSpawn; i++)
        {
            double angle = -Math.PI * 0.65 + (i * 0.55) + (_rng.NextDouble() - 0.5) * 0.25;
            var b = new BallState
            {
                Id = _nextBallId++,
                Position = Table.MultiballSpawn + new Vec2((i - 0.5) * 32.0, 0.0),
                Velocity = new Vec2(Math.Cos(angle) * 360.0, Math.Sin(angle) * 360.0),
                Radius = Table.BallRadius,
                InShooterLane = false,
                Active = true
            };
            Balls.Add(b);
        }

        MultiballsTriggered++;
        JackpotLit = true;
        BallSaveTimer = Math.Max(BallSaveTimer, 6.0);
        SetDmd("¡MULTIBOLA!", $"JACKPOT {JackpotPoints:N0}", 3.5);
        AddHighlight($"MULTIBOLA activada (bola {CurrentBallNumber})");
        Emit(PinballEventKind.MultiballStart, "¡MULTIBOLA!");
    }

    public PinballSummary BuildSummary() => new(
        TableId: Table.Id,
        TableName: Table.Name,
        Seed: Seed,
        FinalScore: Score,
        HighScore: HighScore,
        BallsPlayed: Math.Max(BallsPlayed, CurrentBallNumber),
        MaxMultiplier: MaxMultiplierReached,
        BumperHits: BumperHits,
        DropBanksCompleted: DropBanksCompleted,
        MultiballsTriggered: MultiballsTriggered,
        RolloversCompleted: RolloversCompleted,
        BallSaves: BallSavesCount,
        Tilts: TiltsCount,
        ElapsedSeconds: ElapsedSeconds,
        Highlights: _highlights.ToList(),
        KickbacksTriggered: KickbacksTriggered);

    private void FixedUpdate(double dt)
    {
        ElapsedSeconds += dt;

        // Actualizar temporizadores visuales y de estado
        if (DmdMessageTimer > 0.0) DmdMessageTimer = Math.Max(0.0, DmdMessageTimer - dt);
        if (NudgeShakeTimer > 0.0) NudgeShakeTimer = Math.Max(0.0, NudgeShakeTimer - dt);
        if (KickbackFlashTimer > 0.0) KickbackFlashTimer = Math.Max(0.0, KickbackFlashTimer - dt);
        if (_skillShotWindow > 0.0) _skillShotWindow = Math.Max(0.0, _skillShotWindow - dt);

        if (BallSaveTimer > 0.0 && !Balls.All(b => b.InShooterLane))
        {
            BallSaveTimer = Math.Max(0.0, BallSaveTimer - dt);
        }

        // Decaimiento de advertencias de Tilt
        while (_nudgeTimestamps.Count > 0 && ElapsedSeconds - _nudgeTimestamps.Peek() > TiltWarningWindowSeconds)
        {
            _nudgeTimestamps.Dequeue();
            TiltWarnings = _nudgeTimestamps.Count;
        }

        if (PlungerCharging)
        {
            PlungerCharge = Math.Min(1.0, PlungerCharge + PlungerChargeRate * dt);
        }

        foreach (var b in Bumpers) if (b.FlashTimer > 0.0) b.FlashTimer = Math.Max(0.0, b.FlashTimer - dt);
        foreach (var s in Slingshots) if (s.FlashTimer > 0.0) s.FlashTimer = Math.Max(0.0, s.FlashTimer - dt);
        foreach (var d in DropTargets) if (d.FlashTimer > 0.0) d.FlashTimer = Math.Max(0.0, d.FlashTimer - dt);
        foreach (var r in Rollovers)
        {
            if (r.FlashTimer > 0.0) r.FlashTimer = Math.Max(0.0, r.FlashTimer - dt);
            if (r.CooldownTimer > 0.0) r.CooldownTimer = Math.Max(0.0, r.CooldownTimer - dt);
        }

        // Actualizar flippers
        PinballPhysics.StepFlipper(LeftFlipper, dt, IsTilted);
        PinballPhysics.StepFlipper(RightFlipper, dt, IsTilted);

        bool activeKickers = !IsTilted;

        // Integrar y resolver colisiones de cada bola
        for (int i = 0; i < Balls.Count; i++)
        {
            var ball = Balls[i];
            if (!ball.Active) continue;

            // Gravedad y arrastre aerodinámico suave
            double drag = Math.Max(0.0, 1.0 - Table.AirDrag * dt);
            ball.Velocity = new Vec2(ball.Velocity.X * drag, (ball.Velocity.Y + Table.Gravity * dt) * drag);
            ball.Velocity = ball.Velocity.ClampedLength(Table.MaxBallSpeed);
            ball.Position += ball.Velocity * dt;

            // Colisión contra paredes y compuerta unidireccional
            for (int w = 0; w < Table.Walls.Count; w++)
            {
                PinballPhysics.ResolveBallVsSegment(ball, Table.Walls[w], out _, out _);
            }

            // Salvaguarda geométrica exterior para impedir cualquier túnel numérico
            double minX = 20.0 + ball.Radius;
            double maxX = 576.0 - ball.Radius;
            double minY = 24.0 + ball.Radius;
            if (ball.Position.X < minX)
            {
                ball.Position = new Vec2(minX, ball.Position.Y);
                if (ball.Velocity.X < 0) ball.Velocity = new Vec2(-ball.Velocity.X * 0.45, ball.Velocity.Y);
            }
            if (ball.Position.X > maxX)
            {
                ball.Position = new Vec2(maxX, ball.Position.Y);
                if (ball.Velocity.X > 0) ball.Velocity = new Vec2(-ball.Velocity.X * 0.45, ball.Velocity.Y);
            }
            if (ball.Position.Y < minY)
            {
                ball.Position = new Vec2(ball.Position.X, minY);
                if (ball.Velocity.Y < 0) ball.Velocity = new Vec2(ball.Velocity.X, -ball.Velocity.Y * 0.35);
            }

            // Marcar si ya salió del carril del émbolo
            if (ball.InShooterLane && ball.Position.X < Table.ShooterLaneX - ball.Radius * 0.6)
            {
                ball.InShooterLane = false;
            }

            // Flippers
            PinballPhysics.ResolveBallVsFlipper(ball, LeftFlipper, Table.MaxBallSpeed, out _);
            PinballPhysics.ResolveBallVsFlipper(ball, RightFlipper, Table.MaxBallSpeed, out _);

            // Pop Bumpers
            foreach (var bumper in Bumpers)
            {
                if (PinballPhysics.ResolveBallVsBumper(ball, bumper, activeKickers))
                {
                    long pts = bumper.BasePoints * Multiplier;
                    BumperHits++;
                    AddDirectScore(pts, "Pop Bumper");
                    Emit(PinballEventKind.BumperHit, $"BUMPER +{pts}", pts);

                    if (JackpotLit && IsMultiballActive)
                    {
                        AwardJackpot();
                    }
                }
            }

            // Slingshots
            foreach (var sling in Slingshots)
            {
                if (PinballPhysics.ResolveBallVsSlingshot(ball, sling, activeKickers))
                {
                    long pts = sling.BasePoints * Multiplier;
                    AddDirectScore(pts, "Slingshot");
                    Emit(PinballEventKind.SlingshotHit, $"SLING +{pts}", pts);
                }
            }

            // Drop Targets
            bool hitTarget = false;
            foreach (var target in DropTargets)
            {
                if (PinballPhysics.ResolveBallVsDropTarget(ball, target))
                {
                    hitTarget = true;
                    long pts = target.BasePoints * Multiplier;
                    _endOfBallBonusAccumulator += 250;
                    AddDirectScore(pts, "Drop Target");
                    Emit(PinballEventKind.DropTargetHit, $"BLANCO +{pts}", pts);
                }
            }
            if (hitTarget && DropTargets.All(t => t.IsDown))
            {
                CompleteDropTargetBank();
            }

            // Rollover Lanes (A-I-G)
            if (!ball.InShooterLane && !IsTilted)
            {
                foreach (var lane in Rollovers)
                {
                    if (lane.CooldownTimer > 0.0) continue;
                    double dist = ball.Position.DistanceTo(lane.Position);
                    if (dist <= lane.Radius + ball.Radius * 0.4)
                    {
                        lane.CooldownTimer = 0.55;
                        lane.FlashTimer = 0.40;
                        lane.IsLit = true;
                        long pts = 200L * Multiplier;
                        if (_skillShotWindow > 0.0)
                        {
                            _skillShotWindow = 0.0;
                            long skillPts = 2_500L;
                            AddDirectScore(skillPts, "Skill Shot");
                            SetDmd("¡SKILL SHOT!", $"+{skillPts:N0} PTS", 2.5);
                            AddHighlight("SKILL SHOT en carril superior");
                            Emit(PinballEventKind.SkillShot, "¡SKILL SHOT!", skillPts);
                        }
                        AddDirectScore(pts, $"Carril {lane.Label}");
                        Emit(PinballEventKind.RolloverLit, $"CARRIL {lane.Label}", pts);

                        if (Rollovers.All(r => r.IsLit))
                        {
                            CompleteRolloverLanes();
                        }
                    }
                }
            }

            // Kickback en el outlane izquierdo (entre x=20 y x=68, cerca del fondo y=715..785)
            if (KickbackLit &&
                !ball.InShooterLane &&
                !IsTilted &&
                ball.Position.X >= 20.0 &&
                ball.Position.X <= 68.0 &&
                ball.Position.Y >= 715.0 &&
                ball.Position.Y <= 785.0 &&
                ball.Velocity.Y >= 0.0)
            {
                KickbackLit = false;
                KickbackFlashTimer = 0.45;
                KickbacksTriggered++;
                BallSavesCount++;
                ball.Position = new Vec2(44.0, 718.0);
                ball.Velocity = new Vec2(16.0, -1080.0);
                SetDmd("¡KICKBACK!", "OUTLANE SALVADO", 2.2);
                AddHighlight($"KICKBACK salvó la bola {CurrentBallNumber}");
                Emit(PinballEventKind.KickbackFired, "¡KICKBACK!");
            }

            // Salvaguarda anti-atasco (sin interferir con el cradle intencional en flipper levantado)
            bool cradledOnLeft = LeftFlipper.IsPressed && !IsTilted &&
                ball.Position.DistanceTo(LeftFlipper.Pivot) <= LeftFlipper.Length + ball.Radius + 16.0 &&
                ball.Position.Y <= LeftFlipper.Pivot.Y + 12.0;
            bool cradledOnRight = RightFlipper.IsPressed && !IsTilted &&
                ball.Position.DistanceTo(RightFlipper.Pivot) <= RightFlipper.Length + ball.Radius + 16.0 &&
                ball.Position.Y <= RightFlipper.Pivot.Y + 12.0;
            if (!ball.InShooterLane && !cradledOnLeft && !cradledOnRight && ball.Velocity.Length < 14.0)
            {
                ball.SleepTimer += dt;
                if (ball.SleepTimer >= 1.25)
                {
                    ball.SleepTimer = 0.0;
                    double dirX = ball.Position.X < 276.0 ? 1.0 : -1.0;
                    ball.Velocity = new Vec2(dirX * 95.0, ball.Position.Y > 700.0 ? 60.0 : -125.0);
                }
            }
            else
            {
                ball.SleepTimer = 0.0;
            }

            // Registrar estela visual cada 4 pasos (60 Hz)
            ball.TrailAccumulator++;
            if (ball.TrailAccumulator >= 4)
            {
                ball.TrailAccumulator = 0;
                ball.RecordTrailPoint();
            }

            // Comprobar drenaje
            if (!ball.InShooterLane && ball.Position.Y > Table.DrainY)
            {
                ball.Active = false;
                HandleBallDrained();
            }
        }

        // Colisiones elásticas bola-vs-bola durante Multiball
        for (int i = 0; i < Balls.Count; i++)
        {
            if (!Balls[i].Active) continue;
            for (int j = i + 1; j < Balls.Count; j++)
            {
                if (!Balls[j].Active) continue;
                PinballPhysics.ResolveBallVsBall(Balls[i], Balls[j]);
            }
        }

        // Limpiar bolas inactivas sobrantes si no hay ninguna activa
        Balls.RemoveAll(b => !b.Active);
    }

    private void CompleteDropTargetBank()
    {
        DropBanksCompleted++;
        AdvanceMultiplier();
        long bankBonus = 2_000L * Multiplier;
        AddDirectScore(bankBonus, "Banco de blancos");
        _endOfBallBonusAccumulator += 1_000;

        foreach (var t in DropTargets)
        {
            t.IsDown = false;
            t.FlashTimer = 0.45;
        }

        Emit(PinballEventKind.DropBankComplete, $"BANCO COMPLETO x{Multiplier}", bankBonus);
        SetDmd($"¡BANCO x{Multiplier}!", $"+{bankBonus:N0} · MULTIBOLA", 3.0);
        TriggerMultiball(3);
    }

    private void CompleteRolloverLanes()
    {
        RolloversCompleted++;
        KickbackLit = true;
        AdvanceMultiplier();
        long laneBonus = 5_000L;
        AddDirectScore(laneBonus, "A-I-G completo");
        _endOfBallBonusAccumulator += 1_500;

        foreach (var r in Rollovers)
        {
            r.IsLit = false;
            r.FlashTimer = 0.50;
        }

        SetDmd("¡A-I-G COMPLETO!", $"+{laneBonus:N0} · x{Multiplier} · KICKBACK ON", 2.8);
        AddHighlight($"Carriles A-I-G completados (x{Multiplier}, Kickback activado)");
        Emit(PinballEventKind.RolloverComplete, $"A-I-G +{laneBonus}", laneBonus);
    }

    private void AwardJackpot()
    {
        JackpotLit = false;
        AddDirectScore(JackpotPoints, "Jackpot");
        SetDmd("¡JACKPOT!", $"+{JackpotPoints:N0} PTS", 3.5);
        AddHighlight($"JACKPOT de {JackpotPoints:N0} pts en Multibola");
        Emit(PinballEventKind.Jackpot, $"JACKPOT +{JackpotPoints:N0}", JackpotPoints);
    }

    private void AdvanceMultiplier()
    {
        if (_multiplierIndex < MultiplierLadder.Length - 1)
        {
            _multiplierIndex++;
        }
        if (Multiplier > MaxMultiplierReached)
        {
            MaxMultiplierReached = Multiplier;
        }
    }

    private void HandleBallDrained()
    {
        int stillActive = Balls.Count(b => b.Active);
        if (stillActive > 0)
        {
            // Durante multiball se sigue jugando mientras quede al menos 1 bola activa
            if (stillActive == 1)
            {
                JackpotLit = false;
            }
            return;
        }

        // Ball Save: relanza automáticamente sin perder bola dentro de los primeros 8 s (una vez por bola)
        if (BallSaveTimer > 0.0 && !IsTilted)
        {
            BallSavesCount++;
            BallSaveTimer = 0.0;
            _ballSaveArmed = true; // No volver a armar Ball Save en el relanzamiento gratuito
            SpawnShooterBall();
            ReleasePlunger(0.84);
            SetDmd("¡BOLA SALVADA!", "GRACIA BALL SAVE", 2.5);
            Emit(PinballEventKind.BallSaved, "¡BALL SAVED!");
            return;
        }

        Emit(PinballEventKind.BallDrained, $"Bola {CurrentBallNumber} drenada");

        // Bonus de fin de bola (salvo en TILT)
        if (!IsTilted && _endOfBallBonusAccumulator > 0)
        {
            long bonus = _endOfBallBonusAccumulator * (long)Multiplier;
            AddDirectScore(bonus, "Bonus fin de bola");
        }
        _endOfBallBonusAccumulator = 0;

        // Restablecer TILT y advertencias al drenar bola
        IsTilted = false;
        TiltWarnings = 0;
        _nudgeTimestamps.Clear();
        JackpotLit = false;
        _ballSaveArmed = false;
        BallSaveTimer = 0.0;
        BallsPlayed++;
        BallsRemaining--;

        if (BallsRemaining <= 0)
        {
            IsGameOver = true;
            SetDmd("GAME OVER", $"SCORE {Score:N0}", 10.0);
            Emit(PinballEventKind.GameOver, $"Fin de partida: {Score:N0} pts");
            return;
        }

        CurrentBallNumber++;
        _multiplierIndex = 0;
        SpawnShooterBall();
        SetDmd($"BOLA {CurrentBallNumber}", "PULSA ESPACIO", 3.0);
    }

    private void SpawnShooterBall()
    {
        Balls.Add(new BallState
        {
            Id = _nextBallId++,
            Position = Table.PlungerSpawn,
            Velocity = Vec2.Zero,
            Radius = Table.BallRadius,
            Active = true,
            InShooterLane = true
        });
    }

    private void SetDmd(string title, string sub, double duration)
    {
        DmdMessage = title;
        DmdSubMessage = sub;
        DmdMessageTimer = duration;
    }

    private void AddHighlight(string text)
    {
        if (_highlights.Count < 8)
        {
            _highlights.Add(text);
        }
    }

    private void Emit(PinballEventKind kind, string message, long points = 0)
    {
        _pendingEvents.Add(new PinballEvent(kind, message, points, ElapsedSeconds));
    }
}
