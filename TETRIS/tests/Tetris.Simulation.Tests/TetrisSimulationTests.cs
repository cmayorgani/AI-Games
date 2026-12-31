using Tetris.Simulation;

namespace Tetris.Simulation.Tests;

public sealed class TetrisSimulationTests
{
    private static void FillRow(TetrisSession session, int visibleRow, int skipCol = -1, TetrominoType type = TetrominoType.J)
    {
        for (int c = 0; c < TetrisSession.Columns; c++)
        {
            if (c != skipCol)
            {
                session.DebugSetCell(c, visibleRow, type);
            }
        }
    }

    private static void ClearAnim(TetrisSession session)
    {
        session.Step(TetrisSession.LineClearAnimSeconds + 0.05);
    }

    [Fact]
    public void SevenBag_ContainsEveryTetrominoExactlyOncePerBag()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 101 });
        var drawn = session.DebugDrawBagPieces(21);

        // First piece was already spawned in constructor, so verify full aligned 7-piece windows
        var fresh = new TetrisSession(new TetrisConfig { Seed = 202 });
        var seq = new List<TetrominoType> { fresh.Active!.Type };
        seq.AddRange(fresh.DebugDrawBagPieces(20));

        for (int bag = 0; bag < 3; bag++)
        {
            var chunk = seq.Skip(bag * 7).Take(7).ToHashSet();
            Assert.Equal(7, chunk.Count);
        }
        Assert.Equal(21, drawn.Count);
    }

    [Fact]
    public void MoveLeftRight_RespectsBoardWalls()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 1 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 2);

        for (int i = 0; i < 12; i++) session.TryMove(-1, 0);
        Assert.Equal(-1, session.Active!.Col); // O cells sit at local Col 1..2 => board Col 0..1

        for (int i = 0; i < 15; i++) session.TryMove(1, 0);
        Assert.Equal(7, session.Active!.Col); // O cells sit at board Col 8..9
    }

    [Fact]
    public void RotationCwAndCcw_WorkForAllTetrominos()
    {
        foreach (TetrominoType t in Enum.GetValues<TetrominoType>())
        {
            var session = new TetrisSession(new TetrisConfig { Seed = 7 });
            session.DebugClearBoard();
            session.DebugSpawnPiece(t, col: 3, visibleRow: 5, rotation: 0);

            Assert.True(session.TryRotate(1), $"CW failed for {t}");
            Assert.Equal(1, session.Active!.Rotation);
            Assert.True(session.TryRotate(-1), $"CCW failed for {t}");
            Assert.Equal(0, session.Active!.Rotation);
        }
    }

    [Fact]
    public void SrsWallKick_ShiftsPieceAwayFromLeftAndRightWalls()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 2 });
        session.DebugClearBoard();

        // T vertical en pared izquierda -> rotar CW requiere kick (+1, 0)
        session.DebugSpawnPiece(TetrominoType.T, col: -1, visibleRow: 6, rotation: 1);
        Assert.True(session.TryRotate(1));
        Assert.True(session.Active!.Col >= 0);

        // I vertical en pared derecha -> rotar CW requiere kick hacia izquierda
        session.DebugSpawnPiece(TetrominoType.I, col: 7, visibleRow: 6, rotation: 1);
        Assert.True(session.TryRotate(1));
        Assert.True(session.Active!.Col <= 6);
    }

    [Fact]
    public void SoftDrop_AwardsOnePointPerCell()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 3 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 0);
        int startRow = session.Active!.Row;

        session.Step(0.08, new TetrisActionInput(SoftDrop: true));
        int moved = session.Active!.Row - startRow;
        Assert.True(moved > 0);
        Assert.Equal(moved, session.Score);
    }

    [Fact]
    public void HardDrop_MatchesGhostRowAndAwardsTwoPointsPerCell()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 4 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 0);
        int dist = session.GetGhostRow() - session.Active!.Row;

        int dropped = session.PerformHardDrop();
        Assert.Equal(dist, dropped);
        Assert.Equal(dist * 2, session.Score);
        Assert.Equal(TetrominoType.O, session.DebugGetCell(5, 19));
    }

    [Fact]
    public void Hold_StoresSwapsAndBlocksDoubleHoldPerTurn()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 5 });
        var first = session.Active!.Type;

        Assert.True(session.TryHold());
        Assert.Equal(first, session.HoldPiece);
        Assert.False(session.CanHold);
        Assert.False(session.TryHold());

        session.PerformHardDrop();
        Assert.True(session.CanHold);
        var beforeSwap = session.Active!.Type;
        Assert.True(session.TryHold());
        Assert.Equal(first, session.Active!.Type);
        Assert.Equal(beforeSwap, session.HoldPiece);
    }

    [Fact]
    public void SingleDoubleTripleAndTetris_ScoreAndCollapseCorrectly()
    {
        // Single (100)
        var s1 = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 10 });
        s1.DebugClearBoard();
        FillRow(s1, 19, skipCol: 4);
        s1.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 0, rotation: 1); // local Col 2 => board Col 4
        s1.PerformHardDrop();
        ClearAnim(s1);
        Assert.Equal(1, s1.Lines);
        Assert.True(s1.Score >= 100);

        // Double (300) — bloque extra en (0, 17) para evitar Perfect Clear
        var s2 = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 11 });
        s2.DebugClearBoard();
        s2.DebugSetCell(0, 17, TetrominoType.L);
        for (int c = 0; c < 10; c++)
        {
            if (c != 4 && c != 5)
            {
                s2.DebugSetCell(c, 18, TetrominoType.J);
                s2.DebugSetCell(c, 19, TetrominoType.J);
            }
        }
        s2.DebugSpawnPiece(TetrominoType.O, col: 3, visibleRow: 18); // board Col 4..5
        s2.PerformHardDrop();
        ClearAnim(s2);
        Assert.Equal(2, s2.Lines);
        Assert.Equal(300, s2.Score);

        // Triple (500)
        var s3 = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 12 });
        s3.DebugClearBoard();
        for (int r = 17; r <= 19; r++) FillRow(s3, r, skipCol: 4);
        s3.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        s3.PerformHardDrop();
        ClearAnim(s3);
        Assert.Equal(3, s3.Lines);
        Assert.True(s3.Score >= 500);

        // Tetris (800)
        var s4 = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 13 });
        s4.DebugClearBoard();
        for (int r = 16; r <= 19; r++) FillRow(s4, r, skipCol: 4);
        s4.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        s4.PerformHardDrop();
        ClearAnim(s4);
        Assert.Equal(4, s4.Lines);
        Assert.Equal(1, s4.Tetrises);
        Assert.True(s4.Score >= 800);
        Assert.True(s4.BackToBack);
    }

    [Fact]
    public void LineClear_ShiftsRowsAboveDownward()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 14 });
        session.DebugClearBoard();
        FillRow(session, 19, skipCol: 9);
        session.DebugSetCell(0, 18, TetrominoType.L); // should drop to row 19

        session.DebugSpawnPiece(TetrominoType.I, col: 7, visibleRow: 16, rotation: 1); // board Col 9
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.Equal(TetrominoType.L, session.DebugGetCell(0, 19));
    }

    [Fact]
    public void TSpinDetection_AndBackToBackMultiplier()
    {
        var session = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 15 });
        session.DebugClearBoard();

        // Setup classic T-Spin Single pocket at bottom left:
        // Row 19 filled except col 1; corners (0,17), (2,17), (0,19), (2,19) occupied
        FillRow(session, 19, skipCol: 1);
        session.DebugSetCell(0, 17, TetrominoType.J);
        session.DebugSetCell(2, 17, TetrominoType.J);
        // Spawn T in rotation 1 at (0, 17); CW rotation puts it into rotation 2 filling (0,18),(1,18),(2,18),(1,19)
        session.DebugSpawnPiece(TetrominoType.T, col: 0, visibleRow: 17, rotation: 1);
        Assert.True(session.TryRotate(1));
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.True(session.TSpins >= 1);
        Assert.True(session.BackToBack);
        Assert.True(session.Score >= 800);

        // Second difficult clear triggers B2B (1.5x)
        int beforeB2B = session.Score;
        for (int r = 16; r <= 19; r++) FillRow(session, r, skipCol: 9);
        session.DebugSpawnPiece(TetrominoType.I, col: 7, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.True(session.Score - beforeB2B >= 1200); // 800 * 1.5
    }

    [Fact]
    public void Combo_IncrementsOnConsecutiveClearsAndResetsOnMiss()
    {
        var session = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 16 });
        session.DebugClearBoard();

        FillRow(session, 19, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);
        Assert.Equal(0, session.Combo);

        FillRow(session, 19, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);
        Assert.Equal(1, session.Combo);

        // Miss resets combo
        session.DebugSpawnPiece(TetrominoType.O, col: 0, visibleRow: 0);
        session.PerformHardDrop();
        Assert.Equal(0, session.Combo);
    }

    [Fact]
    public void PerfectClear_AwardsBonusWhenBoardBecomesEmpty()
    {
        var session = new TetrisSession(new TetrisConfig { StartLevel = 1, Seed = 17 });
        session.DebugClearBoard();
        FillRow(session, 19, skipCol: 4);
        FillRow(session, 19, skipCol: 5);
        session.DebugSetCell(4, 19, null);
        session.DebugSetCell(5, 19, null);
        session.DebugSetCell(4, 18, null);
        session.DebugSetCell(5, 18, null);
        for (int c = 0; c < 10; c++)
        {
            if (c != 4 && c != 5)
            {
                session.DebugSetCell(c, 18, TetrominoType.S);
                session.DebugSetCell(c, 19, TetrominoType.S);
            }
        }

        session.DebugSpawnPiece(TetrominoType.O, col: 3, visibleRow: 18);
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.Equal(1, session.PerfectClears);
        Assert.Equal(2100, session.Score); // Double (300) + Perfect Clear (1800)
    }

    [Fact]
    public void LockDelay_LocksAfterHalfSecondAndResetsOnMove()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 18 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 18); // touching floor

        session.Step(0.35);
        Assert.NotNull(session.Active);
        Assert.True(session.TryMove(1, 0)); // resets lock timer
        session.Step(0.35);
        Assert.NotNull(session.Active); // still not locked thanks to reset

        session.Step(0.25);
        Assert.Equal(TetrominoType.O, session.DebugGetCell(6, 19));
    }

    [Fact]
    public void LockDelay_CapsResetsAtFifteen()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 19 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 18);

        for (int i = 0; i < TetrisSession.MaxLockResets + 4; i++)
        {
            int dir = (i % 2 == 0) ? 1 : -1;
            session.TryMove(dir, 0);
        }

        session.Step(TetrisSession.LockDelaySeconds + 0.05);
        Assert.NotNull(session.DebugGetCell(5, 19) ?? session.DebugGetCell(6, 19));
    }

    [Fact]
    public void Marathon_LevelsUpEveryTenLinesAndAcceleratesGravity()
    {
        double g1 = TetrisSession.GetGravityIntervalSeconds(1);
        double g10 = TetrisSession.GetGravityIntervalSeconds(10);
        Assert.True(g10 < g1);

        var session = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Maraton, StartLevel = 1, Seed = 20 });
        session.DebugClearBoard();
        session.DebugSetLines(9);
        FillRow(session, 19, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.Equal(10, session.Lines);
        Assert.Equal(2, session.Level);
    }

    [Fact]
    public void Sprint40_ReachesVictoryAtFortyLines()
    {
        var session = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Sprint40, Seed = 21 });
        session.DebugClearBoard();
        session.DebugSetLines(39);
        FillRow(session, 19, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.Equal(GamePhase.Victory, session.Phase);
        Assert.True(session.GetSummary().IsVictory);
    }

    [Fact]
    public void Ultra2Min_ReachesVictoryWhenTimeExpires()
    {
        var session = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Ultra2Min, Seed = 22 });
        session.Step(120.5);

        Assert.Equal(GamePhase.Victory, session.Phase);
        Assert.Equal(0.0, session.RemainingSeconds);
        Assert.True(session.GetSummary().IsVictory);
    }

    [Fact]
    public void BlockOut_TriggersGameOverWhenSpawnAreaIsBlocked()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 23 });
        session.DebugClearBoard();
        for (int c = 2; c <= 7; c++)
        {
            session.DebugSetCell(c, 0, TetrominoType.Z);
            session.DebugSetCell(c, -1, TetrominoType.Z);
            session.DebugSetCell(c, -2, TetrominoType.Z);
        }
        session.DebugSpawnPiece(TetrominoType.O, col: 4, visibleRow: 18);
        session.PerformHardDrop();

        Assert.Equal(GamePhase.GameOver, session.Phase);
        Assert.False(session.GetSummary().IsVictory);
    }

    [Fact]
    public void SameSeedAndInputs_ProduceDeterministicState()
    {
        var s1 = new TetrisSession(new TetrisConfig { Seed = 777 });
        var s2 = new TetrisSession(new TetrisConfig { Seed = 777 });

        for (int i = 0; i < 400; i++)
        {
            var inp = new TetrisActionInput(
                MoveLeft: i % 17 == 0,
                MoveRight: i % 23 == 0,
                RotateCw: i % 19 == 0,
                HardDrop: i % 40 == 0,
                Hold: i == 50);
            s1.Step(0.02, inp);
            s2.Step(0.02, inp);
        }

        Assert.Equal(s1.Score, s2.Score);
        Assert.Equal(s1.Lines, s2.Lines);
        Assert.Equal(s1.Active?.Type, s2.Active?.Type);
        Assert.Equal(s1.Active?.Col, s2.Active?.Col);
        Assert.Equal(s1.Active?.Row, s2.Active?.Row);
    }

    [Fact]
    public void Rotate180_TurnsHalfRotationAndUsesBasicKicks()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 301 });
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.T, col: 3, visibleRow: 5, rotation: 0);

        Assert.True(session.TryRotate180());
        Assert.Equal(2, session.Active!.Rotation);

        // Via input struct
        session.Step(0.016, new TetrisActionInput(Rotate180: true));
        Assert.Equal(0, session.Active!.Rotation);

        // Floor kick (0, -1): T at bottom row rotation 1 -> rotating 180 or blocked cleanly
        session.DebugClearBoard();
        session.DebugSpawnPiece(TetrominoType.T, col: 3, visibleRow: 17, rotation: 0);
        session.DebugSetCell(4, 19, TetrominoType.J);
        Assert.True(session.TryRotate180());
        Assert.Equal(2, session.Active!.Rotation);
    }

    [Fact]
    public void GarbageLines_HaveExactlyOneHolePerRowAndOffsetWithAttack()
    {
        var session = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Versus2P, Seed = 401 });
        session.DebugClearBoard();
        session.AddGarbageLines(3);

        for (int r = 17; r <= 19; r++)
        {
            int holes = 0;
            for (int c = 0; c < TetrisSession.Columns; c++)
            {
                if (!session.DebugGetCell(c, r).HasValue)
                {
                    holes++;
                }
                else
                {
                    Assert.True(session.DebugIsGarbageCell(c, r));
                }
            }
            Assert.Equal(1, holes);
        }

        // Queue 3 garbage, clear a Tetris (attack = 4): cancels 3 and sends 1
        session.DebugClearBoard();
        session.QueueGarbage(3);
        Assert.Equal(3, session.PendingGarbage);

        for (int r = 16; r <= 19; r++) FillRow(session, r, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);

        Assert.Equal(0, session.PendingGarbage);
        Assert.Equal(4, session.AttackSent);
        Assert.Equal(1, session.ConsumeOutgoingAttack());
        Assert.Equal(0, session.ConsumeOutgoingAttack());
    }

    [Fact]
    public void AttackCalculation_MatchesDoubleTripleTetrisTSpinB2BCombo()
    {
        Assert.Equal(0, TetrisSession.CalculateAttack(1, isTSpin: false, wasBackToBack: false, combo: 0));
        Assert.Equal(1, TetrisSession.CalculateAttack(2, isTSpin: false, wasBackToBack: false, combo: 0));
        Assert.Equal(2, TetrisSession.CalculateAttack(3, isTSpin: false, wasBackToBack: false, combo: 0));
        Assert.Equal(4, TetrisSession.CalculateAttack(4, isTSpin: false, wasBackToBack: false, combo: 0));
        Assert.Equal(5, TetrisSession.CalculateAttack(4, isTSpin: false, wasBackToBack: true, combo: 0));
        Assert.Equal(2, TetrisSession.CalculateAttack(1, isTSpin: true, wasBackToBack: false, combo: 0));
        Assert.Equal(4, TetrisSession.CalculateAttack(2, isTSpin: true, wasBackToBack: false, combo: 0));
        Assert.Equal(6, TetrisSession.CalculateAttack(3, isTSpin: true, wasBackToBack: false, combo: 0));
        Assert.Equal(7, TetrisSession.CalculateAttack(3, isTSpin: true, wasBackToBack: true, combo: 0));
        Assert.Equal(2, TetrisSession.CalculateAttack(2, isTSpin: false, wasBackToBack: false, combo: 1));
    }

    [Fact]
    public void PpsAndApm_ExposeAccurateMetricsInSnapshot()
    {
        var session = new TetrisSession(new TetrisConfig { Seed = 501 });
        session.DebugClearBoard();
        session.Step(4.0);

        for (int r = 16; r <= 19; r++) FillRow(session, r, skipCol: 4);
        session.DebugSpawnPiece(TetrominoType.I, col: 2, visibleRow: 16, rotation: 1);
        session.PerformHardDrop();
        ClearAnim(session);

        session.DebugSpawnPiece(TetrominoType.O, col: 0, visibleRow: 0);
        session.PerformHardDrop();

        var snap = session.GetSnapshot();
        Assert.Equal(2, snap.PiecesPlaced);
        Assert.Equal(4, snap.AttackSent);
        Assert.Equal(2.0 / Math.Max(0.5, snap.ElapsedSeconds), snap.PiecesPerSecond, precision: 4);
        Assert.Equal(4.0 * 60.0 / Math.Max(1.0, snap.ElapsedSeconds), snap.AttackPerMinute, precision: 4);
    }

    [Fact]
    public void Versus2P_DeclaresVictoryWhenOpponentCollapses()
    {
        var p1 = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Versus2P, Seed = 601 });
        var p2 = new TetrisSession(new TetrisConfig { Mode = TetrisMode.Versus2P, Seed = 601 });
        p1.DebugClearBoard();
        p2.DebugClearBoard();

        // P2 fills near top and receives garbage overflow
        for (int r = 0; r < 10; r++) FillRow(p2, r, skipCol: 0);
        p2.QueueGarbage(12);
        p2.PerformHardDrop(); // locks with 0 clears, applies queued garbage -> overflow

        if (p2.Phase == GamePhase.GameOver && p1.Phase == GamePhase.Playing)
        {
            p1.DeclareVersusVictory("¡Gana J1! J2 ha colapsado");
        }

        Assert.Equal(GamePhase.GameOver, p2.Phase);
        Assert.Equal(GamePhase.Victory, p1.Phase);
        Assert.True(p1.GetSummary().IsVictory);
        Assert.False(p2.GetSummary().IsVictory);
    }
}
