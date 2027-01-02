namespace BrickBreaker.Simulation;

/// <summary>
/// Sesión determinista de BrickBreaker a 120 Hz con física con sub-stepping,
/// rebote por zonas (±65°) + English, guardia anti-bucle horizontal, 5 tipos de ladrillo
/// y 7 cápsulas funcionales. Cero dependencias de Godot.
/// </summary>
public sealed class BrickBreakerSession
{
    public const double ArenaWidth = 1000.0;
    public const double ArenaHeight = 760.0;
    public const double FixedDt = 1.0 / 120.0;

    public const double BrickAreaLeft = 40.0;
    public const double BrickAreaTop = 76.0;
    public const double BrickWidth = 62.0;
    public const double BrickHeight = 26.0;
    public const double BrickGapX = 4.0;
    public const double BrickGapY = 4.0;

    public const double PaddleY = 700.0;
    public const double PaddleHeight = 16.0;
    public const double BasePaddleWidth = 128.0;
    public const double ExpandedPaddleWidth = 196.0;
    public const double PaddleSpeed = 680.0;
    public const double MaxBounceAngleRad = 65.0 * Math.PI / 180.0;
    public const double MaxBounceAngleWithEnglishRad = 70.0 * Math.PI / 180.0;
    public const double EnglishFactor = 0.34;
    public const double MinVerticalSpeedRatio = 0.24;

    public const double BallRadius = 8.5;
    public const double BaseBallSpeed = 430.0;
    public const double SlowBallSpeed = 295.0;
    public const double MaxBallSpeed = 700.0;
    public const int MaxBalls = 3;

    public const double CapsuleFallSpeed = 165.0;
    public const double LaserSpeed = 760.0;
    public const double LaserCooldown = 0.22;

    public const double LaserDuration = 12.0;
    public const double CatchDuration = 15.0;
    public const double ExpandDuration = 15.0;
    public const double SlowDuration = 12.0;
    public const double FireballDuration = 8.0;

    public const int InitialLives = 3;
    public const int MaxLives = 9;
    public const double NormalCapsuleDropChance = 0.16;
    public const int BossBonusBase = 1000;
    public const int BossBonusPerTier = 250;
    public const int BossFireballDamage = 3;
    public const int BossExplosionDamage = 2;

    public static int GetBossBonusScore(int levelNumber) =>
        BossBonusBase + ((Math.Max(1, levelNumber) / 5) * BossBonusPerTier);

    private readonly List<BrickState> _bricks = new();
    private readonly List<BallState> _balls = new();
    private readonly List<CapsuleState> _capsules = new();
    private readonly List<LaserBolt> _lasers = new();
    private readonly List<ParticleState> _particles = new();
    private readonly List<GameEvent> _events = new();
    private readonly Random _rng;

    private double _accumulator;
    private double _paddleCenterX = ArenaWidth * 0.5;
    private double _paddleVelocityX;
    private double _laserTimer;
    private double _laserCooldownTimer;
    private double _catchTimer;
    private double _expandTimer;
    private double _slowTimer;
    private double _fireballTimer;
    private double _screenShake;
    private double _elapsedSeconds;
    private double _levelClearDelay;

    private int _nextBrickId = 1;
    private int _nextBallId = 1;
    private int _nextCapsuleId = 1;
    private int _highScore;
    private int _bricksDestroyed;
    private int _maxCombo;
    private int _capsulesCollected;
    private int _extraLivesEarned;
    private int _lasersFired;
    private int _explosionsTriggered;
    private int _levelsCleared;
    private string _endReason = string.Empty;

    public int Seed { get; }
    public int LevelNumber { get; private set; }
    public string LevelName { get; private set; } = string.Empty;
    public SessionPhase Phase { get; private set; } = SessionPhase.Playing;
    public bool Paused { get; set; }
    public int Score { get; private set; }
    public int HighScore => _highScore;
    public int Lives { get; private set; } = InitialLives;
    public int ComboCount { get; private set; }
    public int ComboMultiplier => Math.Min(8, 1 + ComboCount / 3);
    public double PaddleCenterX => _paddleCenterX;
    public double PaddleWidth => _expandTimer > 0.0 ? ExpandedPaddleWidth : BasePaddleWidth;
    public double FireballRemaining => _fireballTimer;
    public double LaserRemaining => _laserTimer;
    public double CatchRemaining => _catchTimer;
    public double ExpandRemaining => _expandTimer;
    public double SlowRemaining => _slowTimer;
    public double ElapsedSeconds => _elapsedSeconds;
    public bool IsFinished => Phase is SessionPhase.Victory or SessionPhase.GameOver;
    public int DestructibleRemaining => _bricks.Count(b => b.Alive && b.IsDestructible);

    internal List<BrickState> BricksInternal => _bricks;
    internal List<BallState> BallsInternal => _balls;
    internal List<CapsuleState> CapsulesInternal => _capsules;
    internal List<LaserBolt> LasersInternal => _lasers;
    internal double PaddleVelocityXInternal => _paddleVelocityX;

    public BrickBreakerSession(int startLevel = 1, int seed = 2026, int initialHighScore = 0)
    {
        Seed = seed;
        _rng = new Random(seed);
        _highScore = Math.Max(0, initialHighScore);
        Lives = InitialLives;
        LoadLevel(Math.Clamp(startLevel, 1, LevelCatalog.TotalLevels));
    }

    public void LoadLevel(int levelNumber)
    {
        var def = LevelCatalog.GetLevel(levelNumber);
        LevelNumber = def.Number;
        LevelName = def.Name;
        Phase = SessionPhase.Playing;
        _levelClearDelay = 0.0;

        _bricks.Clear();
        _capsules.Clear();
        _lasers.Clear();
        _particles.Clear();
        ComboCount = 0;

        foreach (var b in def.Bricks)
        {
            _bricks.Add(new BrickState
            {
                Id = _nextBrickId++,
                Col = b.Col,
                Row = b.Row,
                Kind = b.Kind,
                MaxHp = b.MaxHp,
                Hp = b.MaxHp,
                ForcedCapsule = b.ForcedCapsule,
                IsBoss = b.IsBoss,
                X = BrickAreaLeft + b.Col * (BrickWidth + BrickGapX),
                Y = BrickAreaTop + b.Row * (BrickHeight + BrickGapY),
                Width = BrickWidth,
                Height = BrickHeight,
                Alive = true
            });
        }

        ResetPowerTimers();
        ResetBallOnPaddle();
    }

    public void Update(double deltaSeconds, BrickBreakerInput input)
    {
        if (Paused || IsFinished)
        {
            return;
        }

        double clampedDelta = Math.Clamp(deltaSeconds, 0.0, 0.05);
        _accumulator += clampedDelta;

        bool firstStep = true;
        while (_accumulator >= FixedDt)
        {
            var stepInput = firstStep
                ? input
                : input with { LaunchOrFirePressed = false };
            StepFixed(stepInput);
            _accumulator -= FixedDt;
            firstStep = false;

            if (IsFinished)
            {
                break;
            }
        }
    }

    public void StepFixed(BrickBreakerInput input)
    {
        if (Paused || IsFinished)
        {
            return;
        }

        _elapsedSeconds += FixedDt;
        UpdateTimers(FixedDt);
        UpdateParticles(FixedDt);
        UpdateBrickFlashes(FixedDt);

        if (Phase == SessionPhase.LevelCleared)
        {
            _levelClearDelay -= FixedDt;
            if (_levelClearDelay <= 0.0)
            {
                LoadLevel(LevelNumber + 1);
            }
            return;
        }

        UpdatePaddle(input, FixedDt);

        if (input.LaunchOrFirePressed || input.LaunchOrFireHeld)
        {
            if (HasStuckBall())
            {
                if (input.LaunchOrFirePressed)
                {
                    LaunchStuckBalls();
                }
            }
            else if (_laserTimer > 0.0 && _laserCooldownTimer <= 0.0)
            {
                FireLasers();
            }
        }

        UpdateCapsules(FixedDt);
        UpdateLasers(FixedDt);
        UpdateBalls(FixedDt);

        CheckLevelCompletion();
    }

    public IReadOnlyList<GameEvent> ConsumeEvents()
    {
        if (_events.Count == 0)
        {
            return Array.Empty<GameEvent>();
        }
        var copy = _events.ToArray();
        _events.Clear();
        return copy;
    }

    public void ApplyCapsule(CapsuleKind kind)
    {
        _capsulesCollected++;
        AddScore(100);
        Emit(GameEventKind.CapsuleCaught, 0, 1.0, new Vec2(_paddleCenterX, PaddleY), kind.DisplayName());

        switch (kind)
        {
            case CapsuleKind.Multiball:
                ActivateMultiball();
                break;
            case CapsuleKind.Laser:
                _laserTimer = LaserDuration;
                break;
            case CapsuleKind.Catch:
                _catchTimer = CatchDuration;
                break;
            case CapsuleKind.Expand:
                _expandTimer = ExpandDuration;
                ClampPaddle();
                break;
            case CapsuleKind.Slow:
                _slowTimer = SlowDuration;
                ApplySpeedToActiveBalls(SlowBallSpeed);
                break;
            case CapsuleKind.Fireball:
                _fireballTimer = FireballDuration;
                break;
            case CapsuleKind.ExtraLife:
                if (Lives < MaxLives)
                {
                    Lives++;
                    _extraLivesEarned++;
                }
                else
                {
                    AddScore(500);
                }
                Emit(GameEventKind.ExtraLife, 0, 1.0, new Vec2(_paddleCenterX, PaddleY), "+1 VIDA");
                break;
        }
    }

    public void LaunchStuckBalls()
    {
        bool launched = false;
        double speed = GetTargetBallSpeed();
        foreach (var ball in _balls)
        {
            if (!ball.StuckToPaddle)
            {
                continue;
            }
            double t = Math.Clamp(ball.StuckOffsetX / (PaddleWidth * 0.5), -0.65, 0.65);
            double angle = t * (32.0 * Math.PI / 180.0);
            if (Math.Abs(angle) < 0.14)
            {
                angle = _rng.NextDouble() < 0.5 ? -0.22 : 0.22;
            }
            ball.Velocity = new Vec2(Math.Sin(angle) * speed, -Math.Cos(angle) * speed);
            ball.StuckToPaddle = false;
            EnforceMinVerticalAngle(ball);
            launched = true;
            Emit(GameEventKind.BallLaunched, 0, 0.7, ball.Position);
        }

        if (!launched)
        {
            return;
        }
    }

    public BrickBreakerSnapshot GetSnapshot()
    {
        var bricks = new List<BrickSnapshot>(_bricks.Count);
        foreach (var b in _bricks)
        {
            if (!b.Alive)
            {
                continue;
            }
            bricks.Add(new BrickSnapshot(
                b.Id, b.Col, b.Row, b.Kind, b.Hp, b.MaxHp, b.X, b.Y, b.Width, b.Height, b.HitFlash, b.IsBoss));
        }

        var balls = new List<BallSnapshot>(_balls.Count);
        foreach (var ball in _balls)
        {
            balls.Add(new BallSnapshot(
                ball.Id, ball.Position, ball.Velocity, ball.Radius, ball.StuckToPaddle, ball.Trail.ToArray()));
        }

        var capsules = new List<CapsuleSnapshot>(_capsules.Count);
        foreach (var c in _capsules)
        {
            if (c.Alive)
            {
                capsules.Add(new CapsuleSnapshot(c.Id, c.Kind, c.Position, c.Radius));
            }
        }

        var lasers = new List<LaserSnapshot>(_lasers.Count);
        foreach (var l in _lasers)
        {
            if (l.Alive)
            {
                lasers.Add(new LaserSnapshot(l.Position));
            }
        }

        var particles = new List<ParticleSnapshot>(_particles.Count);
        foreach (var p in _particles)
        {
            particles.Add(new ParticleSnapshot(
                p.Position, Math.Clamp(p.Life / p.MaxLife, 0.0, 1.0), p.Size, p.RowColorIndex, p.IsFire));
        }

        var boss = _bricks.FirstOrDefault(b => b.IsBoss);
        int bossHp = boss is { Alive: true } ? boss.Hp : 0;
        int bossMaxHp = boss?.MaxHp ?? 0;

        return new BrickBreakerSnapshot(
            ArenaWidth,
            ArenaHeight,
            LevelNumber,
            LevelName,
            LevelCatalog.TotalLevels,
            Phase,
            Paused,
            Score,
            _highScore,
            Lives,
            ComboCount,
            ComboMultiplier,
            DestructibleRemaining,
            _paddleCenterX,
            PaddleY,
            PaddleWidth,
            PaddleHeight,
            _laserTimer,
            _catchTimer,
            _expandTimer,
            _slowTimer,
            _fireballTimer,
            _screenShake,
            Seed,
            bricks,
            balls,
            capsules,
            lasers,
            particles,
            bossHp,
            bossMaxHp);
    }

    public BrickBreakerSummary GetSummary()
    {
        bool victory = Phase == SessionPhase.Victory;
        string reason = !string.IsNullOrEmpty(_endReason)
            ? _endReason
            : victory
                ? "¡Has demolido los 20 muros arcade!"
                : "Sin vidas restantes";

        return new BrickBreakerSummary(
            IsVictory: victory,
            EndReason: reason,
            LevelReached: LevelNumber,
            LevelsCleared: _levelsCleared,
            FinalScore: Score,
            HighScore: _highScore,
            IsNewHighScore: Score > 0 && Score >= _highScore,
            Seed: Seed,
            ElapsedSeconds: _elapsedSeconds,
            BricksDestroyed: _bricksDestroyed,
            MaxCombo: _maxCombo,
            CapsulesCollected: _capsulesCollected,
            ExtraLivesEarned: _extraLivesEarned,
            LasersFired: _lasersFired,
            ExplosionsTriggered: _explosionsTriggered);
    }

    internal void BounceBallOffPaddle(BallState ball, double paddleVelocityX)
    {
        double halfWidth = PaddleWidth * 0.5;
        double normalizedOffset = Math.Clamp((ball.Position.X - _paddleCenterX) / halfWidth, -1.0, 1.0);
        double speed = Math.Clamp(ball.Velocity.Length, GetTargetBallSpeed() * 0.9, MaxBallSpeed);
        if (speed < 1.0)
        {
            speed = GetTargetBallSpeed();
        }

        double zoneAngle = normalizedOffset * MaxBounceAngleRad;
        double baseVx = Math.Sin(zoneAngle) * speed;
        double baseVy = -Math.Cos(zoneAngle) * speed;

        // English: transferencia lateral de velocidad de la paleta
        double vxWithEnglish = baseVx + paddleVelocityX * EnglishFactor;
        var next = new Vec2(vxWithEnglish, baseVy).Normalized() * speed;

        // Mantener ángulo razonable hacia arriba
        double angleFromUp = Math.Atan2(next.X, -next.Y);
        angleFromUp = Math.Clamp(angleFromUp, -MaxBounceAngleWithEnglishRad, MaxBounceAngleWithEnglishRad);
        ball.Velocity = new Vec2(Math.Sin(angleFromUp) * speed, -Math.Cos(angleFromUp) * speed);
        ball.Position = new Vec2(ball.Position.X, PaddleY - ball.Radius - 0.1);

        EnforceMinVerticalAngle(ball);
        ComboCount = 0;
        Emit(GameEventKind.PaddleBounce, 0, Math.Abs(normalizedOffset), ball.Position);
    }

    internal void EnforceMinVerticalAngle(BallState ball)
    {
        double speed = ball.Velocity.Length;
        if (speed < 1e-6)
        {
            return;
        }

        double minVy = speed * MinVerticalSpeedRatio;
        if (Math.Abs(ball.Velocity.Y) < minVy)
        {
            double signY = ball.Velocity.Y == 0.0 ? -1.0 : Math.Sign(ball.Velocity.Y);
            double signX = ball.Velocity.X == 0.0 ? 1.0 : Math.Sign(ball.Velocity.X);
            double newVy = signY * minVy;
            double newVx = signX * Math.Sqrt(Math.Max(0.0, speed * speed - newVy * newVy));
            ball.Velocity = new Vec2(newVx, newVy);
        }
    }

    internal void DamageBrick(BrickState brick, bool fromExplosionOrLaser = false, bool fireball = false)
    {
        if (!brick.Alive)
        {
            return;
        }

        if (!brick.IsDestructible)
        {
            brick.HitFlash = 0.14;
            Emit(GameEventKind.IndestructibleHit, brick.Row, 0.5, brick.Center);
            return;
        }

        int damage = fireball
            ? (brick.IsBoss ? Math.Min(brick.Hp, BossFireballDamage) : brick.Hp)
            : 1;
        brick.Hp = Math.Max(0, brick.Hp - damage);
        brick.HitFlash = 0.18;

        if (brick.Hp > 0)
        {
            ComboCount++;
            _maxCombo = Math.Max(_maxCombo, ComboCount);
            AddScore((brick.IsBoss ? 60 : 25) * ComboMultiplier);
            SpawnParticles(brick.Center, brick.Row, brick.IsBoss ? 7 : 4, brick.IsBoss);
            if (brick.IsBoss)
            {
                _screenShake = Math.Max(_screenShake, 3.5);
            }
            Emit(GameEventKind.BrickHit, brick.Row, brick.IsBoss ? 0.9 : 0.6, brick.Center);
            return;
        }

        DestroyBrick(brick, fromExplosionOrLaser);
    }

    private void DestroyBrick(BrickState brick, bool fromExplosionOrLaser)
    {
        if (!brick.Alive)
        {
            return;
        }

        brick.Alive = false;
        _bricksDestroyed++;
        ComboCount++;
        _maxCombo = Math.Max(_maxCombo, ComboCount);

        int basePoints = brick.Kind switch
        {
            BrickKind.Armored => 120,
            BrickKind.Explosive => 150,
            BrickKind.PowerBrick => 100,
            _ => 50 + (LevelCatalog.GridRows - brick.Row) * 5
        };
        AddScore(basePoints * ComboMultiplier);

        if (brick.IsBoss)
        {
            int bossBonus = GetBossBonusScore(LevelNumber);
            AddScore(bossBonus);
            _screenShake = Math.Max(_screenShake, 14.0);
            SpawnParticles(brick.Center, brick.Row, 24, isFire: true);
            Emit(GameEventKind.BrickDestroyed, brick.Row, 1.0, brick.Center, $"JEFE DESTRUIDO +{bossBonus}");
            MaybeSpawnCapsule(brick);
            return;
        }

        if (ComboCount > 0 && ComboCount % 5 == 0)
        {
            Emit(GameEventKind.ComboMilestone, brick.Row, Math.Min(1.0, ComboCount / 15.0), brick.Center,
                $"x{ComboMultiplier} COMBO");
        }

        SpawnParticles(brick.Center, brick.Row, brick.Kind == BrickKind.Explosive ? 16 : 9,
            brick.Kind == BrickKind.Explosive);

        if (brick.Kind == BrickKind.Explosive)
        {
            _explosionsTriggered++;
            _screenShake = Math.Max(_screenShake, 9.0);
            Emit(GameEventKind.BrickExploded, brick.Row, 1.0, brick.Center);
            TriggerExplosionChain(brick);
        }
        else
        {
            Emit(GameEventKind.BrickDestroyed, brick.Row, fromExplosionOrLaser ? 0.85 : 0.7, brick.Center);
        }

        MaybeSpawnCapsule(brick);
    }

    private void TriggerExplosionChain(BrickState origin)
    {
        var queue = new Queue<BrickState>();
        var visited = new HashSet<int> { origin.Id };
        queue.Enqueue(origin);

        while (queue.Count > 0)
        {
            var current = queue.Dequeue();
            foreach (var neighbor in _bricks)
            {
                if (!neighbor.Alive || !neighbor.IsDestructible || visited.Contains(neighbor.Id))
                {
                    continue;
                }

                if (Math.Abs(neighbor.Col - current.Col) <= 1 &&
                    Math.Abs(neighbor.Row - current.Row) <= 1)
                {
                    visited.Add(neighbor.Id);
                    if (neighbor.IsBoss)
                    {
                        neighbor.Hp = Math.Max(0, neighbor.Hp - BossExplosionDamage);
                        neighbor.HitFlash = 0.22;
                        if (neighbor.Hp > 0)
                        {
                            AddScore(60 * ComboMultiplier);
                            SpawnParticles(neighbor.Center, neighbor.Row, 8, isFire: true);
                            Emit(GameEventKind.BrickHit, neighbor.Row, 0.9, neighbor.Center);
                        }
                        else
                        {
                            DestroyBrick(neighbor, fromExplosionOrLaser: true);
                        }
                        continue;
                    }

                    neighbor.Hp = 0;
                    neighbor.Alive = false;
                    _bricksDestroyed++;
                    ComboCount++;
                    _maxCombo = Math.Max(_maxCombo, ComboCount);
                    AddScore((neighbor.Kind == BrickKind.Explosive ? 150 : 80) * ComboMultiplier);
                    SpawnParticles(neighbor.Center, neighbor.Row, neighbor.Kind == BrickKind.Explosive ? 14 : 7,
                        neighbor.Kind == BrickKind.Explosive);

                    if (neighbor.Kind == BrickKind.Explosive)
                    {
                        _explosionsTriggered++;
                        Emit(GameEventKind.BrickExploded, neighbor.Row, 1.0, neighbor.Center);
                        queue.Enqueue(neighbor);
                    }
                    else
                    {
                        Emit(GameEventKind.BrickDestroyed, neighbor.Row, 0.8, neighbor.Center);
                        MaybeSpawnCapsule(neighbor);
                    }
                }
            }
        }
    }

    private void MaybeSpawnCapsule(BrickState brick)
    {
        CapsuleKind kind;
        if (brick.ForcedCapsule.HasValue)
        {
            kind = brick.ForcedCapsule.Value;
        }
        else if (brick.Kind == BrickKind.PowerBrick)
        {
            kind = PickRandomCapsule();
        }
        else if (_rng.NextDouble() < NormalCapsuleDropChance)
        {
            kind = PickRandomCapsule();
        }
        else
        {
            return;
        }

        _capsules.Add(new CapsuleState
        {
            Id = _nextCapsuleId++,
            Kind = kind,
            Position = brick.Center,
            SpeedY = CapsuleFallSpeed,
            Alive = true
        });
        Emit(GameEventKind.CapsuleSpawned, brick.Row, 0.5, brick.Center, kind.ShortCode());
    }

    private CapsuleKind PickRandomCapsule()
    {
        int roll = _rng.Next(100);
        if (roll < 18) return CapsuleKind.Multiball;
        if (roll < 35) return CapsuleKind.Laser;
        if (roll < 50) return CapsuleKind.Catch;
        if (roll < 67) return CapsuleKind.Expand;
        if (roll < 81) return CapsuleKind.Slow;
        if (roll < 93) return CapsuleKind.Fireball;
        return CapsuleKind.ExtraLife;
    }

    private void ActivateMultiball()
    {
        if (_balls.Count >= MaxBalls)
        {
            AddScore(200);
            return;
        }

        var source = _balls.FirstOrDefault(b => !b.StuckToPaddle) ?? _balls.FirstOrDefault();
        if (source == null)
        {
            ResetBallOnPaddle();
            return;
        }

        if (source.StuckToPaddle)
        {
            LaunchStuckBalls();
        }

        double speed = GetTargetBallSpeed();
        double baseAngle = Math.Atan2(source.Velocity.X, -source.Velocity.Y);
        double[] offsets = { -0.38, 0.38 };

        foreach (double offset in offsets)
        {
            if (_balls.Count >= MaxBalls)
            {
                break;
            }
            double angle = Math.Clamp(baseAngle + offset, -MaxBounceAngleRad, MaxBounceAngleRad);
            var clone = new BallState
            {
                Id = _nextBallId++,
                Position = source.Position,
                Velocity = new Vec2(Math.Sin(angle) * speed, -Math.Cos(angle) * speed),
                Radius = BallRadius,
                StuckToPaddle = false
            };
            EnforceMinVerticalAngle(clone);
            _balls.Add(clone);
        }
    }

    private void FireLasers()
    {
        _laserCooldownTimer = LaserCooldown;
        double offset = Math.Max(22.0, PaddleWidth * 0.5 - 16.0);
        _lasers.Add(new LaserBolt { Position = new Vec2(_paddleCenterX - offset, PaddleY - 12.0), SpeedY = LaserSpeed });
        _lasers.Add(new LaserBolt { Position = new Vec2(_paddleCenterX + offset, PaddleY - 12.0), SpeedY = LaserSpeed });
        _lasersFired += 2;
        Emit(GameEventKind.LaserFired, 0, 0.5, new Vec2(_paddleCenterX, PaddleY - 12.0));
    }

    private void UpdateTimers(double dt)
    {
        _laserTimer = Math.Max(0.0, _laserTimer - dt);
        _laserCooldownTimer = Math.Max(0.0, _laserCooldownTimer - dt);
        _catchTimer = Math.Max(0.0, _catchTimer - dt);
        _expandTimer = Math.Max(0.0, _expandTimer - dt);
        _fireballTimer = Math.Max(0.0, _fireballTimer - dt);
        _screenShake = Math.Max(0.0, _screenShake - dt * 28.0);

        if (_slowTimer > 0.0)
        {
            _slowTimer = Math.Max(0.0, _slowTimer - dt);
            if (_slowTimer == 0.0)
            {
                ApplySpeedToActiveBalls(BaseBallSpeed);
            }
        }
    }

    private void UpdatePaddle(BrickBreakerInput input, double dt)
    {
        double prevX = _paddleCenterX;

        if (input.MouseTargetX.HasValue)
        {
            double diff = input.MouseTargetX.Value - _paddleCenterX;
            double maxMove = PaddleSpeed * 2.1 * dt;
            _paddleCenterX += Math.Clamp(diff, -maxMove, maxMove);
        }
        else if (Math.Abs(input.MoveAxis) > 0.01)
        {
            _paddleCenterX += Math.Clamp(input.MoveAxis, -1.0, 1.0) * PaddleSpeed * dt;
        }

        ClampPaddle();
        _paddleVelocityX = (_paddleCenterX - prevX) / dt;

        foreach (var ball in _balls)
        {
            if (ball.StuckToPaddle)
            {
                double maxOffset = PaddleWidth * 0.5 - ball.Radius;
                ball.StuckOffsetX = Math.Clamp(ball.StuckOffsetX, -maxOffset, maxOffset);
                ball.Position = new Vec2(_paddleCenterX + ball.StuckOffsetX, PaddleY - ball.Radius - 0.5);
            }
        }
    }

    private void ClampPaddle()
    {
        double half = PaddleWidth * 0.5;
        _paddleCenterX = Math.Clamp(_paddleCenterX, half, ArenaWidth - half);
    }

    private void UpdateCapsules(double dt)
    {
        double paddleLeft = _paddleCenterX - PaddleWidth * 0.5 - 6.0;
        double paddleRight = _paddleCenterX + PaddleWidth * 0.5 + 6.0;

        for (int i = _capsules.Count - 1; i >= 0; i--)
        {
            var c = _capsules[i];
            if (!c.Alive)
            {
                _capsules.RemoveAt(i);
                continue;
            }

            c.Position = new Vec2(c.Position.X, c.Position.Y + c.SpeedY * dt);

            bool hitsPaddle =
                c.Position.Y + c.Radius >= PaddleY &&
                c.Position.Y - c.Radius <= PaddleY + PaddleHeight &&
                c.Position.X >= paddleLeft &&
                c.Position.X <= paddleRight;

            if (hitsPaddle)
            {
                c.Alive = false;
                ApplyCapsule(c.Kind);
                _capsules.RemoveAt(i);
            }
            else if (c.Position.Y - c.Radius > ArenaHeight + 20.0)
            {
                _capsules.RemoveAt(i);
            }
        }
    }

    private void UpdateLasers(double dt)
    {
        for (int i = _lasers.Count - 1; i >= 0; i--)
        {
            var bolt = _lasers[i];
            if (!bolt.Alive)
            {
                _lasers.RemoveAt(i);
                continue;
            }

            bolt.Position = new Vec2(bolt.Position.X, bolt.Position.Y - bolt.SpeedY * dt);

            if (bolt.Position.Y < 0.0)
            {
                _lasers.RemoveAt(i);
                continue;
            }

            foreach (var brick in _bricks)
            {
                if (!brick.Alive)
                {
                    continue;
                }

                if (bolt.Position.X >= brick.X - 2.0 &&
                    bolt.Position.X <= brick.X + brick.Width + 2.0 &&
                    bolt.Position.Y >= brick.Y &&
                    bolt.Position.Y <= brick.Y + brick.Height)
                {
                    DamageBrick(brick, fromExplosionOrLaser: true, fireball: false);
                    bolt.Alive = false;
                    _lasers.RemoveAt(i);
                    break;
                }
            }
        }
    }

    private void UpdateBalls(double dt)
    {
        double maxSpeed = 0.0;
        foreach (var ball in _balls)
        {
            if (!ball.StuckToPaddle)
            {
                maxSpeed = Math.Max(maxSpeed, ball.Velocity.Length);
            }
        }

        double maxStepDist = BallRadius * 0.45;
        int substeps = Math.Clamp((int)Math.Ceiling((maxSpeed * dt) / Math.Max(1.0, maxStepDist)), 2, 16);
        double subDt = dt / substeps;
        bool isFireball = _fireballTimer > 0.0;

        for (int step = 0; step < substeps; step++)
        {
            for (int i = _balls.Count - 1; i >= 0; i--)
            {
                var ball = _balls[i];
                if (ball.StuckToPaddle)
                {
                    continue;
                }

                ball.Position += ball.Velocity * subDt;

                // Paredes izquierda / derecha / techo
                if (ball.Position.X - ball.Radius < 0.0)
                {
                    ball.Position = new Vec2(ball.Radius, ball.Position.Y);
                    ball.Velocity = new Vec2(Math.Abs(ball.Velocity.X), ball.Velocity.Y);
                    EnforceMinVerticalAngle(ball);
                    Emit(GameEventKind.WallBounce, 0, 0.35, ball.Position);
                }
                else if (ball.Position.X + ball.Radius > ArenaWidth)
                {
                    ball.Position = new Vec2(ArenaWidth - ball.Radius, ball.Position.Y);
                    ball.Velocity = new Vec2(-Math.Abs(ball.Velocity.X), ball.Velocity.Y);
                    EnforceMinVerticalAngle(ball);
                    Emit(GameEventKind.WallBounce, 0, 0.35, ball.Position);
                }

                if (ball.Position.Y - ball.Radius < 0.0)
                {
                    ball.Position = new Vec2(ball.Position.X, ball.Radius);
                    ball.Velocity = new Vec2(ball.Velocity.X, Math.Abs(ball.Velocity.Y));
                    EnforceMinVerticalAngle(ball);
                    Emit(GameEventKind.WallBounce, 0, 0.35, ball.Position);
                }

                // Colisión con la paleta
                double paddleLeft = _paddleCenterX - PaddleWidth * 0.5;
                double paddleRight = _paddleCenterX + PaddleWidth * 0.5;
                if (ball.Velocity.Y > 0.0 &&
                    ball.Position.Y + ball.Radius >= PaddleY &&
                    ball.Position.Y - ball.Radius <= PaddleY + PaddleHeight &&
                    ball.Position.X + ball.Radius >= paddleLeft &&
                    ball.Position.X - ball.Radius <= paddleRight)
                {
                    if (_catchTimer > 0.0)
                    {
                        ball.StuckToPaddle = true;
                        ball.StuckOffsetX = Math.Clamp(
                            ball.Position.X - _paddleCenterX,
                            -(PaddleWidth * 0.5 - ball.Radius),
                            PaddleWidth * 0.5 - ball.Radius);
                        ball.Position = new Vec2(_paddleCenterX + ball.StuckOffsetX, PaddleY - ball.Radius - 0.5);
                        ball.Velocity = Vec2.Zero;
                        ComboCount = 0;
                        Emit(GameEventKind.PaddleBounce, 0, 0.4, ball.Position);
                    }
                    else
                    {
                        BounceBallOffPaddle(ball, _paddleVelocityX);
                    }
                }

                // Colisión con ladrillos
                ResolveBallBricks(ball, isFireball);

                // Drenaje inferior
                if (ball.Position.Y - ball.Radius > ArenaHeight + 12.0)
                {
                    Emit(GameEventKind.BallLost, 0, 0.8, ball.Position);
                    _balls.RemoveAt(i);
                }
            }
        }

        // Actualizar rastros visuales
        foreach (var ball in _balls)
        {
            ball.Trail.Add(ball.Position);
            if (ball.Trail.Count > 12)
            {
                ball.Trail.RemoveAt(0);
            }
        }

        if (_balls.Count == 0)
        {
            HandleLifeLost();
        }
    }

    private void ResolveBallBricks(BallState ball, bool isFireball)
    {
        for (int i = 0; i < _bricks.Count; i++)
        {
            var brick = _bricks[i];
            if (!brick.Alive)
            {
                continue;
            }

            double closestX = Math.Clamp(ball.Position.X, brick.X, brick.X + brick.Width);
            double closestY = Math.Clamp(ball.Position.Y, brick.Y, brick.Y + brick.Height);
            double dx = ball.Position.X - closestX;
            double dy = ball.Position.Y - closestY;
            double distSq = dx * dx + dy * dy;

            if (distSq > ball.Radius * ball.Radius)
            {
                continue;
            }

            // Fireball atraviesa ladrillos destructibles sin rebotar
            if (isFireball && brick.IsDestructible)
            {
                DamageBrick(brick, fromExplosionOrLaser: false, fireball: true);
                continue;
            }

            double overlapLeft = (ball.Position.X + ball.Radius) - brick.X;
            double overlapRight = (brick.X + brick.Width) - (ball.Position.X - ball.Radius);
            double overlapTop = (ball.Position.Y + ball.Radius) - brick.Y;
            double overlapBottom = (brick.Y + brick.Height) - (ball.Position.Y - ball.Radius);

            double minOverlapX = Math.Min(overlapLeft, overlapRight);
            double minOverlapY = Math.Min(overlapTop, overlapBottom);

            if (minOverlapX < minOverlapY)
            {
                if (overlapLeft < overlapRight)
                {
                    ball.Position = new Vec2(brick.X - ball.Radius - 0.05, ball.Position.Y);
                    ball.Velocity = new Vec2(-Math.Abs(ball.Velocity.X), ball.Velocity.Y);
                }
                else
                {
                    ball.Position = new Vec2(brick.X + brick.Width + ball.Radius + 0.05, ball.Position.Y);
                    ball.Velocity = new Vec2(Math.Abs(ball.Velocity.X), ball.Velocity.Y);
                }
            }
            else
            {
                if (overlapTop < overlapBottom)
                {
                    ball.Position = new Vec2(ball.Position.X, brick.Y - ball.Radius - 0.05);
                    ball.Velocity = new Vec2(ball.Velocity.X, -Math.Abs(ball.Velocity.Y));
                }
                else
                {
                    ball.Position = new Vec2(ball.Position.X, brick.Y + brick.Height + ball.Radius + 0.05);
                    ball.Velocity = new Vec2(ball.Velocity.X, Math.Abs(ball.Velocity.Y));
                }
            }

            EnforceMinVerticalAngle(ball);
            DamageBrick(brick, fromExplosionOrLaser: false, fireball: false);
            break;
        }
    }

    private void HandleLifeLost()
    {
        Lives = Math.Max(0, Lives - 1);
        ComboCount = 0;
        ResetPowerTimers();
        _capsules.Clear();
        _lasers.Clear();
        _screenShake = Math.Max(_screenShake, 10.0);

        if (Lives <= 0)
        {
            Phase = SessionPhase.GameOver;
            _endReason = "Sin vidas restantes";
            Emit(GameEventKind.GameOver, 0, 1.0, new Vec2(_paddleCenterX, PaddleY));
            return;
        }

        Emit(GameEventKind.LifeLost, 0, 1.0, new Vec2(_paddleCenterX, PaddleY));
        ResetBallOnPaddle();
    }

    private void CheckLevelCompletion()
    {
        if (Phase != SessionPhase.Playing || DestructibleRemaining > 0)
        {
            return;
        }

        _levelsCleared++;
        AddScore(500 * LevelNumber);

        if (LevelNumber >= LevelCatalog.TotalLevels)
        {
            Phase = SessionPhase.Victory;
            _endReason = "¡Victoria total en los 20 niveles arcade!";
            Emit(GameEventKind.Victory, 0, 1.0, new Vec2(ArenaWidth * 0.5, ArenaHeight * 0.4));
        }
        else
        {
            Phase = SessionPhase.LevelCleared;
            _levelClearDelay = 0.85;
            Emit(GameEventKind.LevelCleared, 0, 1.0, new Vec2(ArenaWidth * 0.5, ArenaHeight * 0.4),
                $"NIVEL {LevelNumber} COMPLETADO");
        }
    }

    private void ResetPowerTimers()
    {
        _laserTimer = 0.0;
        _laserCooldownTimer = 0.0;
        _catchTimer = 0.0;
        _expandTimer = 0.0;
        _slowTimer = 0.0;
        _fireballTimer = 0.0;
    }

    private void ResetBallOnPaddle()
    {
        _balls.Clear();
        _paddleCenterX = ArenaWidth * 0.5;
        _balls.Add(new BallState
        {
            Id = _nextBallId++,
            Position = new Vec2(_paddleCenterX, PaddleY - BallRadius - 0.5),
            Velocity = Vec2.Zero,
            Radius = BallRadius,
            StuckToPaddle = true,
            StuckOffsetX = 0.0
        });
    }

    private bool HasStuckBall() => _balls.Any(b => b.StuckToPaddle);

    private double GetTargetBallSpeed()
    {
        if (_slowTimer > 0.0)
        {
            return SlowBallSpeed;
        }
        double levelBonus = (LevelNumber - 1) * 7.5;
        return Math.Clamp(BaseBallSpeed + levelBonus, BaseBallSpeed, MaxBallSpeed);
    }

    private void ApplySpeedToActiveBalls(double speed)
    {
        foreach (var ball in _balls)
        {
            if (ball.StuckToPaddle || ball.Velocity.Length < 1e-6)
            {
                continue;
            }
            ball.Velocity = ball.Velocity.Normalized() * speed;
            EnforceMinVerticalAngle(ball);
        }
    }

    private void UpdateParticles(double dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life -= dt;
            if (p.Life <= 0.0)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Position += p.Velocity * dt;
            p.Velocity = new Vec2(p.Velocity.X * 0.96, p.Velocity.Y + 260.0 * dt);
        }
    }

    private void UpdateBrickFlashes(double dt)
    {
        foreach (var brick in _bricks)
        {
            if (brick.HitFlash > 0.0)
            {
                brick.HitFlash = Math.Max(0.0, brick.HitFlash - dt);
            }
        }
    }

    private void SpawnParticles(Vec2 center, int rowIndex, int count, bool isFire)
    {
        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.PI * 2.0;
            double speed = isFire ? (90.0 + _rng.NextDouble() * 240.0) : (60.0 + _rng.NextDouble() * 170.0);
            double life = isFire ? (0.35 + _rng.NextDouble() * 0.35) : (0.25 + _rng.NextDouble() * 0.25);
            _particles.Add(new ParticleState
            {
                Position = center,
                Velocity = new Vec2(Math.Cos(angle) * speed, Math.Sin(angle) * speed - 40.0),
                Life = life,
                MaxLife = life,
                Size = isFire ? (4.0 + _rng.NextDouble() * 5.0) : (3.0 + _rng.NextDouble() * 3.5),
                RowColorIndex = rowIndex,
                IsFire = isFire
            });
        }
    }

    private void AddScore(int points)
    {
        Score += Math.Max(0, points);
        if (Score > _highScore)
        {
            _highScore = Score;
        }
    }

    private void Emit(GameEventKind kind, int row, double intensity, Vec2 pos, string text = "")
    {
        _events.Add(new GameEvent(kind, row, intensity, pos, text));
    }
}
