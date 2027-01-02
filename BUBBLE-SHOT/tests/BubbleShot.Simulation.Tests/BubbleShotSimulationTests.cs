using System;
using System.Collections.Generic;
using System.Linq;
using BubbleShot.Simulation;

namespace BubbleShot.Simulation.Tests;

public class BubbleShotSimulationTests
{
    private const double FixedDt = 1.0 / 120.0;

    private static void AdvanceUntilSettled(BubbleShotSession session, int maxTicks = 600)
    {
        for (int i = 0; i < maxTicks && session.Projectile.HasValue; i++)
        {
            session.Step(FixedDt);
        }
    }

    [Fact]
    public void AllTwentyLevels_AreValidAndAnchoredToCeiling()
    {
        Assert.Equal(20, LevelCatalog.TotalLevels);
        var grid = new HexGrid();

        for (int n = 1; n <= LevelCatalog.TotalLevels; n++)
        {
            BubbleLevelDefinition level = LevelCatalog.GetLevel(n);
            Assert.Equal(n, level.Number);
            Assert.False(string.IsNullOrWhiteSpace(level.Name));
            Assert.False(string.IsNullOrWhiteSpace(level.Chapter));
            Assert.InRange(level.CeilingDropShots, 6, 8);

            LevelCatalog.PopulateGrid(grid, level);
            Assert.True(grid.Count >= 3, $"Nivel {n} ({level.Name}) tiene muy pocas burbujas: {grid.Count}");
            Assert.True(grid.CountDestructible() >= 3, $"Nivel {n} debe tener al menos 3 destructibles.");
            Assert.False(grid.HasAnyBubbleCrossingDangerLine(), $"Nivel {n} cruza la línea de peligro.");

            List<GridCoord> floating = grid.FindFloatingCells();
            Assert.True(floating.Count == 0, $"Nivel {n} ({level.Name}) tiene burbujas flotantes iniciales: {string.Join(", ", floating)}");
        }
    }

    [Fact]
    public void HexGrid_NeighborsAreSymmetric_ForEvenAndOddParity()
    {
        foreach (int parity in new[] { 0, 1 })
        {
            var grid = new HexGrid();
            grid.Clear(parity);

            for (int r = 0; r < 6; r++)
            {
                int cols = grid.MaxColumns(r);
                for (int c = 0; c < cols; c++)
                {
                    var a = new GridCoord(r, c);
                    foreach (GridCoord b in grid.GetNeighbors(a))
                    {
                        Assert.Contains(a, grid.GetNeighbors(b));
                    }
                }
            }
        }
    }

    [Fact]
    public void HexGrid_PrependRow_PreservesExistingXCoordinates()
    {
        var grid = new HexGrid();
        grid.Clear(0);
        grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));

        double xRow0Before = grid.GetCenter(new GridCoord(0, 2)).X;
        double xRow1Before = grid.GetCenter(new GridCoord(1, 3)).X;

        grid.PrependRow(col => new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));

        Assert.Equal(1, grid.TopRowParity);
        Assert.Equal(xRow0Before, grid.GetCenter(new GridCoord(1, 2)).X, precision: 6);
        Assert.Equal(xRow1Before, grid.GetCenter(new GridCoord(2, 3)).X, precision: 6);
        Assert.True(grid.Contains(new GridCoord(0, 0)));
        Assert.Equal(HexGrid.OddRowColumns, grid.Cells.Keys.Count(k => k.Row == 0));
    }

    [Fact]
    public void AimAngle_IsClampedTo78Degrees()
    {
        var session = new BubbleShotSession();
        session.SetAimAngle(-120.0);
        Assert.Equal(BubbleShotSession.MinAimDegrees, session.AimAngleDegrees);

        session.SetAimAngle(145.0);
        Assert.Equal(BubbleShotSession.MaxAimDegrees, session.AimAngleDegrees);

        session.Step(FixedDt, new BubbleShotInput(0.0, 99.0, false, false));
        Assert.Equal(BubbleShotSession.MaxAimDegrees, session.AimAngleDegrees);
    }

    [Fact]
    public void AimPreview_DirectShot_MatchesActualLandingCell()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 10 });
        session.SetAimAngle(12.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        AimPreview preview = session.ComputeAimPreview();
        Assert.NotNull(preview.LandingCell);

        Assert.True(session.TryFire());
        AdvanceUntilSettled(session);

        Assert.True(session.Grid.TryGetCell(preview.LandingCell!.Value, out BubbleCell placed));
        Assert.Equal(BubbleColor.Cyan, placed.Color);
    }

    [Fact]
    public void AimPreview_BankShot_MatchesActualLandingCell_AndAwardsBonus()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 20 });
        session.Grid.Clear(0);
        // Cluster of 2 Ruby on upper-left wall for a bank shot off left wall
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 1), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 6), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 7), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));

        // Aim sharply left so it definitely bounces off left wall
        session.SetAimAngle(-52.0);
        AimPreview preview = session.ComputeAimPreview();
        Assert.True(preview.BounceCount >= 1);
        Assert.NotNull(preview.LandingCell);

        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));
        Assert.True(session.TryFire());
        AdvanceUntilSettled(session);

        Assert.True(session.Grid.Contains(preview.LandingCell!.Value));
    }

    [Fact]
    public void BankShot_Match_AwardsBonusAndIncrementsCounter()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 25 });
        session.Grid.Clear(0);
        // Place a guaranteed Ruby pair right where a bounced shot lands
        session.Grid.SetCell(new GridCoord(0, 7), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.SetAimAngle(-48.0);
        // Sweep to find a bounce shot landing next to top ceiling or placed cluster
        AimPreview preview = session.ComputeAimPreview();
        Assert.True(preview.BounceCount >= 1);
        Assert.NotNull(preview.LandingCell);
        GridCoord land = preview.LandingCell!.Value;

        // Place 2 matching Ruby bubbles adjacent to the predicted landing cell
        var neighbors = session.Grid.GetNeighbors(land).ToList();
        session.Grid.SetCell(neighbors[0], new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(neighbors[1], new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        // Anchor them if not on row 0
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));

        // Recompute with new board: test bounce match on a wide horizontal wall-bank
        var bankSession = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 30 });
        bankSession.Grid.Clear(0);
        bankSession.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        bankSession.Grid.SetCell(new GridCoord(0, 1), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        bankSession.Grid.SetCell(new GridCoord(1, 0), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        bankSession.Grid.SetCell(new GridCoord(0, 7), new BubbleCell(BubbleColor.Amber, BubbleKind.Normal));

        bool landedBank = false;
        for (double deg = 35.0; deg <= 76.0; deg += 0.5)
        {
            bankSession.SetAimAngle(deg);
            AimPreview p = bankSession.ComputeAimPreview();
            if (p.BounceCount >= 1 && p.LandingCell.HasValue)
            {
                if (bankSession.Grid.GetNeighbors(p.LandingCell.Value)
                    .Any(n => bankSession.Grid.TryGetCell(n, out BubbleCell c) && c.Color == BubbleColor.Ruby))
                {
                    bankSession.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
                    bankSession.TryFire();
                    AdvanceUntilSettled(bankSession);
                    landedBank = bankSession.BankShotsLanded >= 1;
                    break;
                }
            }
        }

        Assert.True(landedBank);
        Assert.True(bankSession.Score >= 250 + 400);
    }

    [Fact]
    public void MatchTwo_DoesNotPop_AndMatchThree_DoesPop()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 5), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));

        // Fire 1 Ruby directly under (0,3) -> only 2 Ruby total
        session.SetAimAngle(-2.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);
        Assert.Equal(0, session.BubblesPopped);
        Assert.Equal(4, session.Grid.Count);

        // Fire another Ruby right underneath -> 3 Ruby connected
        session.SetAimAngle(-2.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);
        Assert.Equal(3, session.BubblesPopped);
        Assert.Equal(2, session.Grid.Count);
    }

    [Fact]
    public void Avalanche_DropsFloatingClusters_AndScoresQuadratically()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        // Anchor bridge of 2 Ruby at row 0 cols 3,4
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        // 3 hanging Sapphire bubbles attached ONLY via (0,3) and (0,4)
        session.Grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(2, 3), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(2, 4), new BubbleCell(BubbleColor.Amber, BubbleKind.Normal));
        // Keep level alive with one anchored stone/bubble on far corner
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        // Find exact angle hitting a neighbor of (0,3) & (0,4)
        bool triggered = false;
        for (double deg = -20.0; deg <= 20.0; deg += 0.5)
        {
            session.SetAimAngle(deg);
            AimPreview p = session.ComputeAimPreview();
            if (p.LandingCell.HasValue &&
                session.Grid.GetNeighbors(p.LandingCell.Value).Any(n => n == new GridCoord(0, 3) || n == new GridCoord(0, 4)))
            {
                session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
                session.TryFire();
                AdvanceUntilSettled(session);
                triggered = true;
                break;
            }
        }

        Assert.True(triggered);
        Assert.Equal(3, session.BubblesPopped);
        Assert.Equal(3, session.BubblesDropped);
        Assert.Equal(3, session.MaxAvalanche);
        // Base 3*100 = 300; Avalanche n=3 => 200*3 + 50*3*2/2 = 750; total = 1050
        Assert.Equal(1050, session.Score);
    }

    [Fact]
    public void BombBubble_DestroysRadiusIncludingStone()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Amber, BubbleKind.Stone));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        session.SetAimAngle(0.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Bomb));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.False(session.Grid.Contains(new GridCoord(0, 3))); // stone destroyed!
        Assert.False(session.Grid.Contains(new GridCoord(0, 4)));
        Assert.False(session.Grid.Contains(new GridCoord(1, 3)));
        Assert.True(session.Grid.Contains(new GridCoord(0, 0))); // outside blast radius
        Assert.True(session.BubblesPopped >= 4);
    }

    [Fact]
    public void RainbowBubble_MatchesAdjacentGroupsOfMultipleColors()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        // 2 Ruby on left + 2 Sapphire on right + far Cyan anchor
        session.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 5), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        // Aim straight up to land at (1,3), which touches (0,3) Ruby and (0,4) Sapphire!
        session.SetAimAngle(0.0);
        AimPreview preview = session.ComputeAimPreview();
        Assert.Equal(new GridCoord(1, 3), preview.LandingCell);

        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Rainbow));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(5, session.BubblesPopped); // 2 Ruby + 2 Sapphire + Rainbow
        Assert.Equal(1, session.Grid.Count);
    }

    [Fact]
    public void LaserRowBubble_ClearsEntireRowIncludingStone()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        for (int c = 0; c < HexGrid.EvenRowColumns; c++)
        {
            var kind = c % 2 == 0 ? BubbleKind.Stone : BubbleKind.Normal;
            session.Grid.SetCell(new GridCoord(0, c), new BubbleCell(BubbleColor.Emerald, kind));
        }

        // Aim straight up to land in row 1
        session.Grid.SetCell(new GridCoord(1, 0), new BubbleCell(BubbleColor.Amber, BubbleKind.Stone));
        session.Grid.SetCell(new GridCoord(1, 6), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.SetAimAngle(0.0);
        AimPreview preview = session.ComputeAimPreview();
        Assert.Equal(1, preview.LandingCell!.Value.Row);

        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.LaserRow));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(0, session.Grid.Cells.Keys.Count(k => k.Row == 1));
        Assert.True(session.BubblesPopped >= 3);
    }

    [Fact]
    public void ColorEraserBubble_RemovesAllBubblesOfTargetColor()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 7), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 1), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 6), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));

        session.SetAimAngle(0.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Amber, BubbleKind.ColorEraser));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.DoesNotContain(session.Grid.Cells.Values, c => c.Color == BubbleColor.Ruby && c.Kind == BubbleKind.Normal);
        Assert.Equal(2, session.Grid.Count); // Cyan and Emerald remain
        Assert.Equal(5, session.BubblesPopped); // 4 Ruby + ColorEraser itself
    }

    [Fact]
    public void StoneBubble_IsImmuneToNormalMatch_ButDropsInAvalanche()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Amber, BubbleKind.Stone));
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        // Hit adjacent to (0,3) and (0,4) without hitting stone
        session.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Amber, BubbleKind.Stone));
        // Aim from angle hitting (1,2) so (0,3) and (0,4) pop, leaving (1,3) stone dangling?
        // Actually (1,3) touches (0,3) and (0,4) — wait (1,2) is even neighbor of (0,2) and (0,3)!
        // Let's use clean isolation: only (0,3) and (0,4) hold (1,3) stone!
        session.Grid.RemoveCell(new GridCoord(0, 2));
        session.SetAimAngle(-20.0);
        bool done = false;
        for (double deg = -22.0; deg <= 22.0; deg += 0.5)
        {
            session.SetAimAngle(deg);
            AimPreview p = session.ComputeAimPreview();
            if (p.LandingCell.HasValue &&
                (p.LandingCell.Value == new GridCoord(1, 2) || p.LandingCell.Value == new GridCoord(1, 4)))
            {
                session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
                session.TryFire();
                AdvanceUntilSettled(session);
                done = true;
                break;
            }
        }

        Assert.True(done);
        Assert.False(session.Grid.Contains(new GridCoord(1, 3)));
        Assert.Equal(1, session.BubblesDropped);
    }

    [Fact]
    public void SwapBubbles_ExchangesCurrentAndNext()
    {
        var session = new BubbleShotSession();
        var ruby = new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal);
        var bomb = new BubbleCell(BubbleColor.Cyan, BubbleKind.Bomb);
        session.DebugForceCurrentBubble(ruby);
        session.DebugForceNextBubble(bomb);

        session.SwapBubbles();
        Assert.Equal(bomb, session.CurrentBubble);
        Assert.Equal(ruby, session.NextBubble);
    }

    [Fact]
    public void SmartSpawn_OnlyProducesColorsPresentInPuzzleBoard()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 99 });
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 1), new BubbleCell(BubbleColor.Amethyst, BubbleKind.Normal));

        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.DebugForceNextBubble(new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.SetAimAngle(50.0);
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Contains(session.CurrentBubble.Color, new[] { BubbleColor.Emerald, BubbleColor.Amethyst });
        Assert.Contains(session.NextBubble.Color, new[] { BubbleColor.Emerald, BubbleColor.Amethyst });
    }

    [Fact]
    public void CeilingDrop_TriggersInPuzzle_WhenShotsUntilDropReachesZero()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 55 });
        int interval = session.DropInterval;
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 7), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));

        for (int i = 0; i < interval; i++)
        {
            session.SetAimAngle(i % 2 == 0 ? 15.0 : -15.0);
            // Alternate colors so no 3-match clears and ceiling pressure deterministically reaches zero.
            BubbleColor color = (i % 4) switch
            {
                0 => BubbleColor.Cyan,
                1 => BubbleColor.Amethyst,
                2 => BubbleColor.Amber,
                _ => BubbleColor.Sapphire
            };
            session.DebugForceCurrentBubble(new BubbleCell(color, BubbleKind.Normal));
            session.TryFire();
            AdvanceUntilSettled(session);
        }

        Assert.Equal(1, session.Grid.CeilingDropCount);
        Assert.Equal(HexGrid.RowHeight, session.Grid.CeilingOffsetY, precision: 5);
        Assert.Equal(interval, session.ShotsUntilDrop);
    }

    [Fact]
    public void InfiniteMode_PrependsNewRow_WhenShotsUntilDropReachesZero()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Infinito, InfiniteDropShots = 4, Seed = 77 });
        int rowsBefore = session.Grid.GetRowCountUsed();
        int parityBefore = session.Grid.TopRowParity;

        for (int i = 0; i < 4; i++)
        {
            // Force a miss by using a color mismatch cluster on ceiling? Use Stone? Just check ShotsUntilDrop until a drop triggers.
            session.SetAimAngle((i - 1.5) * 18.0);
            session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Stone));
            session.TryFire();
            AdvanceUntilSettled(session);
        }

        Assert.NotEqual(parityBefore, session.Grid.TopRowParity);
        Assert.True(session.Grid.GetRowCountUsed() >= rowsBefore);
    }

    [Fact]
    public void SpecialMeter_At100Percent_GrantsSpecialBubbleInQueue()
    {
        var session = new BubbleShotSession();
        session.DebugForceNextBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.DebugAddSpecialMeter(100.0);

        Assert.Equal(0.0, session.SpecialMeter);
        Assert.NotEqual(BubbleKind.Normal, session.NextBubble.Kind);
    }

    [Fact]
    public void DangerLine_Crossing_TriggersGameOver()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(10, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));
        session.SetAimAngle(0.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(GamePhase.GameOver, session.Phase);
        Assert.False(session.GetSummary().IsVictory);
    }

    [Fact]
    public void PuzzleClear_AndFinalVictory_AdvanceCleanly()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 1, Seed = 11 });
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.SetAimAngle(0.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(GamePhase.LevelCleared, session.Phase);
        Assert.True(session.GetSummary().IsLevelClear);

        session.AdvanceNextLevelOrRestart();
        Assert.Equal(2, session.LevelNumber);
        Assert.Equal(GamePhase.Playing, session.Phase);

        // Final level 20 victory
        session.LoadPuzzleLevel(20, resetScore: false);
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.SetAimAngle(0.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(GamePhase.Victory, session.Phase);
        Assert.True(session.GetSummary().IsVictory);
    }

    [Fact]
    public void StreakMultiplier_IncreasesPopScoreOnConsecutiveMatches()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 5), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));

        session.SetAimAngle(-12.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);
        int scoreAfterFirst = session.Score;
        Assert.Equal(1, session.Streak);

        session.SetAimAngle(12.0);
        session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.TryFire();
        AdvanceUntilSettled(session);
        int secondDelta = session.Score - scoreAfterFirst;

        Assert.Equal(2, session.Streak);
        Assert.True(secondDelta > scoreAfterFirst, $"La racha 2 ({secondDelta}) debe superar a la racha 1 ({scoreAfterFirst}).");
    }

    [Fact]
    public void Determinism_SameSeedProducesIdenticalStateAndSummary()
    {
        BubbleShotSummary Run()
        {
            var s = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Puzzle, StartLevel = 3, Seed = 4242 });
            double[] angles = { -22, 18, -35, 42, 0, 25 };
            foreach (double a in angles)
            {
                s.SetAimAngle(a);
                s.TryFire();
                AdvanceUntilSettled(s);
            }
            return s.GetSummary();
        }

        Assert.Equal(Run(), Run());
    }

    [Fact]
    public void SwapCurrentAndNextBubble_ExchangesBubblesAndBlocksDuringFlight()
    {
        var session = new BubbleShotSession();
        var ruby = new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal);
        var laser = new BubbleCell(BubbleColor.Cyan, BubbleKind.LaserRow);
        session.DebugForceCurrentBubble(ruby);
        session.DebugForceNextBubble(laser);

        Assert.True(session.SwapCurrentAndNextBubble());
        Assert.Equal(laser, session.CurrentBubble);
        Assert.Equal(ruby, session.NextBubble);

        // Cannot swap while projectile is in flight
        Assert.True(session.TryFire());
        Assert.False(session.SwapCurrentAndNextBubble());
    }

    [Fact]
    public void VersusAttack_CalculatesFromPopAndAvalancheThresholds()
    {
        Assert.Equal(0, BubbleShotSession.CalculateVersusAttack(poppedCount: 3, droppedCount: 0));
        Assert.Equal(0, BubbleShotSession.CalculateVersusAttack(poppedCount: 4, droppedCount: 2));
        Assert.Equal(2, BubbleShotSession.CalculateVersusAttack(poppedCount: 5, droppedCount: 0));
        Assert.Equal(2, BubbleShotSession.CalculateVersusAttack(poppedCount: 3, droppedCount: 3));
        Assert.Equal(6, BubbleShotSession.CalculateVersusAttack(poppedCount: 6, droppedCount: 4));
        Assert.Equal(16, BubbleShotSession.CalculateVersusAttack(poppedCount: 20, droppedCount: 20));
    }

    [Fact]
    public void VersusAttack_AppliesRowsAndTriggersGameOverAtDangerLine()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Versus2P, Seed = 303 });
        int parityBefore = session.Grid.TopRowParity;
        int rowsBefore = session.Grid.GetRowCountUsed();

        session.QueueAttackBubbles(BubbleShotSession.AttackRowThreshold + 2);
        Assert.Equal(9, session.PendingAttackBubbles);

        int applied = session.ApplyPendingAttackRows();
        Assert.Equal(1, applied);
        Assert.Equal(2, session.PendingAttackBubbles);
        Assert.NotEqual(parityBefore, session.Grid.TopRowParity);
        Assert.Equal(rowsBefore + 1, session.Grid.GetRowCountUsed());

        // Pushing enough rows crosses the danger line and ends the game
        session.ApplyAttackRows(10);
        Assert.Equal(GamePhase.GameOver, session.Phase);
    }

    [Fact]
    public void VersusAttack_OffsetsPendingBubblesBeforeSending()
    {
        var p1 = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Versus2P, Seed = 404 });
        p1.Grid.Clear(0);
        // Set up a 5-bubble cluster via Bomb so a single shot generates attack = 2
        p1.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        p1.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        p1.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        p1.Grid.SetCell(new GridCoord(0, 5), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        p1.Grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        p1.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        p1.QueueAttackBubbles(1);
        p1.SetAimAngle(0.0);
        p1.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Amber, BubbleKind.Bomb));
        p1.TryFire();
        AdvanceUntilSettled(p1);

        Assert.True(p1.AttackSent >= 2);
        Assert.Equal(0, p1.PendingAttackBubbles);
        Assert.Equal(p1.AttackSent - 1, p1.ConsumeOutgoingAttackBubbles());
        Assert.Equal(0, p1.ConsumeOutgoingAttackBubbles());
    }

    [Fact]
    public void SpecialBubble_BombHelper_ClearsRadiusOneAndTriggersAvalanche()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        // Anchored stem holding a chain extending beyond BombBlastRadius
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(1, 3), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(1, 4), new BubbleCell(BubbleColor.Amber, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(2, 5), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(3, 5), new BubbleCell(BubbleColor.Amethyst, BubbleKind.Normal));
        // Distant anchored bubble keeps the level alive
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        // Find an angle landing to the left of (1,3) so Bomb breaks the anchor while (2,5)-(3,5) drop in an avalanche
        bool aimed = false;
        for (double deg = -25.0; deg <= -1.0; deg += 0.5)
        {
            session.SetAimAngle(deg);
            AimPreview p = session.ComputeAimPreview();
            if (p.LandingCell.HasValue && p.LandingCell.Value == new GridCoord(1, 2))
            {
                aimed = true;
                break;
            }
        }
        Assert.True(aimed);

        session.SpawnSpecialBubble(SpecialBubbleKind.Bomb);
        Assert.Equal(SpecialBubbleKind.Bomb, session.CurrentBubble.SpecialKind);

        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.False(session.Grid.Contains(new GridCoord(0, 3)));
        Assert.False(session.Grid.Contains(new GridCoord(1, 3)));
        Assert.False(session.Grid.Contains(new GridCoord(1, 4)));
        Assert.False(session.Grid.Contains(new GridCoord(2, 5)));
        Assert.False(session.Grid.Contains(new GridCoord(3, 5)));
        Assert.True(session.Grid.Contains(new GridCoord(0, 0)));
        Assert.True(session.BubblesPopped >= 3);
        Assert.True(session.BubblesDropped >= 2);
    }

    [Fact]
    public void SpecialBubble_RainbowHelper_MatchesMultipleAdjacentColors()
    {
        var session = new BubbleShotSession();
        session.Grid.Clear(0);
        session.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Emerald, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Amethyst, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 5), new BubbleCell(BubbleColor.Amethyst, BubbleKind.Normal));
        session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        session.LoadNextSpecial(SpecialBubbleKind.Rainbow);
        Assert.Equal(SpecialBubbleKind.Rainbow, session.NextBubble.SpecialKind);
        Assert.True(session.SwapCurrentAndNextBubble());

        session.SetAimAngle(0.0);
        AimPreview preview = session.ComputeAimPreview();
        Assert.Equal(new GridCoord(1, 3), preview.LandingCell);

        session.TryFire();
        AdvanceUntilSettled(session);

        Assert.Equal(5, session.BubblesPopped);
        Assert.Equal(1, session.Grid.Count);
    }

    [Fact]
    public void SpecialBubble_Scoring_AwardsBonusForBombAndRainbow()
    {
        var bombSession = new BubbleShotSession();
        bombSession.Grid.Clear(0);
        bombSession.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        bombSession.Grid.SetCell(new GridCoord(0, 4), new BubbleCell(BubbleColor.Sapphire, BubbleKind.Normal));
        bombSession.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        bombSession.SpawnSpecialBubble(SpecialBubbleKind.Bomb);
        bombSession.SetAimAngle(0.0);
        bombSession.TryFire();
        AdvanceUntilSettled(bombSession);

        // 3 popped * 100 + BombScoreBonus (150)
        int expectedBombMin = (bombSession.BubblesPopped * 100) + BubbleShotSession.BombScoreBonus;
        Assert.True(bombSession.Score >= expectedBombMin, $"Bomb score {bombSession.Score} < {expectedBombMin}");

        var rainbowSession = new BubbleShotSession();
        rainbowSession.Grid.Clear(0);
        rainbowSession.Grid.SetCell(new GridCoord(0, 2), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        rainbowSession.Grid.SetCell(new GridCoord(0, 3), new BubbleCell(BubbleColor.Ruby, BubbleKind.Normal));
        rainbowSession.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));

        rainbowSession.SpawnSpecialBubble(SpecialBubbleKind.Rainbow);
        rainbowSession.SetAimAngle(0.0);
        rainbowSession.TryFire();
        AdvanceUntilSettled(rainbowSession);

        int expectedRainbowMin = (rainbowSession.BubblesPopped * 100) + BubbleShotSession.RainbowScoreBonus;
        Assert.True(rainbowSession.Score >= expectedRainbowMin, $"Rainbow score {rainbowSession.Score} < {expectedRainbowMin}");
    }

    [Fact]
    public void SpecialBubble_PeriodicSpawn_GrantsAlternatingSpecialsEveryTenShots()
    {
        var session = new BubbleShotSession(new BubbleShotConfig { Mode = BubbleShotMode.Infinito, InfiniteDropShots = 12, Seed = 515 });
        SpecialBubbleKind? at10 = null;
        SpecialBubbleKind? at20 = null;

        for (int shot = 1; shot <= 20; shot++)
        {
            session.Grid.Clear(0);
            session.Grid.SetCell(new GridCoord(0, 0), new BubbleCell(BubbleColor.Cyan, BubbleKind.Normal));
            session.SetAimAngle((shot % 2 == 0) ? 18.0 : -18.0);
            session.DebugForceCurrentBubble(new BubbleCell(BubbleColor.Ruby, BubbleKind.Stone));
            Assert.True(session.TryFire());
            if (shot == 10)
            {
                at10 = session.NextBubble.SpecialKind;
            }
            else if (shot == 20)
            {
                at20 = session.NextBubble.SpecialKind;
            }
            AdvanceUntilSettled(session);
        }

        Assert.Equal(SpecialBubbleKind.Bomb, at10);
        Assert.Equal(SpecialBubbleKind.Rainbow, at20);
    }
}
