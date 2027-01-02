namespace PacMan.Simulation.Tests;

public class PacManSessionTests
{
    [Fact]
    public void GlobalModeSwitchReversesNonFrightenedGhosts()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 42);
        session.StartPlaying();

        var blinky = session.GetGhost(GhostId.Blinky);
        blinky.Mode = GhostMode.Scatter;
        blinky.Dir = Direction.Left;

        var pinky = session.GetGhost(GhostId.Pinky);
        pinky.Mode = GhostMode.Frightened;
        pinky.Dir = Direction.Up;

        session.ForceGlobalModeSwitch(GlobalGhostMode.Chase);

        Assert.Equal(GlobalGhostMode.Chase, session.GlobalMode);
        Assert.Equal(GhostMode.Chase, blinky.Mode);
        Assert.Equal(Direction.Right, blinky.Dir);

        // Los fantasmas asustados no cambian de modo ni son forzados por Scatter↔Chase.
        Assert.Equal(GhostMode.Frightened, pinky.Mode);
        Assert.Equal(Direction.Up, pinky.Dir);
    }

    [Fact]
    public void EnergizerTriggersFrightenedAndEatingComboScores200To1600()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 100);
        session.StartPlaying();

        var energizerPos = new GridPos(1, 3);
        Assert.Equal(TileKind.Energizer, session.Maze.GetTile(energizerPos.Col, energizerPos.Row));

        var consumed = session.ForceConsumeAt(energizerPos);
        Assert.Equal(TileKind.Energizer, consumed);
        Assert.Equal(PacManSession.EnergizerPoints, session.Score);
        Assert.True(session.IsFrightenedActive);

        foreach (var ghost in session.Ghosts)
        {
            ghost.Mode = GhostMode.Frightened;
        }

        Assert.Equal(200, session.EatGhost(session.Ghosts[0]));
        Assert.Equal(400, session.EatGhost(session.Ghosts[1]));
        Assert.Equal(800, session.EatGhost(session.Ghosts[2]));
        Assert.Equal(1600, session.EatGhost(session.Ghosts[3]));

        Assert.Equal(50 + 200 + 400 + 800 + 1600, session.Score);
        Assert.All(session.Ghosts, g => Assert.Equal(GhostMode.Eaten, g.Mode));
    }

    [Fact]
    public void EatenGhostNavigatesBackToGhostDoorAndRespawns()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 7);
        session.StartPlaying();

        var blinky = session.GetGhost(GhostId.Blinky);
        blinky.Mode = GhostMode.Eaten;
        blinky.Pos = new GridPos(14, 11);
        blinky.VisualX = 14;
        blinky.VisualY = 11;
        blinky.Dir = Direction.Left;

        // El objetivo del fantasma comido es la puerta de la casa.
        Assert.Equal(session.Maze.Definition.GhostDoorTile, session.GetGhostTargetTile(GhostId.Blinky));

        // Colocar al jugador lejos para evitar colisiones mientras simulamos.
        session.Player.Pos = new GridPos(1, 28);
        session.Player.VisualX = 1;
        session.Player.VisualY = 28;
        session.Player.Dir = Direction.Right;

        bool reachedHouseOrExited = false;
        for (int i = 0; i < 200; i++)
        {
            session.Step(0.02);
            if (blinky.Mode is GhostMode.ExitingHouse or GhostMode.Scatter or GhostMode.Chase)
            {
                reachedHouseOrExited = true;
                break;
            }
        }

        Assert.True(reachedHouseOrExited, "El fantasma comido debe regresar a la puerta y revivir.");
    }

    [Fact]
    public void TunnelSlowsGhostsDownComparedToNormalCorridor()
    {
        var sNormal = new PacManSession(MazeCatalog.Classic, seed: 1);
        sNormal.StartPlaying();
        var gNormal = sNormal.GetGhost(GhostId.Blinky);
        gNormal.Mode = GhostMode.Scatter;
        gNormal.Pos = new GridPos(12, 5);
        gNormal.VisualX = 12;
        gNormal.VisualY = 5;
        gNormal.Dir = Direction.Left;
        sNormal.Player.Pos = new GridPos(1, 28);
        sNormal.Player.VisualX = 1;
        sNormal.Player.VisualY = 28;

        var sTunnel = new PacManSession(MazeCatalog.Classic, seed: 1);
        sTunnel.StartPlaying();
        var gTunnel = sTunnel.GetGhost(GhostId.Blinky);
        gTunnel.Mode = GhostMode.Scatter;
        gTunnel.Pos = new GridPos(3, 14);
        gTunnel.VisualX = 3;
        gTunnel.VisualY = 14;
        gTunnel.Dir = Direction.Left;
        sTunnel.Player.Pos = new GridPos(1, 28);
        sTunnel.Player.VisualX = 1;
        sTunnel.Player.VisualY = 28;

        Assert.True(sTunnel.Maze.Definition.IsTunnel(3, 14));

        for (int i = 0; i < 15; i++)
        {
            sNormal.Step(0.02);
            sTunnel.Step(0.02);
        }

        double distNormal = Math.Abs(12 - gNormal.VisualX) + Math.Abs(5 - gNormal.VisualY);
        double distTunnel = Math.Abs(3 - gTunnel.VisualX) + Math.Abs(14 - gTunnel.VisualY);

        Assert.True(distNormal > 1.5, $"Normal ghost should move noticeably, got {distNormal:F2}");
        Assert.True(distTunnel < distNormal * 0.7,
            $"Tunnel ghost should be slower: tunnel={distTunnel:F2} vs normal={distNormal:F2}");
    }

    [Fact]
    public void HorizontalTunnelWrapAroundWorksForPlayerAndGhost()
    {
        // Usar Doble Túnel (filas 7 y 14) para probar ambos cruces simultáneamente sin colisionar entre sí.
        var session = new PacManSession(MazeCatalog.DoubleTunnel, seed: 3);
        session.StartPlaying();

        session.Player.Pos = new GridPos(0, 7);
        session.Player.VisualX = 0;
        session.Player.VisualY = 7;
        session.Player.Dir = Direction.Left;
        session.Player.BufferedDir = null;

        var blinky = session.GetGhost(GhostId.Blinky);
        blinky.Pos = new GridPos(27, 14);
        blinky.VisualX = 27;
        blinky.VisualY = 14;
        blinky.Dir = Direction.Right;
        blinky.Mode = GhostMode.Scatter;

        for (int i = 0; i < 25; i++)
        {
            session.Step(0.02);
        }

        Assert.True(session.Player.Pos.Col >= 20, $"Player should wrap to right side, got {session.Player.Pos}");
        Assert.True(blinky.Pos.Col <= 10, $"Ghost should wrap to left side, got {blinky.Pos}");
    }

    [Fact]
    public void InputBufferingExecutesQueuedPerpendicularTurnAtIntersection()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 12);
        session.StartPlaying();

        // En (7, 5) no se puede subir (6, 4 es muro? En classic fila 5: '#...#', fila 4: '#.####').
        // En (6, 5) se puede subir a (6, 4). Iniciamos en (8, 5) yendo izquierda con buffered Up.
        session.Player.Pos = new GridPos(8, 5);
        session.Player.VisualX = 8;
        session.Player.VisualY = 5;
        session.Player.Dir = Direction.Left;
        session.SetDesiredDirection(Direction.Up);

        for (int i = 0; i < 30; i++)
        {
            session.Step(0.02);
        }

        Assert.Equal(Direction.Up, session.Player.Dir);
        Assert.True(session.Player.Pos.Row < 5, $"Expected player to turn Up at col 6, got {session.Player.Pos}");
    }

    [Fact]
    public void BonusFruitSpawnsAtSeventyDotsAndAwardsPoints()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 15);
        session.StartPlaying();

        int eaten = 0;
        for (int r = 0; r < session.Maze.Definition.Height && eaten < 70; r++)
        {
            for (int c = 0; c < session.Maze.Definition.Width && eaten < 70; c++)
            {
                if (session.Maze.GetTile(c, r) == TileKind.Dot)
                {
                    session.ForceConsumeAt(new GridPos(c, r));
                    eaten++;
                }
            }
        }

        Assert.NotNull(session.ActiveFruit);
        int scoreBefore = session.Score;
        int fruitPoints = session.ActiveFruit!.Points;

        session.Player.Pos = session.ActiveFruit.Position;
        session.Player.VisualX = session.ActiveFruit.Position.Col;
        session.Player.VisualY = session.ActiveFruit.Position.Row;
        session.Step(0.01);

        Assert.Null(session.ActiveFruit);
        Assert.Equal(scoreBefore + fruitPoints, session.Score);
        Assert.Equal(1, session.FruitsEatenTotal);
    }

    [Fact]
    public void ClearingAllPelletsAdvancesToNextLevel()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 19);
        session.StartPlaying();

        for (int r = 0; r < session.Maze.Definition.Height; r++)
        {
            for (int c = 0; c < session.Maze.Definition.Width; c++)
            {
                var tile = session.Maze.GetTile(c, r);
                if (tile is TileKind.Dot or TileKind.Energizer)
                {
                    session.Maze.ConsumePellet(new GridPos(c, r));
                }
            }
        }

        Assert.Equal(0, session.Maze.RemainingPellets);
        session.Step(0.02);
        Assert.Equal(SessionPhase.LevelCleared, session.Phase);

        for (int i = 0; i < 60; i++)
        {
            session.Step(0.05);
        }

        Assert.Equal(2, session.Level);
        Assert.Equal(session.Maze.Definition.TotalPellets, session.Maze.RemainingPellets);
    }

    [Fact]
    public void ExtraLifeAwardedOnceAtTenThousandPoints()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 22);
        session.StartPlaying();

        Assert.Equal(3, session.Lives);

        // Forzar fantasmas comidos para superar 10,000 puntos rápidamente.
        for (int i = 0; i < 7; i++)
        {
            session.ForceConsumeAt(new GridPos(1, 3));
            session.FrightenedTimeRemaining.Equals(0);
            foreach (var g in session.Ghosts)
            {
                g.Mode = GhostMode.Frightened;
                session.EatGhost(g);
            }
            // Reiniciar combo manualmente con un energizer ficticio
            session.Maze.Reset();
        }

        Assert.True(session.Score >= PacManSession.ExtraLifeScoreThreshold);
        Assert.Equal(4, session.Lives);
    }

    [Fact]
    public void CruiseElroyActivatesWhenRemainingPelletsDropBelowThreshold()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 55);
        session.StartPlaying();

        var blinky = session.GetGhost(GhostId.Blinky);
        Assert.False(blinky.IsCruiseElroy);

        int toLeave = session.CruiseElroyStage1Threshold - 1;
        int total = session.Maze.RemainingPellets;
        int removed = 0;

        for (int r = 0; r < session.Maze.Definition.Height && removed < total - toLeave; r++)
        {
            for (int c = 0; c < session.Maze.Definition.Width && removed < total - toLeave; c++)
            {
                if (session.Maze.ConsumePellet(new GridPos(c, r)) != TileKind.Floor)
                {
                    removed++;
                }
            }
        }

        session.Step(0.02);
        Assert.True(blinky.IsCruiseElroy);
        Assert.True(blinky.CruiseElroyStage >= 1);
    }

    [Fact]
    public void SameSeedProducesDeterministicSimulationAndGameOverSummary()
    {
        var a = new PacManSession(MazeCatalog.Classic, seed: 777);
        var b = new PacManSession(MazeCatalog.Classic, seed: 777);
        a.StartPlaying();
        b.StartPlaying();

        a.SetDesiredDirection(Direction.Right);
        b.SetDesiredDirection(Direction.Right);

        for (int i = 0; i < 120; i++)
        {
            a.Step(0.02);
            b.Step(0.02);
        }

        Assert.Equal(a.Score, b.Score);
        Assert.Equal(a.Player.Pos, b.Player.Pos);
        Assert.Equal(a.GetGhost(GhostId.Blinky).Pos, b.GetGhost(GhostId.Blinky).Pos);

        // Verificar resumen al perder todas las vidas
        for (int life = 0; life < 3; life++)
        {
            a.StartPlaying();
            var blinky = a.GetGhost(GhostId.Blinky);
            blinky.Mode = GhostMode.Chase;
            blinky.Pos = a.Player.Pos;
            blinky.VisualX = a.Player.VisualX;
            blinky.VisualY = a.Player.VisualY;
            a.Step(0.02); // Dispara Dying

            for (int t = 0; t < 40; t++)
            {
                a.Step(0.05);
            }
        }

        Assert.Equal(SessionPhase.GameOver, a.Phase);
        Assert.NotNull(a.LastSummary);
        Assert.Equal(0, a.LastSummary!.LivesRemaining);
        Assert.Equal(777, a.LastSummary.Seed);
        Assert.Equal("classic", a.LastSummary.MazeId);
    }

    [Fact]
    public void DesiredDirectionDuringReadyImmediatelyStartsAndEatsDots()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 1980);
        Assert.Equal(SessionPhase.Ready, session.Phase);
        var startPos = session.Player.Pos;

        session.SetDesiredDirection(Direction.Right);
        Assert.Equal(SessionPhase.Playing, session.Phase);
        Assert.Equal(Direction.Right, session.Player.Dir);
        Assert.Null(session.Player.BufferedDir);

        for (int i = 0; i < 30; i++)
        {
            session.Step(0.02);
        }

        Assert.True(session.Player.Pos.Col > startPos.Col, $"Expected player to move right from {startPos}, got {session.Player.Pos}");
        Assert.True(session.Score > 0, $"Expected score > 0 after moving right, got {session.Score}");
    }

    [Fact]
    public void OppositeDirectionReversesImmediatelyAndClearsBuffer()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 1980);
        session.StartPlaying();
        session.Player.Dir = Direction.Left;
        session.Player.BufferedDir = Direction.Up;

        session.SetDesiredDirection(Direction.Right);

        Assert.Equal(Direction.Right, session.Player.Dir);
        Assert.Null(session.Player.BufferedDir);
    }

    [Fact]
    public void TurboMode_Applies125xSpeedMultiplierDuringPlaying()
    {
        var normal = new PacManSession(MazeCatalog.Classic, seed: 2027);
        var turbo = new PacManSession(MazeCatalog.Classic, seed: 2027);
        turbo.SetTurboMode(true);

        normal.StartPlaying();
        turbo.StartPlaying();
        normal.SetDesiredDirection(Direction.Right);
        turbo.SetDesiredDirection(Direction.Right);

        for (int i = 0; i < 20; i++)
        {
            normal.Step(0.02);
            turbo.Step(0.02);
        }

        Assert.False(normal.TurboMode);
        Assert.True(turbo.TurboMode);
        Assert.Equal(normal.ElapsedSeconds * PacManSession.TurboSpeedMultiplier, turbo.ElapsedSeconds, precision: 6);
        Assert.True(turbo.Player.VisualX > normal.Player.VisualX,
            $"Turbo Pac-Man should advance further: turbo={turbo.Player.VisualX:F3} vs normal={normal.Player.VisualX:F3}");
    }

    [Fact]
    public void GhostPhaseInfo_ReportsScatterChaseAndFrightenedWithRemainingTime()
    {
        var session = new PacManSession(MazeCatalog.Classic, seed: 2027);
        session.StartPlaying();

        var (initialLabel, initialRemaining) = session.GetGhostPhaseInfo();
        Assert.Equal("SCATTER", initialLabel);
        Assert.InRange(initialRemaining, 6.9, 7.1);

        session.ForceGlobalModeSwitch(GlobalGhostMode.Chase);
        var (chaseLabel, _) = session.GetGhostPhaseInfo();
        Assert.Equal("CHASE", chaseLabel);

        session.ForceConsumeAt(new GridPos(1, 3));
        var (frightLabel, frightRemaining) = session.GetGhostPhaseInfo();
        Assert.Equal("FRIGHTENED", frightLabel);
        Assert.True(frightRemaining > 0.0);

        session.Step(0.05);
        var (_, frightAfter) = session.GetGhostPhaseInfo();
        Assert.True(frightAfter < frightRemaining);
    }
}
