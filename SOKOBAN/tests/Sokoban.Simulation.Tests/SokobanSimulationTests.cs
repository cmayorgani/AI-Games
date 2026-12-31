using Sokoban.Simulation;

namespace Sokoban.Simulation.Tests;

public class SokobanSimulationTests
{
    [Fact]
    public void All100Levels_AreStructurallyValid_Unique_AndSolvedByVerifiedSolution()
    {
        Assert.Equal(100, LevelCatalog.All.Count);

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var layouts = new HashSet<string>(StringComparer.Ordinal);
        foreach (var level in LevelCatalog.All)
        {
            Assert.True(ids.Add(level.Id), $"Duplicate level id: {level.Id}");
            string layoutKey = string.Join("\n", level.AsciiLines);
            Assert.True(layouts.Add(layoutKey), $"Duplicate level layout at level {level.Number} ({level.Id}).");
            var board = SokobanBoard.Parse(level.AsciiLines);
            Assert.True(board.IsStructurallyClosed(), $"Level {level.Number} ({level.Id}) is not enclosed by walls.");
            Assert.True(board.Boxes.Count >= 1, $"Level {level.Number} has no boxes.");
            Assert.Equal(board.Boxes.Count, board.Goals.Count);
            Assert.False(board.IsSolved, $"Level {level.Number} must not start solved.");

            var session = new SokobanSession(new[] { level });
            bool solved = session.ReplaySolution(level.VerifiedSolution);
            Assert.True(solved, $"Level {level.Number} ({level.Id}) failed VerifiedSolution '{level.VerifiedSolution}'.");
            Assert.True(session.Moves <= level.ParMoves, $"Level {level.Number}: moves {session.Moves} > ParMoves {level.ParMoves}.");
            Assert.True(session.Pushes <= level.ParPushes, $"Level {level.Number}: pushes {session.Pushes} > ParPushes {level.ParPushes}.");
        }
    }

    [Fact]
    public void MovementAndWallCollision_WorkInAllFourDirections()
    {
        var level = new LevelDefinition(1, "t1", "Test", ChapterId.AlmacenBasico, 1, new[]
        {
            "#####",
            "#   #",
            "# @ #",
            "#   #",
            "#####"
        }, 10, 1, "");

        var session = new SokobanSession(new[] { level });
        Assert.True(session.TryMove(Direction.Up).Moved);
        Assert.Equal(new GridPos(2, 1), session.Board.Player);
        Assert.False(session.TryMove(Direction.Up).Moved);
        Assert.Equal(new GridPos(2, 1), session.Board.Player);

        Assert.True(session.TryMove(Direction.Right).Moved);
        Assert.Equal(new GridPos(3, 1), session.Board.Player);
        Assert.False(session.TryMove(Direction.Right).Moved);

        Assert.True(session.TryMove(Direction.Down).Moved);
        Assert.True(session.TryMove(Direction.Left).Moved);
        Assert.Equal(new GridPos(2, 2), session.Board.Player);
        Assert.Equal(4, session.Moves);
        Assert.Equal(0, session.Pushes);
    }

    [Fact]
    public void PushingSingleBoxWorks_AndDoubleBoxPushIsBlocked()
    {
        var level = new LevelDefinition(1, "t2", "Test", ChapterId.AlmacenBasico, 1, new[]
        {
            "#######",
            "# @$$.#",
            "#  .  #",
            "#######"
        }, 10, 2, "");

        var session = new SokobanSession(new[] { level });
        var blocked = session.TryMove(Direction.Right);
        Assert.False(blocked.Moved);
        Assert.True(blocked.Blocked);
        Assert.Equal(0, session.Moves);
        Assert.Equal(0, session.Pushes);
    }

    [Fact]
    public void MovesAndPushesCountIndependently()
    {
        var session = new SokobanSession();
        session.LoadLevel(0); // "# @$ .#"
        session.TryMove(Direction.Up);    // walk
        session.TryMove(Direction.Down);  // walk
        session.TryMove(Direction.Right); // push
        Assert.Equal(3, session.Moves);
        Assert.Equal(1, session.Pushes);
    }

    [Fact]
    public void UndoAndRedo_RestoreExactState_AndNewMoveClearsRedo()
    {
        var session = new SokobanSession();
        session.LoadLevel(0);
        var startPlayer = session.Board.Player;
        var startBoxes = session.Board.SnapshotBoxes();

        session.TryMove(Direction.Right); // push 1
        var afterPush1 = session.Board.Player;
        Assert.True(session.CanUndo);
        Assert.False(session.CanRedo);

        Assert.True(session.TryUndo());
        Assert.Equal(startPlayer, session.Board.Player);
        Assert.Equal(startBoxes, session.Board.SnapshotBoxes());
        Assert.Equal(0, session.Moves);
        Assert.Equal(0, session.Pushes);
        Assert.True(session.CanRedo);

        Assert.True(session.TryRedo());
        Assert.Equal(afterPush1, session.Board.Player);
        Assert.Equal(1, session.Moves);
        Assert.Equal(1, session.Pushes);

        Assert.True(session.TryUndo());
        session.TryMove(Direction.Up); // branch clears redo
        Assert.False(session.CanRedo);
    }

    [Fact]
    public void RestartLevel_CanBeUndoneWithUndo()
    {
        var session = new SokobanSession();
        session.LoadLevel(0);
        session.TryMove(Direction.Right);
        var beforeRestartPos = session.Board.Player;

        session.RestartLevel();
        Assert.Equal(0, session.Moves);
        Assert.Equal(0, session.Pushes);

        Assert.True(session.TryUndo());
        Assert.Equal(beforeRestartPos, session.Board.Player);
        Assert.Equal(1, session.Moves);
        Assert.Equal(1, session.Pushes);
    }

    [Fact]
    public void DeadlockAnalyzer_DetectsStaticCornersAndDeadWallRows()
    {
        var board = SokobanBoard.Parse(new[]
        {
            "######",
            "#@   #",
            "# $  #",
            "#  . #",
            "######"
        });

        var staticDead = DeadlockAnalyzer.ComputeStaticDeadlockSquares(board);
        Assert.Contains(new GridPos(1, 1), staticDead); // top-left corner
        Assert.Contains(new GridPos(4, 1), staticDead); // top-right corner
        Assert.Contains(new GridPos(1, 4 - 1), staticDead); // bottom-left corner
        Assert.DoesNotContain(new GridPos(3, 3), staticDead); // goal
        Assert.DoesNotContain(new GridPos(2, 2), staticDead); // interior
    }

    [Fact]
    public void DeadlockAnalyzer_DoesNotFlagCornerThatContainsGoal()
    {
        var board = SokobanBoard.Parse(new[]
        {
            "#####",
            "#.  #",
            "# $@#",
            "#   #",
            "#####"
        });

        var staticDead = DeadlockAnalyzer.ComputeStaticDeadlockSquares(board);
        Assert.DoesNotContain(new GridPos(1, 1), staticDead);
        Assert.Contains(new GridPos(3, 1), staticDead);
    }

    [Fact]
    public void DeadlockAnalyzer_DetectsDynamicFreeze_TwoByTwoBoxes()
    {
        var board = SokobanBoard.Parse(new[]
        {
            "#######",
            "#     #",
            "# $$  #",
            "# $$ .#",
            "# @ . #",
            "#  .. #",
            "#######"
        });

        var staticDead = DeadlockAnalyzer.ComputeStaticDeadlockSquares(board);
        var active = DeadlockAnalyzer.AnalyzeBoard(board, staticDead);
        Assert.True(active.Count >= 4);
        Assert.All(active, d => Assert.Equal(DeadlockKind.DynamicFreeze, d.Kind));
    }

    [Fact]
    public void DeadlockAnalyzer_DetectsPairFrozenAgainstWallWithoutGoals()
    {
        var board = SokobanBoard.Parse(new[]
        {
            "#######",
            "# $$  #",
            "#   @ #",
            "# . . #",
            "#     #",
            "#######"
        });

        var staticDead = DeadlockAnalyzer.ComputeStaticDeadlockSquares(board);
        var active = DeadlockAnalyzer.AnalyzeBoard(board, staticDead);
        Assert.Equal(2, active.Count);
    }

    [Fact]
    public void UndoToLastSafeState_RevertsDeadlock()
    {
        var level = new LevelDefinition(1, "dead1", "Deadlock", ChapterId.AlmacenBasico, 1, new[]
        {
            "######",
            "#    #",
            "# @$ #",
            "#  . #",
            "######"
        }, 10, 4, "");

        var session = new SokobanSession(new[] { level });
        // Push box into right wall (non-goal wall row!)
        session.TryMove(Direction.Right);
        Assert.NotEmpty(session.ActiveDeadlocks);

        int undone = session.UndoToLastSafeState();
        Assert.Equal(1, undone);
        Assert.Empty(session.ActiveDeadlocks);
    }

    [Fact]
    public void Pathfinder_FindsShortestRouteAroundObstacles_AndNullIfBlocked()
    {
        var board = SokobanBoard.Parse(new[]
        {
            "#######",
            "#@ #  #",
            "#  #  #",
            "#  $  #",
            "#     #",
            "#  # .#",
            "#######"
        });

        var path = Pathfinder.FindPlayerPath(board, new GridPos(5, 1));
        Assert.NotNull(path);
        Assert.True(path!.Count > 0);

        // Verify walking the returned path reaches (5,1)
        var cur = board.Player;
        foreach (var d in path)
        {
            cur = cur.Move(d);
            Assert.True(board.IsWalkableBase(cur) && !board.HasBox(cur));
        }
        Assert.Equal(new GridPos(5, 1), cur);

        Assert.Null(Pathfinder.FindPlayerPath(board, new GridPos(3, 3))); // box tile
        Assert.Null(Pathfinder.FindPlayerPath(board, new GridPos(0, 0))); // wall
    }

    [Fact]
    public void ComputeClickAction_PushesAdjacentBoxOrWalksToFloor()
    {
        var session = new SokobanSession();
        session.LoadLevel(0); // player (2,2), box (3,2), goal (5,2)

        var push = session.ComputeClickAction(new GridPos(3, 2));
        Assert.NotNull(push);
        Assert.Single(push!);
        Assert.Equal(Direction.Right, push![0]);

        var walk = session.ComputeClickAction(new GridPos(1, 1));
        Assert.NotNull(walk);
        Assert.Equal(2, walk!.Count);
    }

    [Fact]
    public void StarRating_FollowsParPushesAndParMoves()
    {
        var level = new LevelDefinition(1, "star", "Stars", ChapterId.AlmacenBasico, 1, new[]
        {
            "#####",
            "#@$.#",
            "#####"
        }, ParMoves: 10, ParPushes: 2, VerifiedSolution: "R");

        Assert.Equal(3, SokobanSession.ComputeStarsFor(level, moves: 12, pushes: 2));
        Assert.Equal(2, SokobanSession.ComputeStarsFor(level, moves: 10, pushes: 3));
        Assert.Equal(1, SokobanSession.ComputeStarsFor(level, moves: 15, pushes: 4));
    }

    [Fact]
    public void GetNextHintDirection_GuidesPlayerOnVerifiedSolution()
    {
        var session = new SokobanSession();
        session.LoadLevel(0); // sol = RR
        Assert.Equal(Direction.Right, session.GetNextHintDirection());
        session.TryMove(Direction.Right);
        Assert.Equal(Direction.Right, session.GetNextHintDirection());
        session.TryMove(Direction.Right);
        Assert.True(session.IsSolved);
        Assert.Null(session.GetNextHintDirection());
    }

    [Fact]
    public void ProgressAndBestRecords_AreTrackedPerLevel()
    {
        var session = new SokobanSession();
        session.LoadLevel(0);
        session.ReplaySolution(LevelCatalog.All[0].VerifiedSolution);
        var p = session.GetProgress("soko-001");
        Assert.True(p.Completed);
        Assert.Equal(3, p.BestStars);
        Assert.Equal(2, p.BestPushes);
        Assert.Equal(3, session.TotalStarsEarned());
    }

    [Fact]
    public void FourChapters_HaveTwentyFiveLevelsEach()
    {
        foreach (ChapterId chapter in Enum.GetValues<ChapterId>())
        {
            Assert.Equal(25, LevelCatalog.All.Count(l => l.Chapter == chapter));
        }
    }

    [Fact]
    public void BoardParse_RejectsMapWithoutPlayer()
    {
        Assert.Throws<FormatException>(() => SokobanBoard.Parse(new[]
        {
            "#####",
            "# $.#",
            "#####"
        }));
    }
}
