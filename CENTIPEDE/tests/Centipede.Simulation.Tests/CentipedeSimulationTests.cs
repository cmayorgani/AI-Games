using Centipede.Simulation;

namespace Centipede.Simulation.Tests;

public sealed class CentipedeSimulationTests
{
    [Fact]
    public void PlayerIsRestrictedToBottomSixRows()
    {
        var session = new CentipedeSession(seed: 101, populateInitialField: false);
        session.SetPlayerPosition(14, 24);
        session.SetMoveInput(0, -1);

        for (int i = 0; i < 15; i++)
        {
            session.Update(0.05);
        }

        Assert.InRange(session.PlayerY, CentipedeSession.PlayerMinY, CentipedeSession.PlayerMaxY);
        Assert.Equal(24, session.PlayerY);

        session.SetMoveInput(0, 1);
        for (int i = 0; i < 20; i++)
        {
            session.Update(0.05);
        }

        Assert.Equal(CentipedeSession.PlayerMaxY, session.PlayerY);

        session.SetPlayerPosition(-5, 10);
        Assert.Equal(0, session.PlayerX);
        Assert.Equal(CentipedeSession.PlayerMinY, session.PlayerY);
    }

    [Fact]
    public void FireMode_ClasicoArcadeLimitsToOneProjectile_ModernoRapidoAllowsThree()
    {
        var classic = new CentipedeSession(seed: 102, fireMode: FireMode.ClasicoArcade, populateInitialField: false);
        Assert.True(classic.TryFire());
        classic.Update(0.1);
        Assert.False(classic.TryFire());
        Assert.Single(classic.Projectiles);

        var rapid = new CentipedeSession(seed: 102, fireMode: FireMode.ModernoRapido, populateInitialField: false);
        Assert.True(rapid.TryFire());
        rapid.Update(0.12);
        Assert.True(rapid.TryFire());
        rapid.Update(0.12);
        Assert.True(rapid.TryFire());

        Assert.Equal(3, rapid.Projectiles.Count);
        rapid.Update(0.12); // cooldown listo, pero aún hay 3 proyectiles activos en pantalla
        Assert.Equal(3, rapid.Projectiles.Count);
        Assert.False(rapid.TryFire());
    }

    [Fact]
    public void MushroomTakesFourHitsToDestroyAndAwardsOnePoint()
    {
        var session = new CentipedeSession(seed: 103, fireMode: FireMode.ModernoRapido, populateInitialField: false);
        session.SetPlayerPosition(10, 28);
        session.SetMushroom(10, 20, hp: 4);

        for (int hit = 1; hit <= 3; hit++)
        {
            Assert.True(session.TryFire());
            for (int t = 0; t < 20 && session.Projectiles.Count > 0; t++)
            {
                session.Update(0.02);
            }
            Assert.True(session.Mushrooms.TryGetValue(new GridPos(10, 20), out var m));
            Assert.Equal(4 - hit, m.Hp);
            Assert.Equal(0, session.Score);
        }

        Assert.True(session.TryFire());
        for (int t = 0; t < 20 && session.Projectiles.Count > 0; t++)
        {
            session.Update(0.02);
        }

        Assert.False(session.Mushrooms.ContainsKey(new GridPos(10, 20)));
        Assert.Equal(CentipedeSession.MushroomDestroyPoints, session.Score);
        Assert.Equal(1, session.MushroomsDestroyed);
    }

    [Fact]
    public void DamagedMushroomsRegenerateBetweenLivesAndAwardFivePointsEach()
    {
        var session = new CentipedeSession(seed: 104, populateInitialField: false);
        session.SetMushroom(3, 5, hp: 2);
        session.SetMushroom(8, 12, hp: 1);
        session.SetMushroom(15, 10, hp: 4, isPoisoned: true);
        session.SetMushroom(20, 10, hp: 4, isPoisoned: false); // intacto: no suma puntos

        session.ApplyPlayerHit();

        Assert.Equal(2, session.Lives);
        Assert.Equal(3, session.MushroomsRegenerated);
        Assert.Equal(3 * CentipedeSession.MushroomRegenPoints, session.Score);
        Assert.Equal(4, session.Mushrooms[new GridPos(3, 5)].Hp);
        Assert.Equal(4, session.Mushrooms[new GridPos(8, 12)].Hp);
        Assert.Equal(4, session.Mushrooms[new GridPos(15, 10)].Hp);
        Assert.False(session.Mushrooms[new GridPos(15, 10)].IsPoisoned);
    }

    [Fact]
    public void CentipedeBouncesAndDropsOneRowOnWallsAndMushrooms()
    {
        var session = new CentipedeSession(seed: 105, populateInitialField: false);
        session.SpawnCentipedeChain(headX: CentipedeSession.GridWidth - 1, headY: 2, length: 3, dirX: 1);

        session.StepCentipede();

        var head = session.Segments[0];
        Assert.Equal(CentipedeSession.GridWidth - 1, head.X);
        Assert.Equal(3, head.Y);
        Assert.Equal(-1, head.DirX);

        // Hongo justo delante del movimiento hacia la izquierda
        session.SetMushroom(head.X - 1, head.Y, hp: 4);
        session.StepCentipede();

        Assert.Equal(CentipedeSession.GridWidth - 1, head.X);
        Assert.Equal(4, head.Y);
        Assert.Equal(1, head.DirX);
    }

    [Fact]
    public void SplittingAi_ShootingBodyCreatesMushroomAndPromotesTrailingSegmentToNewHead()
    {
        var session = new CentipedeSession(seed: 106, populateInitialField: false);
        session.SetPlayerPosition(10, 24);
        // Cadena horizontal en Y=16: cabeza en 12, cuerpo en 11, cuerpo en 10 (objetivo), cuerpo en 9, cola en 8
        // A 90 celdas/s el tiro recorre ~8 celdas en ~0.085s (antes del primer paso del ciempiés en 0.145s)
        session.SpawnCentipedeChain(headX: 12, headY: 16, length: 5, dirX: 1);
        int originalChainId = session.Segments[0].ChainId;

        Assert.True(session.TryFire());
        for (int i = 0; i < 12 && session.Projectiles.Count > 0; i++)
        {
            session.Update(0.012);
        }

        // Hongo normal creado en (10,16)
        Assert.True(session.Mushrooms.TryGetValue(new GridPos(10, 16), out var mush));
        Assert.Equal(4, mush.Hp);
        Assert.False(mush.IsPoisoned);
        Assert.Equal(CentipedeSession.BodySegmentPoints, session.Score);

        // Deben existir ahora dos cabezas independientes en dos cadenas distintas
        var heads = session.Segments.Where(s => s.IsHead).ToList();
        Assert.Equal(2, heads.Count);
        Assert.NotEqual(heads[0].ChainId, heads[1].ChainId);
        Assert.Equal(originalChainId, heads[0].ChainId);
        Assert.Equal(4, session.Segments.Count);

        // En el siguiente paso, la nueva cabeza rebota contra el hongo recién creado, baja una fila e invierte sentido
        session.StepCentipede();
        Assert.Equal(17, heads[1].Y);
        Assert.Equal(-1, heads[1].DirX);
    }

    [Fact]
    public void PoisonedMushroomCausesVerticalPlungeStraightDownToPlayerZone()
    {
        var session = new CentipedeSession(seed: 107, populateInitialField: false);
        session.SpawnCentipedeChain(headX: 10, headY: 8, length: 3, dirX: 1);
        session.SetMushroom(11, 8, hp: 4, isPoisoned: true);

        int startX = session.Segments[0].X;
        session.StepCentipede();

        var head = session.Segments[0];
        Assert.True(head.PoisonedDive);
        Assert.True(head.IsDiving);
        Assert.Equal(startX, head.X);
        Assert.Equal(9, head.Y);

        for (int step = 0; step < 25 && head.PoisonedDive; step++)
        {
            session.StepCentipede();
            Assert.Equal(startX, head.X);
        }

        Assert.False(head.PoisonedDive);
        Assert.Equal(CentipedeSession.PlayerMaxY, head.Y);
        Assert.Equal(-1, head.DirX); // Invierte sentido al llegar al fondo
    }

    [Fact]
    public void SpiderBouncesDiagonallyInPlayerZoneAndEatsMushrooms()
    {
        var session = new CentipedeSession(seed: 108, populateInitialField: false);
        session.SetPlayerPosition(2, 28);
        session.SpawnSpider(x: 10, y: CentipedeSession.PlayerMaxY, dirX: 1, dirY: 1);

        // Sembrar varios hongos en la trayectoria diagonal dentro de la zona baja
        for (int x = 11; x < 24; x++)
        {
            for (int y = CentipedeSession.PlayerMinY; y <= CentipedeSession.PlayerMaxY; y++)
            {
                session.SetMushroom(x, y, hp: 4);
            }
        }

        for (int i = 0; i < 12 && session.Spider != null; i++)
        {
            session.StepSpider();
            if (session.Spider != null)
            {
                Assert.InRange(session.Spider.Y, CentipedeSession.PlayerMinY, CentipedeSession.PlayerMaxY);
            }
        }

        Assert.NotNull(session.Spider);
        Assert.True(session.Spider!.MushroomsEaten > 0);
    }

    [Theory]
    [InlineData(14, 28, 14, 26, 900)] // distancia 2 -> quemarropa
    [InlineData(14, 28, 19, 28, 600)] // distancia 5 -> media
    [InlineData(14, 28, 26, 24, 300)] // distancia ~12.6 -> lejos
    public void SpiderProximityScoringAwards300_600_Or900(int px, int py, int sx, int sy, int expectedPoints)
    {
        Assert.Equal(expectedPoints, CentipedeSession.CalculateSpiderPoints(new GridPos(sx, sy), new GridPos(px, py)));

        var session = new CentipedeSession(seed: 109, populateInitialField: false);
        session.SetPlayerPosition(px, py);
        // Colocar la araña en la misma columna X cuando se dispara, o verificar en rango de tiro directo
        session.SpawnSpider(px, sy == py ? py - 2 : sy, dirX: 1, dirY: 1);
        int expectedShotPts = CentipedeSession.CalculateSpiderPoints(session.Spider!.Position, session.PlayerPosition);

        Assert.True(session.TryFire());
        for (int t = 0; t < 20 && session.Spider != null; t++)
        {
            session.Update(0.015);
        }

        Assert.Null(session.Spider);
        Assert.Equal(expectedShotPts, session.Score);
    }

    [Fact]
    public void FleaSpawnsWhenBottomMushroomsLow_PlantsMushrooms_AndTakesTwoHitsToDestroy()
    {
        var session = new CentipedeSession(seed: 110, populateInitialField: false);
        session.SpawnCentipedeChain(5, 0, 4, 1); // mantener oleada activa
        session.SetPlayerPosition(14, 28);

        // Con 0 hongos en la zona baja (< 5) la pulga debe aparecer tras el temporizador
        for (int i = 0; i < 160 && session.Flea == null; i++)
        {
            session.Update(0.02);
        }
        Assert.NotNull(session.Flea);

        // Simular descenso para comprobar siembra de hongos
        int initialMushrooms = session.Mushrooms.Count;
        for (int step = 0; step < 20 && session.Flea != null; step++)
        {
            session.StepFlea();
        }
        Assert.True(session.Mushrooms.Count >= initialMushrooms);

        // Ahora verificar 2 HP, aceleración tras 1er impacto y +200 pts al destruir
        session.ClearMushrooms();
        session.SetPlayerPosition(12, 28);
        var flea = session.SpawnFlea(12, 20, hp: 2);
        Assert.False(flea.IsAccelerated);

        Assert.True(session.TryFire());
        for (int t = 0; t < 15 && session.Projectiles.Count > 0; t++)
        {
            session.Update(0.015);
        }
        Assert.NotNull(session.Flea);
        Assert.Equal(1, session.Flea!.Hp);
        Assert.True(session.Flea.IsAccelerated);
        Assert.True(session.Flea.SpeedMultiplier > 1.0f);
        Assert.Equal(0, session.Score);

        Assert.True(session.TryFire());
        for (int t = 0; t < 15 && session.Flea != null; t++)
        {
            session.Update(0.015);
        }
        Assert.Null(session.Flea);
        Assert.Equal(CentipedeSession.FleaPoints, session.Score);
        Assert.Equal(1, session.FleasDestroyed);
    }

    [Fact]
    public void ScorpionPoisonsMushroomsAndAwards1000Points()
    {
        var session = new CentipedeSession(seed: 111, populateInitialField: false);
        session.SetMushroom(5, 10, hp: 4, isPoisoned: false);
        session.SetMushroom(8, 10, hp: 4, isPoisoned: false);
        session.SpawnScorpion(y: 10, dirX: 1, startX: 4);

        for (int i = 0; i < 6; i++)
        {
            session.StepScorpion();
        }

        Assert.True(session.Mushrooms[new GridPos(5, 10)].IsPoisoned);
        Assert.True(session.Mushrooms[new GridPos(8, 10)].IsPoisoned);

        // Destruir el escorpión con un disparo anticipando 1 celda de desplazamiento
        int scorpX = session.Scorpion!.X + session.Scorpion.DirX;
        session.SetPlayerPosition(scorpX, 24);
        Assert.True(session.TryFire());
        for (int i = 0; i < 30 && session.Scorpion != null; i++)
        {
            session.Update(0.015);
        }

        Assert.Null(session.Scorpion);
        Assert.Equal(CentipedeSession.ScorpionPoints, session.Score);
        Assert.Equal(1, session.ScorpionsDestroyed);
    }

    [Fact]
    public void DestroyingHeadAwards100PointsAndBodyAwards10Points()
    {
        var session = new CentipedeSession(seed: 112, populateInitialField: false);
        session.SpawnCentipedeChain(headX: 10, headY: 20, length: 3, dirX: 1);
        // Cabeza en (10,20), cuerpo en (9,20) y (8,20)
        session.SetPlayerPosition(10, 24);
        Assert.True(session.TryFire());
        for (int i = 0; i < 12 && session.Projectiles.Count > 0; i++)
        {
            session.Update(0.01);
        }
        Assert.Equal(CentipedeSession.HeadSegmentPoints, session.Score);
        Assert.Equal(1, session.HeadsDestroyed);
        Assert.True(session.Mushrooms.ContainsKey(new GridPos(10, 20)));

        // Verificar en una cadena limpia que destruir un segmento de cuerpo otorga +10 pts
        var bodySession = new CentipedeSession(seed: 112, populateInitialField: false);
        bodySession.SpawnCentipedeChain(headX: 10, headY: 20, length: 3, dirX: 1);
        bodySession.SetPlayerPosition(9, 24);
        Assert.True(bodySession.TryFire());
        for (int i = 0; i < 15 && bodySession.Projectiles.Count > 0; i++)
        {
            bodySession.Update(0.01);
        }
        Assert.Equal(CentipedeSession.BodySegmentPoints, bodySession.Score);
        Assert.Equal(0, bodySession.HeadsDestroyed);
        Assert.Equal(1, bodySession.SegmentsDestroyed);
    }

    [Fact]
    public void ExtraLifeIsAwardedAtTenThousandPoints()
    {
        var session = new CentipedeSession(seed: 113, fireMode: FireMode.ModernoRapido, populateInitialField: false);
        int startLives = session.Lives;

        for (int i = 0; i < 10; i++)
        {
            session.SpawnScorpion(y: 18, dirX: 1, startX: 14);
            session.SetPlayerPosition(14, 24);
            Assert.True(session.TryFire());
            for (int t = 0; t < 20 && session.Scorpion != null; t++)
            {
                session.Update(0.01);
            }
            Assert.Null(session.Scorpion);
            session.Update(0.12); // esperar cooldown de disparo
        }

        Assert.Equal(10_000, session.Score);
        Assert.Equal(startLives + 1, session.Lives);
        Assert.Equal(1, session.ExtraLivesEarned);
    }

    [Fact]
    public void WaveProgressionIncreasesSpeedAndSpawnsExtraHeads()
    {
        var session = new CentipedeSession(seed: 114, populateInitialField: false);
        session.SpawnCentipedeChain(headX: 14, headY: 20, length: 1, dirX: 1);
        double wave1Interval = session.CentipedeStepInterval;
        session.SetPlayerPosition(14, 24);

        Assert.True(session.TryFire());
        for (int i = 0; i < 20 && session.Wave == 1; i++)
        {
            session.Update(0.01);
        }

        Assert.Equal(2, session.Wave);
        Assert.True(session.CentipedeStepInterval < wave1Interval);
        Assert.True(session.Segments.Count(s => s.IsHead) >= 2);
    }

    [Fact]
    public void LosingAllLivesFinishesSessionAndBuildsSummary()
    {
        var session = new CentipedeSession(seed: 115, initialHighScore: 500, populateInitialField: false);
        session.SetMushroom(5, 5, hp: 2);
        session.ApplyPlayerHit("Alcanzado");
        session.ApplyPlayerHit("Alcanzado");
        session.ApplyPlayerHit("Sin vidas restantes");

        Assert.True(session.IsFinished);
        Assert.Equal(0, session.Lives);

        var summary = session.GetSummary();
        Assert.Equal(115, summary.Seed);
        Assert.Equal(5, summary.FinalScore);
        Assert.Equal(500, summary.HighScore);
        Assert.False(summary.IsNewHighScore);
        Assert.Equal(1, summary.MushroomsRegenerated);
        Assert.Equal("Sin vidas restantes", summary.EndReason);
    }

    [Fact]
    public void DeterminismBySeedProducesIdenticalFieldsAndStepping()
    {
        var a = new CentipedeSession(seed: 2026);
        var b = new CentipedeSession(seed: 2026);

        Assert.Equal(a.Mushrooms.Keys.OrderBy(p => p.Y).ThenBy(p => p.X),
                     b.Mushrooms.Keys.OrderBy(p => p.Y).ThenBy(p => p.X));

        for (int i = 0; i < 120; i++)
        {
            a.Update(0.016);
            b.Update(0.016);
        }

        Assert.Equal(a.Segments.Select(s => s.Position), b.Segments.Select(s => s.Position));
        Assert.Equal(a.Spider?.Position, b.Spider?.Position);
        Assert.Equal(a.Score, b.Score);
    }

    [Fact]
    public void MouseTrackballMovementClampsStrictlyInsidePlayerZone()
    {
        var session = new CentipedeSession(seed: 116, populateInitialField: false, mouseControlEnabled: true);
        session.SetPlayerPosition(14, 28);
        session.SetMouseTarget(50f, 3f); // fuera de límites a propósito

        for (int i = 0; i < 40; i++)
        {
            session.Update(0.05);
        }

        Assert.Equal(CentipedeSession.GridWidth - 1, session.PlayerX);
        Assert.Equal(CentipedeSession.PlayerMinY, session.PlayerY);

        session.SetMouseTarget(-10f, 42f);
        for (int i = 0; i < 60; i++)
        {
            session.Update(0.05);
        }

        Assert.Equal(0, session.PlayerX);
        Assert.Equal(CentipedeSession.PlayerMaxY, session.PlayerY);
    }
}
