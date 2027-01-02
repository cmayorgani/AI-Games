using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Pong.Simulation.Tests")]

namespace Pong.Simulation;

public sealed class PongSession
{
    public const double FixedDt = 1.0 / 120.0;
    public const double CourtWidth = 1280.0;
    public const double CourtHeight = 720.0;

    public const double PaddleMarginX = 48.0;
    public const double PaddleWidth = 18.0;
    public const double BasePaddleHeight = 120.0;
    public const double MinPaddleHeight = 46.0;
    public const double PaddleSpeed = 620.0;

    public const double BallRadius = 11.0;
    public const double BaseBallSpeed = 480.0;
    public const double MaxBallSpeed = 1080.0;
    public const double SpeedIncreasePerHit = 38.0;
    public const double MinHorizontalSpeedRatio = 0.34;

    public const double MaxBounceAngleRad = Math.PI / 3.0; // ±60°
    public const double MaxServeAngleRad = Math.PI / 10.0; // ±18°
    public const double ServeDelaySeconds = 0.9;

    public const double MaxSpin = 1.65;
    public const double SpinTransferFactor = 0.0021; // normalized spin per px/s paddle velocity
    public const double SpinCurveAcceleration = 520.0; // px/s² vertical curve per unit spin
    public const double SpinDecayRate = 0.35; // gentle decay per second

    public const int MultiballRallyThreshold = 8;
    public const int MaxActiveBalls = 2;

    public const double ShrinkPerPoint = 8.0;
    public const double ShrinkPerRallyStep = 2.0;

    private sealed class BallState
    {
        public int Id { get; init; }
        public Vec2 Position { get; set; }
        public Vec2 Velocity { get; set; }
        public double Radius { get; init; }
        public double Spin { get; set; }
        public double Speed { get; set; }
    }

    private sealed class BumperState
    {
        public Vec2 Position { get; init; }
        public double Radius { get; init; }
        public double FlashTimer { get; set; }
    }

    private readonly record struct AiProfile(
        double MaxSpeed,
        double ReactionInterval,
        double ErrorAmplitude,
        double PredictiveFactor,
        double IdleReturnFactor);

    private readonly List<BallState> _balls = new();
    private readonly List<BumperState> _bumpers = new();
    private readonly List<PongEvent> _pendingEvents = new();
    private readonly Random _rng;
    private PongConfig _config;
    private int _targetScore;
    private int _tournamentStage = -1;
    private TournamentOpponent? _activeOpponent;

    private int _nextBallId = 1;
    private int _leftScore;
    private int _rightScore;
    private int _currentRally;
    private int _bestRally;
    private int _totalPaddleHits;
    private int _multiballActivations;
    private bool _multiballSpawnedThisRally;

    private double _leftPaddleY = CourtHeight * 0.5;
    private double _rightPaddleY = CourtHeight * 0.5;
    private double _leftPaddleHeight = BasePaddleHeight;
    private double _rightPaddleHeight = BasePaddleHeight;
    private double _leftPaddleVelocity;
    private double _rightPaddleVelocity;

    private double _serveTimer;
    private int _nextServeDirection = 1; // +1 right, -1 left
    private double _elapsedSeconds;
    private bool _isFinished;
    private PongWinner _winner = PongWinner.None;

    // AI state (fair reaction delay & bounded error)
    private double _aiReactionTimer;
    private double _aiTargetY = CourtHeight * 0.5;
    private double _aiErrorOffset;

    public PongConfig Config => _config;
    public int TournamentStage => _tournamentStage;
    public TournamentOpponent? ActiveOpponent => _activeOpponent;
    public double LeftPaddleX => PaddleMarginX + (PaddleWidth * 0.5);
    public double RightPaddleX => CourtWidth - PaddleMarginX - (PaddleWidth * 0.5);
    public bool IsFinished => _isFinished;
    public PongWinner Winner => _winner;
    public int LeftScore => _leftScore;
    public int RightScore => _rightScore;
    public int CurrentRally => _currentRally;
    public int BestRally => _bestRally;
    public double ServeTimer => _serveTimer;
    public int NextServeDirection => _nextServeDirection;
    public double ElapsedSeconds => _elapsedSeconds;

    public PongSession(PongConfig? config = null)
    {
        _config = config ?? new PongConfig();
        _targetScore = _config.NormalizedTargetScore();
        _rng = new Random(_config.Seed);

        RebuildBumpersForModifier(_config.Modifier);

        // Initial serve direction determined by seed.
        _nextServeDirection = _rng.Next(2) == 0 ? -1 : 1;
        PrepareServe(_nextServeDirection);
    }

    public static IReadOnlyList<TournamentOpponent> TournamentOpponents { get; } = Array.AsReadOnly(new[]
    {
        new TournamentOpponent(0, "Cadete", "Aspirante de neón", AiDifficulty.Facil, PongModifier.ClasicoPuro, 5),
        new TournamentOpponent(1, "Rápido", "Velocista del borde", AiDifficulty.Normal, PongModifier.BumpersCentrales, 7),
        new TournamentOpponent(2, "Efecto", "Maestro del giro", AiDifficulty.Dificil, PongModifier.PalasEncogibles, 7),
        new TournamentOpponent(3, "Maestro", "Campeón de la cancha", AiDifficulty.Maestro, PongModifier.MultibolaRally, 11)
    });

    public TournamentOpponent SetTournamentStage(int index)
    {
        int clamped = Math.Clamp(index, 0, TournamentOpponents.Count - 1);
        var opponent = TournamentOpponents[clamped];
        _tournamentStage = clamped;
        _activeOpponent = opponent;
        _config = _config with
        {
            Mode = PongMode.OnePlayerVsAi,
            Difficulty = opponent.Difficulty,
            Modifier = opponent.Modifier,
            TargetScore = opponent.TargetScore
        };
        _targetScore = _config.NormalizedTargetScore();
        _leftScore = 0;
        _rightScore = 0;
        _currentRally = 0;
        _bestRally = 0;
        _totalPaddleHits = 0;
        _multiballActivations = 0;
        _multiballSpawnedThisRally = false;
        _leftPaddleHeight = BasePaddleHeight;
        _rightPaddleHeight = BasePaddleHeight;
        _leftPaddleY = CourtHeight * 0.5;
        _rightPaddleY = CourtHeight * 0.5;
        _isFinished = false;
        _winner = PongWinner.None;
        _aiReactionTimer = 0.0;
        _aiTargetY = CourtHeight * 0.5;
        RebuildBumpersForModifier(_config.Modifier);
        PrepareServe(_nextServeDirection);
        return opponent;
    }

    private void RebuildBumpersForModifier(PongModifier modifier)
    {
        _bumpers.Clear();
        if (modifier == PongModifier.BumpersCentrales)
        {
            _bumpers.Add(new BumperState
            {
                Position = new Vec2(CourtWidth * 0.5, CourtHeight * 0.30),
                Radius = 36.0
            });
            _bumpers.Add(new BumperState
            {
                Position = new Vec2(CourtWidth * 0.5, CourtHeight * 0.70),
                Radius = 36.0
            });
        }
    }

    public static AiDifficulty[] AllDifficulties { get; } =
    {
        AiDifficulty.Facil,
        AiDifficulty.Normal,
        AiDifficulty.Dificil,
        AiDifficulty.Maestro
    };

    public PongSnapshot Step(PongInput input, double dt = FixedDt)
    {
        _pendingEvents.Clear();

        if (_isFinished || dt <= 0.0)
        {
            return GetSnapshot();
        }

        double clampedDt = Math.Min(dt, 0.05);
        _elapsedSeconds += clampedDt;

        // Fade bumper glow timers.
        for (int i = 0; i < _bumpers.Count; i++)
        {
            if (_bumpers[i].FlashTimer > 0.0)
            {
                _bumpers[i].FlashTimer = Math.Max(0.0, _bumpers[i].FlashTimer - clampedDt);
            }
        }

        UpdatePaddles(input, clampedDt);

        if (_serveTimer > 0.0)
        {
            _serveTimer = Math.Max(0.0, _serveTimer - clampedDt);
            if (_serveTimer <= 0.0)
            {
                LaunchServeBall(_nextServeDirection);
            }
            return GetSnapshot();
        }

        if (_balls.Count == 0)
        {
            PrepareServe(_nextServeDirection);
            return GetSnapshot();
        }

        // Sub-stepping so balls never tunnel past paddles or bumpers even at max speed.
        double maxSpeed = 0.0;
        for (int i = 0; i < _balls.Count; i++)
        {
            if (_balls[i].Speed > maxSpeed)
            {
                maxSpeed = _balls[i].Speed;
            }
        }

        double maxTravel = maxSpeed * clampedDt;
        int subSteps = Math.Clamp((int)Math.Ceiling(maxTravel / (BallRadius * 0.45)), 1, 16);
        double subDt = clampedDt / subSteps;

        for (int s = 0; s < subSteps && !_isFinished && _serveTimer <= 0.0; s++)
        {
            StepBallsSub(subDt);
        }

        return GetSnapshot();
    }

    public PongSnapshot GetSnapshot()
    {
        var ballSnapshots = new List<PongBallSnapshot>(_balls.Count);
        for (int i = 0; i < _balls.Count; i++)
        {
            var b = _balls[i];
            ballSnapshots.Add(new PongBallSnapshot(b.Id, b.Position, b.Velocity, b.Radius, b.Spin, b.Speed));
        }

        var bumperSnapshots = new List<PongBumperSnapshot>(_bumpers.Count);
        for (int i = 0; i < _bumpers.Count; i++)
        {
            var bmp = _bumpers[i];
            bumperSnapshots.Add(new PongBumperSnapshot(bmp.Position, bmp.Radius, bmp.FlashTimer));
        }

        var events = _pendingEvents.Count == 0
            ? Array.Empty<PongEvent>()
            : _pendingEvents.ToArray();

        return new PongSnapshot(
            CourtWidth,
            CourtHeight,
            _config.Mode,
            _config.Difficulty,
            _config.Modifier,
            _targetScore,
            _leftScore,
            _rightScore,
            _leftPaddleY,
            _leftPaddleHeight,
            _leftPaddleVelocity,
            _rightPaddleY,
            _rightPaddleHeight,
            _rightPaddleVelocity,
            PaddleWidth,
            LeftPaddleX,
            RightPaddleX,
            _currentRally,
            _bestRally,
            _serveTimer,
            _nextServeDirection,
            _isFinished,
            _winner,
            _elapsedSeconds,
            ballSnapshots,
            bumperSnapshots,
            events);
    }

    public PongSummary BuildSummary()
    {
        return new PongSummary(
            _config.Mode,
            _config.Difficulty,
            _config.Modifier,
            _targetScore,
            _leftScore,
            _rightScore,
            _winner,
            _bestRally,
            _totalPaddleHits,
            _multiballActivations,
            _elapsedSeconds,
            _config.Seed);
    }

    public IReadOnlyList<PongEvent> DrainEvents()
    {
        if (_pendingEvents.Count == 0)
        {
            return Array.Empty<PongEvent>();
        }
        var copy = _pendingEvents.ToArray();
        _pendingEvents.Clear();
        return copy;
    }

    internal void ForceBallStateForTest(Vec2 position, Vec2 velocity, double spin = 0.0, bool clearServe = true)
    {
        _balls.Clear();
        if (clearServe)
        {
            _serveTimer = 0.0;
        }
        double speed = Math.Clamp(velocity.Length, BaseBallSpeed * 0.5, MaxBallSpeed);
        Vec2 dir = velocity.Normalized();
        if (dir.LengthSquared <= 1e-12)
        {
            dir = new Vec2(1.0, 0.0);
        }
        _balls.Add(new BallState
        {
            Id = _nextBallId++,
            Position = position,
            Velocity = dir * speed,
            Radius = BallRadius,
            Spin = Math.Clamp(spin, -MaxSpin, MaxSpin),
            Speed = speed
        });
    }

    internal void ForcePaddleStateForTest(double leftY, double rightY, double? leftHeight = null, double? rightHeight = null)
    {
        if (leftHeight.HasValue)
        {
            _leftPaddleHeight = Math.Clamp(leftHeight.Value, MinPaddleHeight, BasePaddleHeight);
        }
        if (rightHeight.HasValue)
        {
            _rightPaddleHeight = Math.Clamp(rightHeight.Value, MinPaddleHeight, BasePaddleHeight);
        }
        _leftPaddleY = ClampPaddleY(leftY, _leftPaddleHeight);
        _rightPaddleY = ClampPaddleY(rightY, _rightPaddleHeight);
    }

    internal void ForceRallyForTest(int rally)
    {
        _currentRally = Math.Max(0, rally);
        if (_currentRally > _bestRally)
        {
            _bestRally = _currentRally;
        }
    }

    internal void ForceScoresForTest(int leftScore, int rightScore)
    {
        _leftScore = Math.Max(0, leftScore);
        _rightScore = Math.Max(0, rightScore);
    }

    internal static double GetAiMaxSpeedForTest(AiDifficulty difficulty) => GetAiProfile(difficulty).MaxSpeed;
    internal static double GetAiReactionIntervalForTest(AiDifficulty difficulty) => GetAiProfile(difficulty).ReactionInterval;
    internal static double GetAiErrorAmplitudeForTest(AiDifficulty difficulty) => GetAiProfile(difficulty).ErrorAmplitude;

    private static AiProfile GetAiProfile(AiDifficulty difficulty) => difficulty switch
    {
        AiDifficulty.Facil => new AiProfile(
            MaxSpeed: 290.0,
            ReactionInterval: 0.24,
            ErrorAmplitude: 56.0,
            PredictiveFactor: 0.05,
            IdleReturnFactor: 0.35),
        AiDifficulty.Normal => new AiProfile(
            MaxSpeed: 405.0,
            ReactionInterval: 0.14,
            ErrorAmplitude: 32.0,
            PredictiveFactor: 0.30,
            IdleReturnFactor: 0.60),
        AiDifficulty.Dificil => new AiProfile(
            MaxSpeed: 510.0,
            ReactionInterval: 0.08,
            ErrorAmplitude: 16.0,
            PredictiveFactor: 0.65,
            IdleReturnFactor: 0.80),
        AiDifficulty.Maestro => new AiProfile(
            MaxSpeed: 590.0,
            ReactionInterval: 0.045,
            ErrorAmplitude: 7.0,
            PredictiveFactor: 0.90,
            IdleReturnFactor: 0.95),
        _ => new AiProfile(405.0, 0.14, 32.0, 0.30, 0.60)
    };

    private void UpdatePaddles(PongInput input, double dt)
    {
        double leftAxis = Math.Clamp(input.LeftMove, -1.0, 1.0);
        double oldLeftY = _leftPaddleY;
        _leftPaddleY = ClampPaddleY(_leftPaddleY + (leftAxis * PaddleSpeed * dt), _leftPaddleHeight);
        _leftPaddleVelocity = (_leftPaddleY - oldLeftY) / dt;

        double oldRightY = _rightPaddleY;
        if (_config.Mode == PongMode.TwoPlayersLocal)
        {
            double rightAxis = Math.Clamp(input.RightMove, -1.0, 1.0);
            _rightPaddleY = ClampPaddleY(_rightPaddleY + (rightAxis * PaddleSpeed * dt), _rightPaddleHeight);
        }
        else
        {
            _rightPaddleY = UpdateRightAi(dt);
        }
        _rightPaddleVelocity = (_rightPaddleY - oldRightY) / dt;
    }

    private double UpdateRightAi(double dt)
    {
        AiProfile profile = GetAiProfile(_config.Difficulty);
        _aiReactionTimer -= dt;

        if (_aiReactionTimer <= 0.0)
        {
            _aiReactionTimer = profile.ReactionInterval;
            _aiErrorOffset = ((_rng.NextDouble() * 2.0) - 1.0) * profile.ErrorAmplitude;

            BallState? threat = SelectAiThreatBall();
            if (threat == null || threat.Velocity.X <= 0.0)
            {
                double idleY = CourtHeight * 0.5;
                _aiTargetY = idleY + ((_aiTargetY - idleY) * (1.0 - profile.IdleReturnFactor));
            }
            else
            {
                double timeToPaddle = Math.Max(0.0, (RightPaddleX - threat.Position.X) / threat.Velocity.X);
                double predictedY = PredictBallY(threat, timeToPaddle * profile.PredictiveFactor);
                _aiTargetY = ClampPaddleY(predictedY + _aiErrorOffset, _rightPaddleHeight);
            }
        }

        double delta = _aiTargetY - _rightPaddleY;
        double maxStep = profile.MaxSpeed * dt;
        double moved = Math.Clamp(delta, -maxStep, maxStep);
        return ClampPaddleY(_rightPaddleY + moved, _rightPaddleHeight);
    }

    private BallState? SelectAiThreatBall()
    {
        BallState? best = null;
        double bestTime = double.MaxValue;

        for (int i = 0; i < _balls.Count; i++)
        {
            var b = _balls[i];
            if (b.Velocity.X > 0.0)
            {
                double t = Math.Max(0.0, (RightPaddleX - b.Position.X) / b.Velocity.X);
                if (t < bestTime)
                {
                    bestTime = t;
                    best = b;
                }
            }
        }

        if (best != null)
        {
            return best;
        }

        return _balls.Count > 0 ? _balls[0] : null;
    }

    private double PredictBallY(BallState ball, double lookAheadSeconds)
    {
        double y = ball.Position.Y + (ball.Velocity.Y * lookAheadSeconds) + (0.5 * ball.Spin * SpinCurveAcceleration * lookAheadSeconds * lookAheadSeconds * 0.35);
        double minY = ball.Radius;
        double maxY = CourtHeight - ball.Radius;
        double span = maxY - minY;
        if (span <= 1e-6)
        {
            return CourtHeight * 0.5;
        }

        if (_config.Modifier == PongModifier.ParedesPortal)
        {
            double normalized = (y - minY) % span;
            if (normalized < 0.0)
            {
                normalized += span;
            }
            return minY + normalized;
        }

        // Reflect predictively across top/bottom walls.
        double period = span * 2.0;
        double m = (y - minY) % period;
        if (m < 0.0)
        {
            m += period;
        }
        return m <= span ? minY + m : maxY - (m - span);
    }

    private void StepBallsSub(double dt)
    {
        for (int i = _balls.Count - 1; i >= 0; i--)
        {
            var ball = _balls[i];

            // Dynamic English / spin curves trajectory in flight while preserving speed.
            if (Math.Abs(ball.Spin) > 1e-4)
            {
                double curveDir = ball.Velocity.X >= 0.0 ? 1.0 : -1.0;
                double newVy = ball.Velocity.Y + (ball.Spin * SpinCurveAcceleration * curveDir * dt);
                double vx = ball.Velocity.X;
                Vec2 newDir = new Vec2(vx, newVy).Normalized();

                // Guarantee enough horizontal velocity so ball never stalls vertically.
                if (Math.Abs(newDir.X) < MinHorizontalSpeedRatio)
                {
                    double signX = vx >= 0.0 ? 1.0 : -1.0;
                    double signY = newDir.Y >= 0.0 ? 1.0 : -1.0;
                    double adjustedY = Math.Sqrt(1.0 - (MinHorizontalSpeedRatio * MinHorizontalSpeedRatio)) * signY;
                    newDir = new Vec2(MinHorizontalSpeedRatio * signX, adjustedY);
                }

                ball.Velocity = newDir * ball.Speed;
                ball.Spin *= Math.Exp(-SpinDecayRate * dt);
                if (Math.Abs(ball.Spin) < 1e-4)
                {
                    ball.Spin = 0.0;
                }
            }

            ball.Position += ball.Velocity * dt;

            // Top / bottom boundaries (bounce or portal wrap).
            HandleVerticalWalls(ball);

            // Central bumpers modifier.
            if (_bumpers.Count > 0)
            {
                HandleBumperCollisions(ball);
            }

            // Paddle collisions.
            HandlePaddleCollision(ball, isLeft: true);
            HandlePaddleCollision(ball, isLeft: false);

            // Goal check.
            if (ball.Position.X + ball.Radius < 0.0)
            {
                HandlePointScored(scorer: PongWinner.Right, ballIndex: i, ball.Position);
                if (_isFinished)
                {
                    return;
                }
            }
            else if (ball.Position.X - ball.Radius > CourtWidth)
            {
                HandlePointScored(scorer: PongWinner.Left, ballIndex: i, ball.Position);
                if (_isFinished)
                {
                    return;
                }
            }
        }
    }

    private void HandleVerticalWalls(BallState ball)
    {
        if (_config.Modifier == PongModifier.ParedesPortal)
        {
            if (ball.Position.Y < ball.Radius)
            {
                ball.Position = new Vec2(ball.Position.X, CourtHeight - ball.Radius - (ball.Radius - ball.Position.Y));
                _pendingEvents.Add(new PongEvent(PongEventType.PortalWrap, ball.Position, 0.85, ball.Spin));
            }
            else if (ball.Position.Y > CourtHeight - ball.Radius)
            {
                ball.Position = new Vec2(ball.Position.X, ball.Radius + (ball.Position.Y - (CourtHeight - ball.Radius)));
                _pendingEvents.Add(new PongEvent(PongEventType.PortalWrap, ball.Position, 0.85, ball.Spin));
            }
            return;
        }

        if (ball.Position.Y - ball.Radius <= 0.0)
        {
            ball.Position = new Vec2(ball.Position.X, ball.Radius);
            if (ball.Velocity.Y < 0.0)
            {
                ball.Velocity = new Vec2(ball.Velocity.X, -ball.Velocity.Y);
                ball.Spin *= 0.85;
                _pendingEvents.Add(new PongEvent(PongEventType.WallBounce, ball.Position, 0.7, ball.Spin));
            }
        }
        else if (ball.Position.Y + ball.Radius >= CourtHeight)
        {
            ball.Position = new Vec2(ball.Position.X, CourtHeight - ball.Radius);
            if (ball.Velocity.Y > 0.0)
            {
                ball.Velocity = new Vec2(ball.Velocity.X, -ball.Velocity.Y);
                ball.Spin *= 0.85;
                _pendingEvents.Add(new PongEvent(PongEventType.WallBounce, ball.Position, 0.7, ball.Spin));
            }
        }
    }

    private void HandleBumperCollisions(BallState ball)
    {
        for (int i = 0; i < _bumpers.Count; i++)
        {
            var bumper = _bumpers[i];
            Vec2 delta = ball.Position - bumper.Position;
            double dist = delta.Length;
            double minDist = ball.Radius + bumper.Radius;
            if (dist < minDist)
            {
                Vec2 normal = dist > 1e-6 ? delta / dist : new Vec2(ball.Velocity.X >= 0.0 ? -1.0 : 1.0, 0.0);
                ball.Position = bumper.Position + (normal * (minDist + 0.5));

                double dot = Vec2.Dot(ball.Velocity, normal);
                if (dot < 0.0)
                {
                    Vec2 reflected = ball.Velocity - (2.0 * dot * normal);
                    double newSpeed = Math.Min(MaxBallSpeed, ball.Speed + 18.0);
                    Vec2 dir = reflected.Normalized();
                    if (Math.Abs(dir.X) < MinHorizontalSpeedRatio)
                    {
                        double signX = dir.X >= 0.0 ? 1.0 : -1.0;
                        if (Math.Abs(dir.X) < 1e-4)
                        {
                            signX = normal.X >= 0.0 ? 1.0 : -1.0;
                        }
                        double signY = dir.Y >= 0.0 ? 1.0 : -1.0;
                        dir = new Vec2(signX * MinHorizontalSpeedRatio, signY * Math.Sqrt(1.0 - (MinHorizontalSpeedRatio * MinHorizontalSpeedRatio)));
                    }

                    ball.Speed = newSpeed;
                    ball.Velocity = dir * newSpeed;
                    bumper.FlashTimer = 0.22;
                    _pendingEvents.Add(new PongEvent(PongEventType.BumperHit, bumper.Position + (normal * bumper.Radius), 1.0, ball.Spin));
                }
            }
        }
    }

    private void HandlePaddleCollision(BallState ball, bool isLeft)
    {
        if (isLeft && ball.Velocity.X >= 0.0) return;
        if (!isLeft && ball.Velocity.X <= 0.0) return;

        double paddleX = isLeft ? LeftPaddleX : RightPaddleX;
        double paddleY = isLeft ? _leftPaddleY : _rightPaddleY;
        double paddleHeight = isLeft ? _leftPaddleHeight : _rightPaddleHeight;
        double paddleVelocity = isLeft ? _leftPaddleVelocity : _rightPaddleVelocity;

        double halfW = PaddleWidth * 0.5;
        double halfH = paddleHeight * 0.5;

        double closestX = Math.Clamp(ball.Position.X, paddleX - halfW, paddleX + halfW);
        double closestY = Math.Clamp(ball.Position.Y, paddleY - halfH, paddleY + halfH);

        double dx = ball.Position.X - closestX;
        double dy = ball.Position.Y - closestY;
        if ((dx * dx) + (dy * dy) > (ball.Radius * ball.Radius))
        {
            return;
        }

        // Push ball cleanly outside the paddle face.
        double faceX = isLeft ? paddleX + halfW + ball.Radius + 0.5 : paddleX - halfW - ball.Radius - 0.5;
        ball.Position = new Vec2(faceX, ball.Position.Y);

        // Continuous bounce angle ±60° based on vertical hit offset.
        double hitOffset = Math.Clamp((ball.Position.Y - paddleY) / Math.Max(1.0, halfH), -1.0, 1.0);
        double bounceAngle = hitOffset * MaxBounceAngleRad;

        // Progressive speed ramp per rally capped at MaxBallSpeed.
        _currentRally++;
        _totalPaddleHits++;
        if (_currentRally > _bestRally)
        {
            _bestRally = _currentRally;
        }

        double nextSpeed = Math.Min(MaxBallSpeed, ball.Speed + SpeedIncreasePerHit);
        ball.Speed = nextSpeed;

        double dirX = isLeft ? Math.Cos(bounceAngle) : -Math.Cos(bounceAngle);
        double dirY = Math.Sin(bounceAngle);
        ball.Velocity = new Vec2(dirX, dirY) * nextSpeed;

        // Dynamic English / spin from paddle vertical velocity on contact.
        double impartedSpin = paddleVelocity * SpinTransferFactor;
        ball.Spin = Math.Clamp((ball.Spin * 0.25) + impartedSpin, -MaxSpin, MaxSpin);

        if (_config.Modifier == PongModifier.PalasEncogibles && (_currentRally % 4 == 0))
        {
            ShrinkPaddles(ShrinkPerRallyStep);
        }

        _pendingEvents.Add(new PongEvent(
            isLeft ? PongEventType.PaddleHitLeft : PongEventType.PaddleHitRight,
            new Vec2(faceX, ball.Position.Y),
            Math.Clamp(nextSpeed / MaxBallSpeed, 0.35, 1.0),
            ball.Spin));

        // Multiball modifier: spawn second ball upon reaching 8 rally hits.
        if (_config.Modifier == PongModifier.MultibolaRally
            && _currentRally >= MultiballRallyThreshold
            && !_multiballSpawnedThisRally
            && _balls.Count < MaxActiveBalls)
        {
            _multiballSpawnedThisRally = true;
            _multiballActivations++;
            SpawnMultiball(ball);
        }
    }

    private void SpawnMultiball(BallState sourceBall)
    {
        double angle = -Math.Atan2(sourceBall.Velocity.Y, Math.Abs(sourceBall.Velocity.X));
        if (Math.Abs(angle) < 0.16)
        {
            angle = _rng.Next(2) == 0 ? 0.26 : -0.26;
        }

        double dirX = sourceBall.Velocity.X >= 0.0 ? -1.0 : 1.0;
        double speed = Math.Clamp(BaseBallSpeed * 1.08, BaseBallSpeed, MaxBallSpeed);
        var extra = new BallState
        {
            Id = _nextBallId++,
            Position = new Vec2(CourtWidth * 0.5, CourtHeight * 0.5),
            Velocity = new Vec2(dirX * Math.Cos(angle), Math.Sin(angle)) * speed,
            Radius = BallRadius,
            Spin = -sourceBall.Spin * 0.5,
            Speed = speed
        };
        _balls.Add(extra);
        _pendingEvents.Add(new PongEvent(PongEventType.MultiballSpawned, extra.Position, 1.0, extra.Spin));
    }

    private void HandlePointScored(PongWinner scorer, int ballIndex, Vec2 exitPos)
    {
        _balls.RemoveAt(ballIndex);

        if (scorer == PongWinner.Left)
        {
            _leftScore++;
            _pendingEvents.Add(new PongEvent(PongEventType.PointScoredLeft, new Vec2(CourtWidth - 16.0, Math.Clamp(exitPos.Y, 24.0, CourtHeight - 24.0)), 1.0));
        }
        else
        {
            _rightScore++;
            _pendingEvents.Add(new PongEvent(PongEventType.PointScoredRight, new Vec2(16.0, Math.Clamp(exitPos.Y, 24.0, CourtHeight - 24.0)), 1.0));
        }

        if (_config.Modifier == PongModifier.PalasEncogibles)
        {
            ShrinkPaddles(ShrinkPerPoint);
        }

        if (_leftScore >= _targetScore)
        {
            _isFinished = true;
            _winner = PongWinner.Left;
            _balls.Clear();
            _serveTimer = 0.0;
            _pendingEvents.Add(new PongEvent(PongEventType.MatchWon, new Vec2(CourtWidth * 0.5, CourtHeight * 0.5), 1.0));
            return;
        }

        if (_rightScore >= _targetScore)
        {
            _isFinished = true;
            _winner = PongWinner.Right;
            _balls.Clear();
            _serveTimer = 0.0;
            _pendingEvents.Add(new PongEvent(PongEventType.MatchWon, new Vec2(CourtWidth * 0.5, CourtHeight * 0.5), 1.0));
            return;
        }

        // Next serve goes toward the player who conceded the point.
        _nextServeDirection = scorer == PongWinner.Left ? 1 : -1;

        if (_balls.Count == 0)
        {
            _currentRally = 0;
            _multiballSpawnedThisRally = false;
            PrepareServe(_nextServeDirection);
        }
    }

    private void PrepareServe(int direction)
    {
        _nextServeDirection = direction >= 0 ? 1 : -1;
        _serveTimer = ServeDelaySeconds;
        _balls.Clear();
        _currentRally = 0;
        _multiballSpawnedThisRally = false;
    }

    private void LaunchServeBall(int direction)
    {
        double angle = ((_rng.NextDouble() * 2.0) - 1.0) * MaxServeAngleRad; // ±18°
        double dirX = (direction >= 0 ? 1.0 : -1.0) * Math.Cos(angle);
        double dirY = Math.Sin(angle);

        var ball = new BallState
        {
            Id = _nextBallId++,
            Position = new Vec2(CourtWidth * 0.5, CourtHeight * 0.5),
            Velocity = new Vec2(dirX, dirY) * BaseBallSpeed,
            Radius = BallRadius,
            Spin = 0.0,
            Speed = BaseBallSpeed
        };
        _balls.Add(ball);
        _pendingEvents.Add(new PongEvent(PongEventType.ServeReleased, ball.Position, 0.8));
    }

    private void ShrinkPaddles(double amount)
    {
        _leftPaddleHeight = Math.Max(MinPaddleHeight, _leftPaddleHeight - amount);
        _rightPaddleHeight = Math.Max(MinPaddleHeight, _rightPaddleHeight - amount);
        _leftPaddleY = ClampPaddleY(_leftPaddleY, _leftPaddleHeight);
        _rightPaddleY = ClampPaddleY(_rightPaddleY, _rightPaddleHeight);
    }

    private static double ClampPaddleY(double y, double paddleHeight)
    {
        double half = paddleHeight * 0.5;
        return Math.Clamp(y, half, CourtHeight - half);
    }
}
