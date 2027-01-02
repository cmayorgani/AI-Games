using System;
using System.Collections.Generic;
using System.Linq;

namespace BubbleShot.Simulation;

public sealed class BubbleShotSession
{
    public const double MinAimDegrees = -78.0;
    public const double MaxAimDegrees = 78.0;
    public const double AimTurnRateDegreesPerSec = 95.0;
    public const double ProjectileSpeed = 860.0;
    public const double SubStepMaxDistance = HexGrid.BubbleRadius * 0.25; // 6.0
    public const double BubbleHitDistance = HexGrid.BubbleRadius * 1.76; // ~42.24
    public const double BombBlastRadius = HexGrid.BubbleDiameter * 2.2; // 105.6
    public const double FallingGravity = 980.0;
    public const double SpecialChargePopPerBubble = 4.5;
    public const double SpecialChargeBankBonus = 18.0;
    public const int PeriodicSpecialInterval = 10;
    public const int BombScoreBonus = 150;
    public const int RainbowScoreBonus = 200;
    public const int AttackRowThreshold = 7;

    private static readonly BubbleColor[] AllColors = Enum.GetValues<BubbleColor>();
    private static readonly BubbleKind[] SpecialRotation =
    {
        BubbleKind.Bomb,
        BubbleKind.Rainbow,
        BubbleKind.LaserRow,
        BubbleKind.ColorEraser
    };

    private readonly HexGrid _grid = new();
    private readonly List<FallingBubble> _falling = new();
    private readonly List<PopParticleEvent> _popEvents = new();
    private readonly List<BubbleShotAudioEvent> _audioEvents = new();
    private Random _rng;
    private int _seed;
    private int _specialIndex;
    private double _projectileDistAccumulator;
    private bool _cachedAimDirty = true;
    private AimPreview _cachedAimPreview = new(Array.Empty<Vec2>(), 0, null, null);
    private double _lastLaserRowY;
    private double _laserFlashTimer;
    private Vec2 _lastBlastPosition;
    private double _blastFlashTimer;
    private int _outgoingAttackBubbles;

    public BubbleShotMode Mode { get; private set; }
    public AimGuideMode AimGuide { get; private set; }
    public GamePhase Phase { get; private set; }
    public int LevelNumber { get; private set; }
    public string LevelName { get; private set; } = string.Empty;
    public string LevelChapter { get; private set; } = string.Empty;
    public int Score { get; private set; }
    public int BestScore { get; private set; }
    public int Streak { get; private set; }
    public int MaxStreak { get; private set; }
    public int ShotsFired { get; private set; }
    public int DropInterval { get; private set; }
    public int ShotsUntilDrop { get; private set; }
    public double AimAngleDegrees { get; private set; }
    public BubbleCell CurrentBubble { get; private set; }
    public BubbleCell NextBubble { get; private set; }
    public ActiveProjectile? Projectile { get; private set; }
    public double SpecialMeter { get; private set; }
    public int BubblesPopped { get; private set; }
    public int BubblesDropped { get; private set; }
    public int MaxAvalanche { get; private set; }
    public int BankShotsLanded { get; private set; }
    public int InfiniteColorCount { get; private set; } = 4;
    public int PendingAttackBubbles { get; private set; }
    public int AttackSent { get; private set; }

    public HexGrid Grid => _grid;

    public BubbleShotSession(BubbleShotConfig? config = null)
    {
        BubbleShotConfig cfg = config ?? new BubbleShotConfig();
        _seed = cfg.Seed;
        _rng = new Random(_seed);
        Mode = cfg.Mode;
        AimGuide = cfg.AimGuide;
        BestScore = 0;

        StartNewGame(cfg);
    }

    public void StartNewGame(BubbleShotConfig config)
    {
        _seed = config.Seed;
        _rng = new Random(_seed);
        _specialIndex = 0;
        Mode = config.Mode;
        AimGuide = config.AimGuide;
        Score = 0;
        Streak = 0;
        MaxStreak = 0;
        ShotsFired = 0;
        BubblesPopped = 0;
        BubblesDropped = 0;
        MaxAvalanche = 0;
        BankShotsLanded = 0;
        SpecialMeter = 0.0;
        PendingAttackBubbles = 0;
        AttackSent = 0;
        _outgoingAttackBubbles = 0;
        AimAngleDegrees = 0.0;
        Projectile = null;
        _projectileDistAccumulator = 0.0;
        _falling.Clear();
        _popEvents.Clear();
        _audioEvents.Clear();
        _laserFlashTimer = 0.0;
        _blastFlashTimer = 0.0;

        if (Mode == BubbleShotMode.Puzzle)
        {
            LoadPuzzleLevel(config.StartLevel, resetScore: false);
        }
        else
        {
            LevelNumber = 1;
            LevelName = Mode == BubbleShotMode.Versus2P ? "Versus 2P Local" : "Duelo Infinito";
            LevelChapter = Mode == BubbleShotMode.Versus2P ? "Multijugador Local" : "Modo Arcade Continuo";
            DropInterval = Math.Clamp(config.InfiniteDropShots, 4, 12);
            ShotsUntilDrop = DropInterval;
            InfiniteColorCount = 4;
            _grid.Clear(topRowParity: 0);
            for (int r = 0; r < 5; r++)
            {
                int cols = _grid.MaxColumns(r);
                for (int c = 0; c < cols; c++)
                {
                    BubbleColor color = AllColors[_rng.Next(InfiniteColorCount)];
                    _grid.SetCell(new GridCoord(r, c), new BubbleCell(color, BubbleKind.Normal));
                }
            }
            Phase = GamePhase.Playing;
            CurrentBubble = DrawNextBubble();
            NextBubble = DrawNextBubble();
        }

        _cachedAimDirty = true;
    }

    public void LoadPuzzleLevel(int levelNumber, bool resetScore = false)
    {
        BubbleLevelDefinition level = LevelCatalog.GetLevel(levelNumber);
        Mode = BubbleShotMode.Puzzle;
        LevelNumber = level.Number;
        LevelName = level.Name;
        LevelChapter = level.Chapter;
        DropInterval = level.CeilingDropShots;
        ShotsUntilDrop = DropInterval;
        if (resetScore)
        {
            Score = 0;
            Streak = 0;
            MaxStreak = 0;
            ShotsFired = 0;
            BubblesPopped = 0;
            BubblesDropped = 0;
            MaxAvalanche = 0;
            BankShotsLanded = 0;
            SpecialMeter = 0.0;
        }
        else
        {
            Streak = 0;
        }

        LevelCatalog.PopulateGrid(_grid, level);
        Projectile = null;
        _projectileDistAccumulator = 0.0;
        _falling.Clear();
        _popEvents.Clear();
        _audioEvents.Clear();
        _laserFlashTimer = 0.0;
        _blastFlashTimer = 0.0;
        AimAngleDegrees = 0.0;
        Phase = GamePhase.Playing;
        CurrentBubble = DrawNextBubble();
        NextBubble = DrawNextBubble();
        _cachedAimDirty = true;
    }

    public void SetAimGuide(AimGuideMode guide) => AimGuide = guide;

    public void SetAimAngle(double angleDegrees)
    {
        double clamped = Math.Clamp(angleDegrees, MinAimDegrees, MaxAimDegrees);
        if (Math.Abs(clamped - AimAngleDegrees) > 1e-6)
        {
            AimAngleDegrees = clamped;
            _cachedAimDirty = true;
        }
    }

    public bool SwapCurrentAndNextBubble()
    {
        if (Phase != GamePhase.Playing || Projectile.HasValue)
        {
            return false;
        }

        (CurrentBubble, NextBubble) = (NextBubble, CurrentBubble);
        _audioEvents.Add(BubbleShotAudioEvent.Swap);
        return true;
    }

    public void SwapBubbles() => SwapCurrentAndNextBubble();

    public static int CalculateVersusAttack(int poppedCount, int droppedCount)
    {
        int attack = 0;
        if (poppedCount >= 5)
        {
            attack += poppedCount - 3;
        }
        if (droppedCount >= 3)
        {
            attack += droppedCount - 1;
        }
        return Math.Clamp(attack, 0, 16);
    }

    public void QueueAttackBubbles(int count)
    {
        if (count <= 0 || Phase != GamePhase.Playing)
        {
            return;
        }
        PendingAttackBubbles += count;
    }

    public int ConsumeOutgoingAttackBubbles()
    {
        int amount = _outgoingAttackBubbles;
        _outgoingAttackBubbles = 0;
        return amount;
    }

    public int ApplyPendingAttackRows(int maxRows = int.MaxValue)
    {
        int rowsAvailable = PendingAttackBubbles / AttackRowThreshold;
        int rowsToApply = Math.Min(rowsAvailable, Math.Max(0, maxRows));
        if (rowsToApply <= 0)
        {
            return 0;
        }
        PendingAttackBubbles -= rowsToApply * AttackRowThreshold;
        return ApplyAttackRows(rowsToApply);
    }

    public int ApplyAttackRows(int rows)
    {
        if (rows <= 0 || Phase != GamePhase.Playing)
        {
            return 0;
        }

        int colors = Math.Clamp(InfiniteColorCount, 3, AllColors.Length);
        for (int i = 0; i < rows; i++)
        {
            _grid.PrependRow(_ => new BubbleCell(AllColors[_rng.Next(colors)], BubbleKind.Normal));
        }

        _audioEvents.Add(BubbleShotAudioEvent.CeilingDrop);
        _cachedAimDirty = true;

        if (_grid.HasAnyBubbleCrossingDangerLine())
        {
            Phase = GamePhase.GameOver;
            _audioEvents.Add(BubbleShotAudioEvent.GameOver);
        }

        return rows;
    }

    public void DeclareVersusVictory()
    {
        if (Phase == GamePhase.Playing)
        {
            Phase = GamePhase.Victory;
            _audioEvents.Add(BubbleShotAudioEvent.Victory);
        }
    }

    public bool TryFire()
    {
        if (Phase != GamePhase.Playing || Projectile.HasValue)
        {
            return false;
        }

        Vec2 dir = AngleToDirection(AimAngleDegrees);
        Projectile = new ActiveProjectile(
            HexGrid.CannonPosition,
            dir * ProjectileSpeed,
            CurrentBubble,
            WallBounces: 0);

        ShotsFired++;
        _projectileDistAccumulator = 0.0;
        CurrentBubble = NextBubble;
        NextBubble = DrawNextBubble();
        if (ShotsFired > 0 && ShotsFired % PeriodicSpecialInterval == 0 && NextBubble.Kind == BubbleKind.Normal)
        {
            SpecialBubbleKind periodic = ((ShotsFired / PeriodicSpecialInterval) % 2 == 1)
                ? SpecialBubbleKind.Bomb
                : SpecialBubbleKind.Rainbow;
            LoadNextSpecial(periodic);
            _audioEvents.Add(BubbleShotAudioEvent.SpecialReady);
        }
        _audioEvents.Add(BubbleShotAudioEvent.Shoot);
        _cachedAimDirty = true;
        return true;
    }

    public void AdvanceNextLevelOrRestart()
    {
        if (Mode == BubbleShotMode.Puzzle && Phase == GamePhase.LevelCleared && LevelNumber < LevelCatalog.TotalLevels)
        {
            LoadPuzzleLevel(LevelNumber + 1, resetScore: false);
        }
        else
        {
            StartNewGame(new BubbleShotConfig
            {
                Mode = Mode,
                StartLevel = Mode == BubbleShotMode.Puzzle ? LevelNumber : 1,
                Seed = _seed + 17,
                AimGuide = AimGuide,
                InfiniteDropShots = DropInterval
            });
        }
    }

    public void Step(double dt, BubbleShotInput input = default)
    {
        if (dt <= 0.0)
        {
            return;
        }

        if (_laserFlashTimer > 0.0)
        {
            _laserFlashTimer = Math.Max(0.0, _laserFlashTimer - dt);
        }

        if (_blastFlashTimer > 0.0)
        {
            _blastFlashTimer = Math.Max(0.0, _blastFlashTimer - dt);
        }

        UpdateFallingBubbles(dt);

        if (Phase != GamePhase.Playing)
        {
            return;
        }

        if (input.DirectAimDegrees.HasValue)
        {
            SetAimAngle(input.DirectAimDegrees.Value);
        }
        else if (Math.Abs(input.AimDeltaDegrees) > 1e-6)
        {
            SetAimAngle(AimAngleDegrees + input.AimDeltaDegrees);
        }

        if (input.SwapPressed)
        {
            SwapCurrentAndNextBubble();
        }

        if (input.FirePressed)
        {
            TryFire();
        }

        if (Projectile.HasValue)
        {
            AdvanceProjectile(dt);
        }
    }

    public AimPreview ComputeAimPreview()
    {
        if (!_cachedAimDirty)
        {
            return _cachedAimPreview;
        }

        var points = new List<Vec2> { HexGrid.CannonPosition };
        Vec2 pos = HexGrid.CannonPosition;
        Vec2 dir = AngleToDirection(AimAngleDegrees);
        int bounces = 0;
        const int maxBounces = 6;
        const int maxSteps = 400;
        GridCoord? hitBubble = null;
        bool hitSurface = false;

        for (int step = 0; step < maxSteps; step++)
        {
            double prevX = pos.X;
            bool bounced = StepRay(ref pos, ref dir, SubStepMaxDistance, out hitSurface, out hitBubble);
            if (bounced)
            {
                // Record wall bounce vertex cleanly
                points.Add(new Vec2(dir.X > 0 ? HexGrid.BubbleRadius : HexGrid.BoardWidth - HexGrid.BubbleRadius, pos.Y));
                bounces++;
                if (bounces >= maxBounces && prevX != pos.X)
                {
                    break;
                }
            }

            if (hitSurface)
            {
                points.Add(pos);
                break;
            }
        }

        if (points.Count == 1 || !points[^1].Equals(pos))
        {
            points.Add(pos);
        }

        GridCoord? landing = hitSurface ? _grid.FindBestSnapCell(pos, hitBubble) : null;
        Vec2? landingCenter = landing.HasValue ? _grid.GetCenter(landing.Value) : null;

        _cachedAimPreview = new AimPreview(points, bounces, landing, landingCenter);
        _cachedAimDirty = false;
        return _cachedAimPreview;
    }

    public BubbleShotSnapshot GetSnapshot()
    {
        var snap = new BubbleShotSnapshot(
            Phase: Phase,
            Mode: Mode,
            LevelNumber: LevelNumber,
            LevelName: LevelName,
            LevelChapter: LevelChapter,
            TotalLevels: LevelCatalog.TotalLevels,
            Score: Score,
            BestScore: BestScore,
            Streak: Streak,
            MaxStreak: MaxStreak,
            ShotsFired: ShotsFired,
            ShotsUntilDrop: ShotsUntilDrop,
            DropInterval: DropInterval,
            CeilingDropCount: _grid.CeilingDropCount,
            CeilingOffsetY: _grid.CeilingOffsetY,
            TopRowParity: _grid.TopRowParity,
            DangerLineY: HexGrid.DangerLineY,
            DangerWarning: _grid.GetLowestBubbleBottomY() >= HexGrid.DangerLineY - (HexGrid.RowHeight * 2.0),
            AimAngleDegrees: AimAngleDegrees,
            CannonPosition: HexGrid.CannonPosition,
            CurrentBubble: CurrentBubble,
            NextBubble: NextBubble,
            Projectile: Projectile,
            AimPreview: ComputeAimPreview(),
            SpecialMeter: SpecialMeter,
            BubblesPopped: BubblesPopped,
            BubblesDropped: BubblesDropped,
            MaxAvalanche: MaxAvalanche,
            BankShotsLanded: BankShotsLanded,
            RowsRemaining: _grid.GetRowCountUsed(),
            Grid: new Dictionary<GridCoord, BubbleCell>(_grid.Cells),
            FallingBubbles: _falling.ToArray(),
            PopEvents: _popEvents.ToArray(),
            AudioEvents: _audioEvents.ToArray(),
            LastLaserRowY: _lastLaserRowY,
            LaserFlashTimer: _laserFlashTimer,
            LastBlastPosition: _lastBlastPosition,
            BlastFlashTimer: _blastFlashTimer,
            PendingAttackBubbles: PendingAttackBubbles,
            AttackSent: AttackSent);

        _popEvents.Clear();
        _audioEvents.Clear();
        return snap;
    }

    public BubbleShotSummary GetSummary()
    {
        return new BubbleShotSummary(
            IsVictory: Phase == GamePhase.Victory,
            IsLevelClear: Phase == GamePhase.LevelCleared,
            Mode: Mode,
            LevelReached: LevelNumber,
            LevelName: LevelName,
            Score: Score,
            MaxStreak: MaxStreak,
            MaxAvalanche: MaxAvalanche,
            BankShotsLanded: BankShotsLanded,
            BubblesPopped: BubblesPopped,
            BubblesDropped: BubblesDropped,
            ShotsFired: ShotsFired);
    }

    public void SpawnSpecialBubble(SpecialBubbleKind special)
    {
        CurrentBubble = new BubbleCell(CurrentBubble.Color, ToBubbleKind(special));
    }

    public void LoadNextSpecial(SpecialBubbleKind special)
    {
        NextBubble = new BubbleCell(NextBubble.Color, ToBubbleKind(special));
    }

    public void DebugForceCurrentBubble(BubbleCell cell)
    {
        CurrentBubble = cell;
    }

    private static BubbleKind ToBubbleKind(SpecialBubbleKind special) => special switch
    {
        SpecialBubbleKind.Bomb => BubbleKind.Bomb,
        SpecialBubbleKind.Rainbow => BubbleKind.Rainbow,
        _ => BubbleKind.Normal
    };

    public void DebugForceNextBubble(BubbleCell cell)
    {
        NextBubble = cell;
    }

    public void DebugAddSpecialMeter(double amount)
    {
        ChargeSpecialMeter(amount);
    }

    private void AdvanceProjectile(double dt)
    {
        ActiveProjectile proj = Projectile!.Value;
        _projectileDistAccumulator += ProjectileSpeed * dt;
        Vec2 pos = proj.Position;
        Vec2 dir = proj.Velocity.Normalized();
        int bounces = proj.WallBounces;

        // Advance using the exact same fixed SubStepMaxDistance increments as ComputeAimPreview()
        // so the preview ghost cell and live projectile landing cell always match bit-for-bit.
        while (_projectileDistAccumulator >= SubStepMaxDistance)
        {
            _projectileDistAccumulator -= SubStepMaxDistance;

            bool bounced = StepRay(ref pos, ref dir, SubStepMaxDistance, out bool hitSurface, out GridCoord? hitBubble);
            if (bounced)
            {
                bounces++;
                _audioEvents.Add(BubbleShotAudioEvent.WallBounce);
            }

            if (hitSurface)
            {
                Projectile = null;
                _projectileDistAccumulator = 0.0;
                ResolveLanding(pos, hitBubble, proj.Bubble, bounces);
                return;
            }
        }

        Projectile = proj with
        {
            Position = pos,
            Velocity = dir * ProjectileSpeed,
            WallBounces = bounces
        };
    }

    private bool StepRay(
        ref Vec2 pos,
        ref Vec2 dir,
        double stepDist,
        out bool hitSurface,
        out GridCoord? hitBubble)
    {
        hitSurface = false;
        hitBubble = null;
        bool bounced = false;

        pos = pos + (dir * stepDist);

        double minX = HexGrid.BubbleRadius;
        double maxX = HexGrid.BoardWidth - HexGrid.BubbleRadius;
        if (pos.X <= minX && dir.X < 0.0)
        {
            pos = new Vec2(minX + (minX - pos.X), pos.Y);
            dir = new Vec2(-dir.X, dir.Y);
            bounced = true;
        }
        else if (pos.X >= maxX && dir.X > 0.0)
        {
            pos = new Vec2(maxX - (pos.X - maxX), pos.Y);
            dir = new Vec2(-dir.X, dir.Y);
            bounced = true;
        }

        double hitDistSq = BubbleHitDistance * BubbleHitDistance;
        double closestDistSq = double.MaxValue;
        GridCoord? closestCoord = null;

        foreach (GridCoord coord in _grid.Cells.Keys)
        {
            double distSq = pos.DistanceSquaredTo(_grid.GetCenter(coord));
            if (distSq <= hitDistSq && distSq < closestDistSq)
            {
                closestDistSq = distSq;
                closestCoord = coord;
            }
        }

        if (closestCoord.HasValue)
        {
            hitSurface = true;
            hitBubble = closestCoord;
            return bounced;
        }

        if (pos.Y - HexGrid.BubbleRadius <= _grid.CeilingOffsetY)
        {
            pos = new Vec2(pos.X, _grid.CeilingOffsetY + HexGrid.BubbleRadius);
            hitSurface = true;
            hitBubble = null;
            return bounced;
        }

        return bounced;
    }

    private void ResolveLanding(Vec2 impactPos, GridCoord? hitBubble, BubbleCell bubble, int wallBounces)
    {
        GridCoord? landing = _grid.FindBestSnapCell(impactPos, hitBubble);
        if (!landing.HasValue)
        {
            Phase = GamePhase.GameOver;
            _audioEvents.Add(BubbleShotAudioEvent.GameOver);
            _cachedAimDirty = true;
            return;
        }

        GridCoord coord = landing.Value;
        _grid.SetCell(coord, bubble);
        _audioEvents.Add(BubbleShotAudioEvent.Snap);

        int removedCount = 0;

        switch (bubble.Kind)
        {
            case BubbleKind.Bomb:
                removedCount = ResolveBomb(coord);
                break;

            case BubbleKind.LaserRow:
                removedCount = ResolveLaserRow(coord);
                break;

            case BubbleKind.ColorEraser:
                removedCount = ResolveColorEraser(coord);
                break;

            case BubbleKind.Rainbow:
                removedCount = ResolveRainbow(coord);
                break;

            default:
                removedCount = ResolveNormalMatch(coord, bubble.Color);
                break;
        }

        int droppedCount = 0;
        if (removedCount > 0)
        {
            Streak++;
            if (Streak > MaxStreak)
            {
                MaxStreak = Streak;
            }

            double streakMultiplier = 1.0 + (0.25 * Math.Min(Streak - 1, 8));
            int popScore = (int)Math.Round(100.0 * removedCount * streakMultiplier);
            if (bubble.Kind == BubbleKind.Bomb)
            {
                popScore += BombScoreBonus;
            }
            else if (bubble.Kind == BubbleKind.Rainbow)
            {
                popScore += RainbowScoreBonus;
            }
            AddScore(popScore);

            if (wallBounces >= 1)
            {
                BankShotsLanded++;
                AddScore(250);
                ChargeSpecialMeter(SpecialChargeBankBonus);
            }

            ChargeSpecialMeter(removedCount * SpecialChargePopPerBubble);

            // Avalanche check for disconnected floating islands
            droppedCount = DetachFloatingBubbles();
            if (droppedCount > 0)
            {
                if (droppedCount > MaxAvalanche)
                {
                    MaxAvalanche = droppedCount;
                }

                int avalancheScore = (200 * droppedCount) + ((50 * droppedCount * (droppedCount - 1)) / 2);
                AddScore(avalancheScore);
                _audioEvents.Add(BubbleShotAudioEvent.Avalanche);
            }

            if (Mode == BubbleShotMode.Infinito && BubblesPopped >= 40)
            {
                InfiniteColorCount = Math.Min(AllColors.Length, 4 + (BubblesPopped / 40));
            }

            if (Mode == BubbleShotMode.Versus2P)
            {
                int attack = CalculateVersusAttack(removedCount, droppedCount);
                if (attack > 0)
                {
                    AttackSent += attack;
                    int cancel = Math.Min(PendingAttackBubbles, attack);
                    PendingAttackBubbles -= cancel;
                    int outgoing = attack - cancel;
                    if (outgoing > 0)
                    {
                        _outgoingAttackBubbles += outgoing;
                    }
                }
            }
        }
        else
        {
            Streak = 0;
            if (Mode == BubbleShotMode.Versus2P && PendingAttackBubbles >= AttackRowThreshold)
            {
                ApplyPendingAttackRows(maxRows: 2);
            }
            ShotsUntilDrop--;
            if (ShotsUntilDrop <= 0 && Phase == GamePhase.Playing)
            {
                TriggerCeilingPressure();
                ShotsUntilDrop = DropInterval;
            }
        }

        EnsureValidQueuedColors();

        // Check win / loss conditions
        if (Mode == BubbleShotMode.Puzzle && _grid.CountDestructible() == 0)
        {
            // Drop any remaining stones gracefully
            foreach (GridCoord leftover in _grid.Cells.Keys.ToList())
            {
                SpawnFallingBubble(leftover, _grid.Cells[leftover]);
                _grid.RemoveCell(leftover);
            }

            AddScore(1000 + (LevelNumber * 150));
            if (LevelNumber >= LevelCatalog.TotalLevels)
            {
                Phase = GamePhase.Victory;
                _audioEvents.Add(BubbleShotAudioEvent.Victory);
            }
            else
            {
                Phase = GamePhase.LevelCleared;
                _audioEvents.Add(BubbleShotAudioEvent.LevelClear);
            }
        }
        else if (_grid.HasAnyBubbleCrossingDangerLine())
        {
            Phase = GamePhase.GameOver;
            _audioEvents.Add(BubbleShotAudioEvent.GameOver);
        }

        _cachedAimDirty = true;
    }

    private int ResolveNormalMatch(GridCoord start, BubbleColor color)
    {
        var cluster = CollectColorCluster(start, color);
        if (cluster.Count < 3)
        {
            return 0;
        }

        foreach (GridCoord c in cluster)
        {
            if (_grid.TryGetCell(c, out BubbleCell cell))
            {
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(c), cell.Color, cell.Kind, IsAvalanche: false, IsBlast: false));
                _grid.RemoveCell(c);
                BubblesPopped++;
            }
        }

        _audioEvents.Add(BubbleShotAudioEvent.Pop);
        return cluster.Count;
    }

    private int ResolveRainbow(GridCoord start)
    {
        var toRemove = new HashSet<GridCoord>();
        var adjacentColors = new HashSet<BubbleColor>();

        foreach (GridCoord n in _grid.GetNeighbors(start))
        {
            if (_grid.TryGetCell(n, out BubbleCell cell) && cell.Kind == BubbleKind.Normal)
            {
                adjacentColors.Add(cell.Color);
            }
        }

        foreach (BubbleColor color in adjacentColors)
        {
            HashSet<GridCoord> group = CollectColorCluster(start, color);
            if (group.Count >= 3)
            {
                toRemove.UnionWith(group);
            }
        }

        if (toRemove.Count == 0)
        {
            // Keep rainbow bubble on the board as a live wildcard for future matches
            return 0;
        }

        foreach (GridCoord c in toRemove)
        {
            if (_grid.TryGetCell(c, out BubbleCell cell))
            {
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(c), cell.Color, cell.Kind, IsAvalanche: false, IsBlast: true));
                _grid.RemoveCell(c);
                BubblesPopped++;
            }
        }

        _audioEvents.Add(BubbleShotAudioEvent.Pop);
        return toRemove.Count;
    }

    private int ResolveBomb(GridCoord centerCoord)
    {
        Vec2 blastCenter = _grid.GetCenter(centerCoord);
        double radiusSq = BombBlastRadius * BombBlastRadius;
        var toRemove = new List<GridCoord>();

        foreach (GridCoord c in _grid.Cells.Keys)
        {
            if (blastCenter.DistanceSquaredTo(_grid.GetCenter(c)) <= radiusSq)
            {
                toRemove.Add(c);
            }
        }

        foreach (GridCoord c in toRemove)
        {
            if (_grid.TryGetCell(c, out BubbleCell cell))
            {
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(c), cell.Color, cell.Kind, IsAvalanche: false, IsBlast: true));
                _grid.RemoveCell(c);
                BubblesPopped++;
            }
        }

        _lastBlastPosition = blastCenter;
        _blastFlashTimer = 0.35;
        _audioEvents.Add(BubbleShotAudioEvent.BombBlast);
        return toRemove.Count;
    }

    private int ResolveLaserRow(GridCoord coord)
    {
        int targetRow = coord.Row;
        var toRemove = new List<GridCoord>();
        foreach (GridCoord c in _grid.Cells.Keys)
        {
            if (c.Row == targetRow)
            {
                toRemove.Add(c);
            }
        }

        foreach (GridCoord c in toRemove)
        {
            if (_grid.TryGetCell(c, out BubbleCell cell))
            {
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(c), cell.Color, cell.Kind, IsAvalanche: false, IsBlast: true));
                _grid.RemoveCell(c);
                BubblesPopped++;
            }
        }

        _lastLaserRowY = _grid.GetCenter(coord).Y;
        _laserFlashTimer = 0.32;
        _audioEvents.Add(BubbleShotAudioEvent.LaserRow);
        return toRemove.Count;
    }

    private int ResolveColorEraser(GridCoord coord)
    {
        BubbleColor? targetColor = null;
        double closestDistSq = double.MaxValue;
        Vec2 center = _grid.GetCenter(coord);

        foreach (GridCoord n in _grid.GetNeighbors(coord))
        {
            if (_grid.TryGetCell(n, out BubbleCell cell) && cell.Kind == BubbleKind.Normal)
            {
                double distSq = center.DistanceSquaredTo(_grid.GetCenter(n));
                if (distSq < closestDistSq)
                {
                    closestDistSq = distSq;
                    targetColor = cell.Color;
                }
            }
        }

        if (!targetColor.HasValue)
        {
            targetColor = _grid.Cells.Values
                .Where(c => c.Kind == BubbleKind.Normal)
                .GroupBy(c => c.Color)
                .OrderByDescending(g => g.Count())
                .ThenBy(g => (int)g.Key)
                .Select(g => (BubbleColor?)g.Key)
                .FirstOrDefault();
        }

        var toRemove = new List<GridCoord> { coord };
        if (targetColor.HasValue)
        {
            foreach (var kv in _grid.Cells)
            {
                if (!kv.Key.Equals(coord) && kv.Value.Kind == BubbleKind.Normal && kv.Value.Color == targetColor.Value)
                {
                    toRemove.Add(kv.Key);
                }
            }
        }

        foreach (GridCoord c in toRemove)
        {
            if (_grid.TryGetCell(c, out BubbleCell cell))
            {
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(c), cell.Color, cell.Kind, IsAvalanche: false, IsBlast: true));
                _grid.RemoveCell(c);
                BubblesPopped++;
            }
        }

        _audioEvents.Add(BubbleShotAudioEvent.ColorErase);
        return toRemove.Count;
    }

    private HashSet<GridCoord> CollectColorCluster(GridCoord start, BubbleColor targetColor)
    {
        var visited = new HashSet<GridCoord>();
        var queue = new Queue<GridCoord>();
        visited.Add(start);
        queue.Enqueue(start);

        while (queue.Count > 0)
        {
            GridCoord current = queue.Dequeue();
            foreach (GridCoord next in _grid.GetNeighbors(current))
            {
                if (visited.Contains(next))
                {
                    continue;
                }

                if (_grid.TryGetCell(next, out BubbleCell cell) &&
                    (cell.Kind == BubbleKind.Rainbow || (cell.Kind == BubbleKind.Normal && cell.Color == targetColor)))
                {
                    visited.Add(next);
                    queue.Enqueue(next);
                }
            }
        }

        return visited;
    }

    private int DetachFloatingBubbles()
    {
        List<GridCoord> floating = _grid.FindFloatingCells();
        foreach (GridCoord coord in floating)
        {
            if (_grid.TryGetCell(coord, out BubbleCell cell))
            {
                SpawnFallingBubble(coord, cell);
                _popEvents.Add(new PopParticleEvent(_grid.GetCenter(coord), cell.Color, cell.Kind, IsAvalanche: true, IsBlast: false));
                _grid.RemoveCell(coord);
                BubblesDropped++;
            }
        }
        return floating.Count;
    }

    private void SpawnFallingBubble(GridCoord coord, BubbleCell cell)
    {
        Vec2 pos = _grid.GetCenter(coord);
        double vx = (_rng.NextDouble() * 140.0) - 70.0;
        double vy = -120.0 - (_rng.NextDouble() * 80.0);
        _falling.Add(new FallingBubble(pos, new Vec2(vx, vy), cell, 0.0));
    }

    private void UpdateFallingBubbles(double dt)
    {
        for (int i = _falling.Count - 1; i >= 0; i--)
        {
            FallingBubble b = _falling[i];
            Vec2 vel = new(b.Velocity.X, b.Velocity.Y + (FallingGravity * dt));
            Vec2 pos = b.Position + (vel * dt);
            double rot = b.Rotation + (dt * 2.5);
            if (pos.Y > HexGrid.BoardHeight + 60.0)
            {
                _falling.RemoveAt(i);
            }
            else
            {
                _falling[i] = new FallingBubble(pos, vel, b.Bubble, rot);
            }
        }
    }

    private void TriggerCeilingPressure()
    {
        if (Mode == BubbleShotMode.Puzzle)
        {
            _grid.DropCeilingOneRow();
        }
        else
        {
            int colors = Math.Clamp(InfiniteColorCount, 3, AllColors.Length);
            _grid.PrependRow(_ => new BubbleCell(AllColors[_rng.Next(colors)], BubbleKind.Normal));
        }

        _audioEvents.Add(BubbleShotAudioEvent.CeilingDrop);
        _cachedAimDirty = true;
    }

    private void ChargeSpecialMeter(double amount)
    {
        if (amount <= 0.0)
        {
            return;
        }

        SpecialMeter = Math.Min(100.0, SpecialMeter + amount);
        if (SpecialMeter >= 100.0 && NextBubble.Kind == BubbleKind.Normal)
        {
            SpecialMeter = 0.0;
            BubbleKind nextSpecial = SpecialRotation[_specialIndex % SpecialRotation.Length];
            _specialIndex++;
            NextBubble = new BubbleCell(NextBubble.Color, nextSpecial);
            _audioEvents.Add(BubbleShotAudioEvent.SpecialReady);
        }
    }

    private void EnsureValidQueuedColors()
    {
        if (Mode != BubbleShotMode.Puzzle)
        {
            return;
        }

        HashSet<BubbleColor> present = _grid.GetPresentNormalColors();
        if (present.Count == 0)
        {
            return;
        }

        if (CurrentBubble.Kind == BubbleKind.Normal && !present.Contains(CurrentBubble.Color))
        {
            CurrentBubble = new BubbleCell(PickPresentColor(present), BubbleKind.Normal);
        }

        if (NextBubble.Kind == BubbleKind.Normal && !present.Contains(NextBubble.Color))
        {
            NextBubble = new BubbleCell(PickPresentColor(present), BubbleKind.Normal);
        }
    }

    private BubbleCell DrawNextBubble()
    {
        if (Mode == BubbleShotMode.Puzzle)
        {
            HashSet<BubbleColor> present = _grid.GetPresentNormalColors();
            if (present.Count > 0)
            {
                return new BubbleCell(PickPresentColor(present), BubbleKind.Normal);
            }
        }

        int count = Math.Clamp(InfiniteColorCount, 3, AllColors.Length);
        return new BubbleCell(AllColors[_rng.Next(count)], BubbleKind.Normal);
    }

    private BubbleColor PickPresentColor(HashSet<BubbleColor> present)
    {
        BubbleColor[] ordered = present.OrderBy(c => (int)c).ToArray();
        return ordered[_rng.Next(ordered.Length)];
    }

    private void AddScore(int delta)
    {
        Score += delta;
        if (Score > BestScore)
        {
            BestScore = Score;
        }
    }

    public static Vec2 AngleToDirection(double angleDegrees)
    {
        double rad = angleDegrees * Math.PI / 180.0;
        return new Vec2(Math.Sin(rad), -Math.Cos(rad)).Normalized();
    }

    public static double DirectionToAngleDegrees(Vec2 direction)
    {
        if (direction.Y >= -0.05)
        {
            return direction.X < 0 ? MinAimDegrees : MaxAimDegrees;
        }

        double rad = Math.Atan2(direction.X, -direction.Y);
        return Math.Clamp(rad * 180.0 / Math.PI, MinAimDegrees, MaxAimDegrees);
    }
}
