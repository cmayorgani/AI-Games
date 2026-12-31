using RobotsWars.Simulation;

namespace RobotsWars.Simulation.Tests;

public sealed class RobotsSimulationTests
{
    [Fact]
    public void ArenaMap_HasLineOfSight_BlocksThroughWallsAndBarriers_AndAllowsClearSightlines()
    {
        var map = new ArenaMap();
        var a = new Vec2(3.5, 8.5);
        var b = new Vec2(10.5, 8.5);

        Assert.True(map.HasLineOfSight(a, b));

        map.SetBarrier(6, 8, maxHp: 3);
        Assert.False(map.HasLineOfSight(a, b));

        // Fuera del perímetro sólido también bloquea
        Assert.False(map.HasLineOfSight(new Vec2(1.5, 1.5), new Vec2(1.5, -1.0)));

        // Al destruir la barrera se restablece la línea de visión
        Assert.False(map.DamageBarrierAt(6, 8, 2));
        Assert.False(map.HasLineOfSight(a, b));
        Assert.True(map.DamageBarrierAt(6, 8, 1));
        Assert.True(map.HasLineOfSight(a, b));
    }

    [Fact]
    public void ArenaMap_DestructibleBarrier_ReducesHpUpdatesCracksAndOpensPath()
    {
        var map = new ArenaMap();
        map.SetBarrier(12, 8, maxHp: 3);
        var barrier = map.GetBarrier(12, 8);
        Assert.NotNull(barrier);
        Assert.Equal(0, barrier!.CrackLevel);
        Assert.False(map.CanOccupy(new Vec2(12.5, 8.5), 0.35));

        Assert.False(map.DamageBarrierAt(12, 8, 1));
        Assert.Equal(2, barrier.Hp);
        Assert.Equal(1, barrier.CrackLevel);

        Assert.False(map.DamageBarrierAt(12, 8, 1));
        Assert.Equal(1, barrier.Hp);
        Assert.Equal(2, barrier.CrackLevel);

        Assert.True(map.DamageBarrierAt(12, 8, 1));
        Assert.True(barrier.Destroyed);
        Assert.Equal(3, barrier.CrackLevel);
        Assert.Equal(CellType.Floor, map.GetCell(12, 8));
        Assert.True(map.CanOccupy(new Vec2(12.5, 8.5), 0.35));
    }

    [Fact]
    public void ArenaMap_DimensionsAndFourWideExits_MatchSpecification()
    {
        var map = new ArenaMap();
        Assert.Equal(25, map.Width);
        Assert.Equal(17, map.Height);

        int northExits = Enumerable.Range(0, map.Width).Count(x => map.IsExitCell(x, 0));
        int southExits = Enumerable.Range(0, map.Width).Count(x => map.IsExitCell(x, map.Height - 1));
        int westExits = Enumerable.Range(0, map.Height).Count(y => map.IsExitCell(0, y));
        int eastExits = Enumerable.Range(0, map.Height).Count(y => map.IsExitCell(map.Width - 1, y));

        Assert.Equal(5, northExits);
        Assert.Equal(5, southExits);
        Assert.Equal(5, westExits);
        Assert.Equal(5, eastExits);
    }

    [Fact]
    public void EnemyModels_AllFiveClasses_HaveDistinctStats()
    {
        var kinds = new[]
        {
            EnemyKind.Scout,
            EnemyKind.Trooper,
            EnemyKind.Heavy,
            EnemyKind.Sniper,
            EnemyKind.EmpDrone
        };

        var enemies = kinds.Select((k, i) => Enemy.Create(i + 1, k, new Vec2(5 + i, 5))).ToList();
        Assert.Equal(5, enemies.Select(e => e.Kind).Distinct().Count());

        var scout = enemies.Single(e => e.Kind == EnemyKind.Scout);
        var heavy = enemies.Single(e => e.Kind == EnemyKind.Heavy);
        var sniper = enemies.Single(e => e.Kind == EnemyKind.Sniper);
        var emp = enemies.Single(e => e.Kind == EnemyKind.EmpDrone);

        Assert.True(scout.Speed > heavy.Speed);
        Assert.True(heavy.MaxHp > scout.MaxHp);
        Assert.True(sniper.ProjectileSpeed > heavy.ProjectileSpeed);
        Assert.Equal(1.2, sniper.TelegraphDuration, precision: 3);
        Assert.NotEqual(emp.ScoreValue, scout.ScoreValue);
    }

    [Fact]
    public void Enemies_DoNotShootThroughWalls()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 42);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();

        // Colocar barrera entre el jugador y el enemigo
        session.Map.SetBarrier(10, 8, maxHp: 5);
        session.Player.Position = new Vec2(6.5, 8.5);
        var trooper = Enemy.Create(99, EnemyKind.Trooper, new Vec2(14.5, 8.5), initialCooldownOffset: -1.1);
        trooper.FireCooldown = 0.0;
        session.SpawnEnemyForTest(trooper);

        for (int i = 0; i < 10; i++)
        {
            session.Step(0.04);
        }

        Assert.Empty(session.Bullets.Where(b => !b.FromPlayer));
    }

    [Fact]
    public void SectorBoss_SpawnsEveryFifthRoom_WithTurretsAndHighHp()
    {
        var session = new RobotsSession(CombatRulesMode.ClasicoArcade, PaceMode.Normal, seed: 101);
        session.ResetRun(startImmediately: true);

        // Avanzar 4 veces por la salida este para llegar a la sala 5
        for (int step = 0; step < 4; step++)
        {
            session.Player.Position = new Vec2(ArenaMap.GridWidth - 0.5, ArenaMap.GridHeight / 2.0);
            session.Step(0.04);
        }

        Assert.Equal(5, session.RoomNumber);
        Assert.True(session.IsBossRoom);
        var boss = session.Enemies.FirstOrDefault(e => e.Kind == EnemyKind.SectorBoss);
        Assert.NotNull(boss);
        Assert.True(boss!.IsBoss);
        Assert.True(boss.MaxHp >= 15);
        Assert.True(boss.TurretsActive);
    }

    [Fact]
    public void Sniper_TelegraphsFor1Point2Seconds_BeforeFiring()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 7);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();

        // Garantizar línea de visión limpia entre ambos
        for (int x = 4; x <= 20; x++)
        {
            session.Map.DamageBarrierAt(x, 8, 99);
        }

        session.Player.Position = new Vec2(5.5, 8.5);
        var sniper = Enemy.Create(500, EnemyKind.Sniper, new Vec2(16.5, 8.5));
        sniper.FireCooldown = 0.0;
        session.SpawnEnemyForTest(sniper);

        // Primer paso: inicia telegraph de 1.2 s sin disparar aún
        session.Step(0.05);
        Assert.True(sniper.IsTelegraphing);
        Assert.InRange(sniper.TelegraphTimer, 1.1, 1.21);
        Assert.Empty(session.Bullets.Where(b => !b.FromPlayer));

        // Avanzar ~0.8 s: sigue en telegraph
        for (int i = 0; i < 16; i++)
        {
            session.Step(0.05);
        }
        Assert.True(sniper.IsTelegraphing);
        Assert.Empty(session.Bullets.Where(b => !b.FromPlayer));

        // Avanzar ~0.5 s más: completa 1.2 s y dispara
        for (int i = 0; i < 12; i++)
        {
            session.Step(0.05);
        }
        Assert.False(sniper.IsTelegraphing);
        Assert.NotEmpty(session.Bullets.Where(b => !b.FromPlayer));
    }

    [Fact]
    public void EmpDrone_Death_StunsNearbyEnemies()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 9);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();

        for (int x = 10; x <= 18; x++)
        {
            session.Map.DamageBarrierAt(x, 8, 99);
        }

        session.Player.Position = new Vec2(10.5, 8.5);
        session.Player.InvulnerableTimer = 5.0;
        var drone = Enemy.Create(10, EnemyKind.EmpDrone, new Vec2(12.2, 8.5));
        var nearby = Enemy.Create(11, EnemyKind.Trooper, new Vec2(14.5, 8.5));
        var far = Enemy.Create(12, EnemyKind.Heavy, new Vec2(22.0, 2.5));
        session.SpawnEnemyForTest(drone);
        session.SpawnEnemyForTest(nearby);
        session.SpawnEnemyForTest(far);

        session.SetFireInput(new Vec2(1, 0));
        for (int i = 0; i < 12; i++)
        {
            session.Step(0.04);
        }

        Assert.DoesNotContain(session.Enemies, e => e.Id == drone.Id);
        Assert.True(nearby.IsStunned);
        Assert.False(far.IsStunned);
    }

    [Fact]
    public void TacticoMode_ShieldAbsorbsHitAndRecharges_HullIsThree_AndDashHasCooldown()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 11);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();

        Assert.Equal(3, session.Player.MaxHullHp);
        Assert.Equal(3, session.Player.HullHp);
        Assert.True(session.Player.ShieldActive);

        // Dash consume cooldown
        Assert.True(session.TriggerDash());
        Assert.True(session.Player.IsDashing);
        Assert.True(session.Player.DashCooldown > 0);
        Assert.False(session.TriggerDash());

        // Avanzar hasta que termine el dash y la invulnerabilidad
        for (int i = 0; i < 30; i++)
        {
            session.Step(0.04);
        }
        session.Player.InvulnerableTimer = 0;

        // Colocar proyectil enemigo sobre el jugador para romper escudo
        var enemy = Enemy.Create(77, EnemyKind.Scout, new Vec2(session.Player.Position.X + 0.2, session.Player.Position.Y));
        session.SpawnEnemyForTest(enemy);
        session.Step(0.04);

        Assert.False(session.Player.ShieldActive);
        Assert.Equal(3, session.Player.HullHp);
        Assert.Equal(1, session.ShieldBlocks);

        // Alejar al enemigo y esperar recarga del escudo
        session.ClearEnemiesForTest();
        for (int i = 0; i < 160; i++)
        {
            session.Step(0.04);
        }
        Assert.True(session.Player.ShieldActive);
    }

    [Fact]
    public void TacticoMode_ExitsLockedUntilRoomCleared_ThenOpen()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 22);
        session.ResetRun(startImmediately: true);

        Assert.NotEmpty(session.Enemies);
        Assert.False(session.ExitsOpen);

        // Intentar cruzar salida norte con enemigos vivos no cambia de sala
        session.Player.Position = new Vec2(12.5, 1.0);
        session.SetMovementInput(new Vec2(0, -1));
        for (int i = 0; i < 20; i++)
        {
            session.Step(0.04);
        }
        Assert.Equal(1, session.RoomNumber);

        // Despejar sala -> salidas abiertas
        session.ClearEnemiesForTest();
        session.Step(0.04);
        Assert.True(session.ExitsOpen);

        session.Player.Position = new Vec2(12.5, 0.8);
        for (int i = 0; i < 10; i++)
        {
            session.Step(0.04);
        }
        Assert.Equal(2, session.RoomNumber);
        Assert.Equal(new GridCoord(0, -1), session.CurrentRoomCoord);
        Assert.Equal(2, session.VisitedRooms.Count);
    }

    [Fact]
    public void ClasicoArcadeMode_OneHitDeath_AndExitsOpenImmediately()
    {
        var session = new RobotsSession(CombatRulesMode.ClasicoArcade, PaceMode.Normal, seed: 33);
        session.ResetRun(startImmediately: true);

        Assert.Equal(1, session.Player.MaxHullHp);
        Assert.False(session.Player.ShieldActive);
        Assert.True(session.ExitsOpen);
        Assert.NotEmpty(session.Enemies);

        // Salir inmediatamente sin eliminar enemigos
        session.Player.Position = new Vec2(12.5, 0.4);
        session.Step(0.04);
        Assert.Equal(2, session.RoomNumber);

        // Un impacto directo termina la partida
        session.Player.InvulnerableTimer = 0;
        session.SpawnEnemyForTest(Enemy.Create(999, EnemyKind.Scout, session.Player.Position));
        session.Step(0.04);
        Assert.Equal(GameState.GameOver, session.State);
        Assert.Equal(0, session.Player.HullHp);
        Assert.False(string.IsNullOrEmpty(session.CauseOfDeath));
    }

    [Fact]
    public void DiagonalMovementAndDiagonalWasdFiring_AreNormalized()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 5);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();
        session.Player.Position = new Vec2(12.5, 8.5);

        var start = session.Player.Position;
        session.SetMovementInput(new Vec2(1, -1));
        session.SetFireInput(new Vec2(-1, -1));
        session.Step(0.05);

        var delta = session.Player.Position - start;
        Assert.True(delta.X > 0 && delta.Y < 0);
        Assert.InRange(delta.Length, RobotsSession.PlayerBaseSpeed * 0.048, RobotsSession.PlayerBaseSpeed * 0.052);

        var bullet = Assert.Single(session.Bullets.Where(b => b.FromPlayer));
        Assert.True(bullet.Velocity.X < 0 && bullet.Velocity.Y < 0);
        Assert.Equal(Math.Abs(bullet.Velocity.X), Math.Abs(bullet.Velocity.Y), precision: 4);
    }

    [Fact]
    public void WeaponHeat_OverheatsAndCoolsDown()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 13);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();
        session.SetFireInput(new Vec2(1, 0));

        // Disparar repetidamente hasta sobrecalentar
        for (int i = 0; i < 200 && !session.Player.Overheated; i++)
        {
            session.Step(0.04);
        }
        Assert.True(session.Player.Overheated);
        int shotsAtOverheat = session.ShotsFired;

        // No debe disparar mientras siga sobrecalentado
        session.Step(0.04);
        Assert.Equal(shotsAtOverheat, session.ShotsFired);

        // Soltar disparo y dejar enfriar
        session.SetFireInput(Vec2.Zero);
        for (int i = 0; i < 90; i++)
        {
            session.Step(0.04);
        }
        Assert.False(session.Player.Overheated);
        Assert.True(session.Player.WeaponHeat <= RobotsSession.OverheatCoolThreshold);
    }

    [Fact]
    public void SpecialWeapons_LaserPerforante_Dispersion_AndPulsoEmp_WorkProperly()
    {
        var session = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 17);
        session.ResetRun(startImmediately: true);
        session.ClearEnemiesForTest();
        for (int x = 5; x <= 20; x++)
        {
            session.Map.DamageBarrierAt(x, 8, 99);
        }
        session.Player.Position = new Vec2(6.5, 8.5);

        // LaserPerforante atraviesa dos enemigos en línea
        session.Player.UnlockedWeapons.Add(WeaponKind.LaserPerforante);
        session.Player.WeaponAmmo[WeaponKind.LaserPerforante] = 5;
        Assert.True(session.TrySelectWeapon(WeaponKind.LaserPerforante));

        var e1 = Enemy.Create(1, EnemyKind.Heavy, new Vec2(8.5, 8.5));
        var e2 = Enemy.Create(2, EnemyKind.Heavy, new Vec2(11.0, 8.5));
        session.SpawnEnemyForTest(e1);
        session.SpawnEnemyForTest(e2);
        session.SetFireInput(new Vec2(1, 0));
        for (int i = 0; i < 15; i++)
        {
            session.Step(0.03);
        }
        Assert.True(e1.Hp < e1.MaxHp);
        Assert.True(e2.Hp < e2.MaxHp);

        // Dispersión dispara 5 proyectiles en abanico
        session.SetFireInput(Vec2.Zero);
        session.Player.FireCooldown = 0;
        session.Player.WeaponHeat = 0;
        session.Player.UnlockedWeapons.Add(WeaponKind.Dispersion);
        session.Player.WeaponAmmo[WeaponKind.Dispersion] = 5;
        Assert.True(session.TrySelectWeapon(WeaponKind.Dispersion));
        int before = session.ShotsFired;
        session.SetFireInput(new Vec2(1, 0));
        session.Step(0.03);
        Assert.Equal(5, session.ShotsFired - before);

        // Pulso EMP aturde enemigos cercanos vivos
        var empTarget = Enemy.Create(3, EnemyKind.Trooper, new Vec2(session.Player.Position.X + 2.0, session.Player.Position.Y));
        session.SpawnEnemyForTest(empTarget);
        session.Player.EmpCharges = 1;
        Assert.True(session.TriggerEmpPulse());
        Assert.True(empTarget.IsStunned);
        Assert.Equal(1, session.EmpPulsesUsed);
    }

    [Fact]
    public void PaceModes_ScaleMovementSpeedsProperly()
    {
        var dSlow = MeasureDistance(PaceMode.Deliberado);
        var dNorm = MeasureDistance(PaceMode.Normal);
        var dFast = MeasureDistance(PaceMode.Intenso);

        Assert.True(dSlow < dNorm);
        Assert.True(dNorm < dFast);

        static double MeasureDistance(PaceMode mode)
        {
            var s = new RobotsSession(CombatRulesMode.Tactico, mode, seed: 25);
            s.ResetRun(startImmediately: true);
            s.ClearEnemiesForTest();
            s.Player.Position = new Vec2(12.5, 8.5);
            var start = s.Player.Position;
            s.SetMovementInput(new Vec2(1, 0));
            for (int i = 0; i < 10; i++)
            {
                s.Step(0.04);
            }
            return s.Player.Position.DistanceTo(start);
        }
    }

    [Fact]
    public void DeterminismBySeed_AndSummaryMetrics_AreAccurate()
    {
        var s1 = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 2026);
        var s2 = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 2026);
        s1.ResetRun(startImmediately: true);
        s2.ResetRun(startImmediately: true);

        Assert.Equal(s1.Enemies.Count, s2.Enemies.Count);
        for (int i = 0; i < s1.Enemies.Count; i++)
        {
            Assert.Equal(s1.Enemies[i].Kind, s2.Enemies[i].Kind);
            Assert.Equal(s1.Enemies[i].Position, s2.Enemies[i].Position);
        }

        // Disparar y verificar AAR
        s1.SetFireInput(new Vec2(1, 0));
        for (int i = 0; i < 10; i++)
        {
            s1.Step(0.04);
        }
        var summary = s1.BuildSummary();
        Assert.Equal(2026, summary.Seed);
        Assert.Equal(CombatRulesMode.Tactico, summary.RulesMode);
        Assert.Equal(PaceMode.Normal, summary.PaceMode);
        Assert.True(summary.ShotsFired > 0);
        Assert.True(summary.TotalRoomsVisited >= 1);
        Assert.True(summary.ElapsedSeconds > 0);
    }

    [Fact]
    public void FixedTimeConsistency_DifferentStepSizesProduceConsistentDistance()
    {
        var fine = RunForOneSecond(stepDt: 1.0 / 120.0, steps: 120);
        var coarse = RunForOneSecond(stepDt: 1.0 / 20.0, steps: 20);

        Assert.Equal(fine.PlayerPos.X, coarse.PlayerPos.X, precision: 3);
        Assert.Equal(fine.PlayerPos.Y, coarse.PlayerPos.Y, precision: 3);
        Assert.Equal(fine.EnemyPos.X, coarse.EnemyPos.X, precision: 2);
        Assert.Equal(fine.EnemyPos.Y, coarse.EnemyPos.Y, precision: 2);

        static (Vec2 PlayerPos, Vec2 EnemyPos) RunForOneSecond(double stepDt, int steps)
        {
            var s = new RobotsSession(CombatRulesMode.Tactico, PaceMode.Normal, seed: 3030);
            s.ResetRun(startImmediately: true);
            s.ClearEnemiesForTest();
            for (int x = 5; x <= 20; x++)
            {
                s.Map.DamageBarrierAt(x, 8, 99);
            }
            s.Player.Position = new Vec2(6.5, 8.5);
            var scout = Enemy.Create(1, EnemyKind.Scout, new Vec2(17.5, 8.5));
            scout.FireCooldown = 10.0;
            s.SpawnEnemyForTest(scout);
            s.SetMovementInput(new Vec2(1, 0));
            for (int i = 0; i < steps; i++)
            {
                s.Step(stepDt);
            }
            return (s.Player.Position, scout.Position);
        }
    }

    [Fact]
    public void RealisticSpeeds_PlayerAndEnemiesStayWithinPlayableBounds()
    {
        var scout = Enemy.Create(1, EnemyKind.Scout, new Vec2(5, 5));
        var trooper = Enemy.Create(2, EnemyKind.Trooper, new Vec2(6, 5));
        var emp = Enemy.Create(3, EnemyKind.EmpDrone, new Vec2(7, 5));
        var sniper = Enemy.Create(4, EnemyKind.Sniper, new Vec2(8, 5));
        var heavy = Enemy.Create(5, EnemyKind.Heavy, new Vec2(9, 5));
        var boss = Enemy.Create(6, EnemyKind.SectorBoss, new Vec2(10, 5));

        Assert.InRange(RobotsSession.PlayerBaseSpeed, 2.5, 3.6);
        Assert.InRange(PlayerState.DefaultDashSpeed, 6.0, 8.5);
        Assert.True(scout.Speed < RobotsSession.PlayerBaseSpeed);
        Assert.True(scout.Speed > emp.Speed);
        Assert.True(emp.Speed > trooper.Speed);
        Assert.True(trooper.Speed > sniper.Speed);
        Assert.True(sniper.Speed > heavy.Speed);
        Assert.True(heavy.Speed > boss.Speed);
    }
}
