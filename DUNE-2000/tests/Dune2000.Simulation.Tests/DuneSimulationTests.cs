using System;
using System.IO;
using System.Linq;
using Dune2000.Simulation;
using Xunit;

namespace Dune2000.Simulation.Tests;

public sealed class DuneSimulationTests
{
    private static DuneSession CreateCleanSession(
        HouseId playerHouse = HouseId.Atreides,
        HouseId enemyHouse = HouseId.Harkonnen,
        string mapId = "arrakeen_basin",
        Difficulty difficulty = Difficulty.Comandante,
        bool ai = false,
        bool worms = false,
        int? seed = 42)
    {
        var session = new DuneSession(playerHouse, enemyHouse, mapId, difficulty, GameMode.Skirmish, seedOverride: seed)
        {
            EnableAi = ai,
            EnableSandworms = worms
        };
        return session;
    }

    private static void TickSeconds(DuneSession session, double seconds, double dt = 0.05)
    {
        int steps = (int)Math.Ceiling(seconds / dt);
        for (int i = 0; i < steps; i++)
        {
            session.Update(dt);
        }
    }

    private static Building ForcePlace(DuneSession session, TeamId team, BuildingType type, int tx, int ty, bool concrete = true)
    {
        if (concrete)
        {
            var def = HouseCatalog.BuildingsByType[type];
            session.PlaceConcreteImmediate(team, tx, ty, def.Width, def.Height);
        }
        return session.SpawnBuildingInternal(team, type, tx, ty, concrete);
    }

    [Fact]
    public void MapCatalog_HasExactly20LargeUniqueMaps_WithValidBasesSpiceAndSand()
    {
        Assert.Equal(20, MapCatalog.Maps.Count);
        var uniqueIds = MapCatalog.Maps.Select(m => m.Id).Distinct().ToList();
        Assert.Equal(20, uniqueIds.Count);

        foreach (var map in MapCatalog.Maps)
        {
            Assert.True(map.Width >= 80 && map.Width <= 104, $"{map.Id} width={map.Width}");
            Assert.True(map.Height >= 60 && map.Height <= 76, $"{map.Id} height={map.Height}");

            var tilesA = MapCatalog.GenerateMap(map, out var wormsA, out var bloomsA);
            var tilesB = MapCatalog.GenerateMap(map, out _, out _);

            // Deterministic check
            Assert.Equal(tilesA[20, 20].Terrain, tilesB[20, 20].Terrain);
            Assert.Equal(tilesA[map.Width / 2, map.Height / 2].SpiceAmount, tilesB[map.Width / 2, map.Height / 2].SpiceAmount);

            // Valid rock plateau at both spawn zones (3x2 yard)
            for (int dy = 0; dy < 2; dy++)
            {
                for (int dx = 0; dx < 3; dx++)
                {
                    Assert.Equal(TerrainType.Rock, tilesA[map.PlayerSpawnX + dx, map.PlayerSpawnY + dy].Terrain);
                    Assert.Equal(TerrainType.Rock, tilesA[map.EnemySpawnX + dx, map.EnemySpawnY + dy].Terrain);
                }
            }

            int spiceTiles = 0;
            int sandTiles = 0;
            int cliffTiles = 0;
            for (int y = 0; y < map.Height; y++)
            {
                for (int x = 0; x < map.Width; x++)
                {
                    var t = tilesA[x, y].Terrain;
                    if (t is TerrainType.SpiceLight or TerrainType.SpiceRich) spiceTiles++;
                    if (t is TerrainType.Sand or TerrainType.Dunes) sandTiles++;
                    if (t == TerrainType.Cliff) cliffTiles++;
                }
            }

            Assert.True(spiceTiles >= 120, $"{map.Id} has only {spiceTiles} spice tiles");
            Assert.True(sandTiles >= 1000, $"{map.Id} has only {sandTiles} open sand tiles");
            Assert.True(wormsA.Count >= 3, $"{map.Id} worm patrol points={wormsA.Count}");
            Assert.True(bloomsA.Count >= 3, $"{map.Id} bloom points={bloomsA.Count}");
            Assert.True(cliffTiles >= 0);
        }
    }

    [Fact]
    public void ConcreteSlabs_FullConcreteSpawnsAt100Hp_BareRockSpawnsAt50HpAndErodes()
    {
        var session = CreateCleanSession();
        var px = session.CurrentMap.PlayerSpawnX;
        var py = session.CurrentMap.PlayerSpawnY;

        // Place WindTrap on concrete -> 100% HP, no erosion
        session.PlaceConcreteImmediate(TeamId.Player, px - 3, py, 2, 2);
        Assert.Equal(PlacementStatus.ValidConcrete, session.EvaluatePlacement(TeamId.Player, BuildingType.WindTrap, px - 3, py).Status);
        session.PlayerFaction.ReadyBuilding = BuildingType.WindTrap;
        var resConcrete = session.PlaceBuilding(TeamId.Player, BuildingType.WindTrap, px - 3, py);
        Assert.True(resConcrete.Success);
        var bConcrete = session.Buildings.Last();
        Assert.Equal(bConcrete.MaxHp, bConcrete.Hp, 1);

        // Place Barracks on bare rock -> 50% HP and erodes over time
        Assert.Equal(PlacementStatus.ValidBareRock, session.EvaluatePlacement(TeamId.Player, BuildingType.Barracks, px - 3, py + 3).Status);
        session.PlayerFaction.ReadyBuilding = BuildingType.Barracks;
        var resBare = session.PlaceBuilding(TeamId.Player, BuildingType.Barracks, px - 3, py + 3);
        Assert.True(resBare.Success);
        var bBare = session.Buildings.Last();
        Assert.Equal(bBare.MaxHp * 0.5, bBare.Hp, 1);

        double beforeErosion = bBare.Hp;
        TickSeconds(session, 5.0);
        Assert.True(bBare.Hp < beforeErosion, "Bare rock building should erode over time.");
        Assert.Equal(bConcrete.MaxHp, bConcrete.Hp, 1);
    }

    [Fact]
    public void ConcreteSlab_PlacementEvaluation_RejectsSandAndFarTiles()
    {
        var session = CreateCleanSession();
        var farEval = session.EvaluatePlacement(TeamId.Player, BuildingType.WindTrap, 2, 2);
        Assert.Equal(PlacementStatus.Invalid, farEval.Status);

        // Find a sand tile near center
        int sx = session.Width / 2;
        int sy = session.Height / 2;
        var sandEval = session.EvaluatePlacement(TeamId.Player, BuildingType.WindTrap, sx, sy);
        Assert.Equal(PlacementStatus.Invalid, sandEval.Status);
    }

    [Fact]
    public void PowerDeficit_DisablesRadarAndHalvesProductionSpeed()
    {
        var session = CreateCleanSession();
        var px = session.CurrentMap.PlayerSpawnX;
        var py = session.CurrentMap.PlayerSpawnY;

        ForcePlace(session, TeamId.Player, BuildingType.Outpost, px + 4, py + 3);
        session.Update(0.05);
        Assert.True(session.PlayerFaction.HasOutpost);
        Assert.False(session.PlayerFaction.HasLowPower);
        Assert.True(session.PlayerFaction.RadarOnline);

        // Add power-hungry buildings to push consumption > production (+125)
        ForcePlace(session, TeamId.Player, BuildingType.IxResearchCenter, px + 6, py + 3);
        ForcePlace(session, TeamId.Player, BuildingType.Palace, px + 4, py - 3);
        session.Update(0.05);

        Assert.True(session.PlayerFaction.HasLowPower);
        Assert.False(session.PlayerFaction.RadarOnline);

        // Check production rate halved
        Assert.True(session.StartBuildingConstruction(TeamId.Player, BuildingType.SpiceSilo).Success);
        double lowStart = session.PlayerFaction.ActiveBuilding!.Progress;
        session.Update(0.05);
        double lowGain = session.PlayerFaction.ActiveBuilding!.Progress - lowStart;
        Assert.InRange(lowGain, 0.02, 0.03); // 0.05 * 0.5
    }

    [Fact]
    public void DamagedWindTrap_ReducesPowerOutputProportionally()
    {
        var session = CreateCleanSession();
        var wt = session.Buildings.First(b => b.Team == TeamId.Player && b.Type == BuildingType.WindTrap);
        int fullPower = session.PlayerFaction.PowerProduced;
        wt.Hp = wt.MaxHp * 0.5;
        session.Update(0.05);
        Assert.True(session.PlayerFaction.PowerProduced < fullPower);
    }

    [Fact]
    public void EconomyAndSilos_CapsHarvestedSolarisAndSpawnsFreeHarvester()
    {
        var session = CreateCleanSession();
        int initialHarvesters = session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester);
        Assert.Equal(1, initialHarvesters);

        int baseCap = session.PlayerFaction.SiloCapacity;
        Assert.Equal(1500, baseCap); // CY 500 + Refinery 1000

        // Build Spice Silo -> +1500 storage
        ForcePlace(session, TeamId.Player, BuildingType.SpiceSilo, session.CurrentMap.PlayerSpawnX + 4, session.CurrentMap.PlayerSpawnY + 3);
        session.Update(0.05);
        Assert.Equal(3000, session.PlayerFaction.SiloCapacity);

        // Test free Harvester on new Refinery
        session.PlayerFaction.ReadyBuilding = BuildingType.Refinery;
        var res = session.PlaceBuilding(TeamId.Player, BuildingType.Refinery, session.CurrentMap.PlayerSpawnX - 3, session.CurrentMap.PlayerSpawnY + 3, freeImmediate: true);
        Assert.True(res.Success);
        Assert.Equal(2, session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester));

        // Verify overflow cap when harvesting near max silo
        session.PlayerFaction.Solaris = session.PlayerFaction.SiloCapacity - 20;
        var harv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester);
        var refB = session.Buildings.First(b => b.Team == TeamId.Player && b.Type == BuildingType.Refinery);
        harv.Position = new SimVec2(refB.Center.X, refB.TileY + refB.Height + 0.5);
        harv.Cargo = 200;
        harv.HarvesterState = HarvesterState.Unloading;
        TickSeconds(session, 2.0);

        Assert.Equal(session.PlayerFaction.SiloCapacity, session.PlayerFaction.Solaris, 1);
        Assert.True(session.PlayerFaction.SpiceOverflowLost > 0);
    }

    [Fact]
    public void HouseTechTree_RespectsUniqueUnitsAndOrdosReplacesTrike()
    {
        var owned = new[]
        {
            BuildingType.ConstructionYard, BuildingType.WindTrap, BuildingType.Refinery,
            BuildingType.Barracks, BuildingType.LightFactory, BuildingType.HeavyFactory,
            BuildingType.Outpost, BuildingType.IxResearchCenter
        };

        // Atreides
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.SonicTank, HouseId.Atreides, owned));
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.Fremen, HouseId.Atreides, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.Devastator, HouseId.Atreides, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.Deviator, HouseId.Atreides, owned));
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.Trike, HouseId.Atreides, owned));

        // Harkonnen
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.Devastator, HouseId.Harkonnen, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.SonicTank, HouseId.Harkonnen, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.Deviator, HouseId.Harkonnen, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.Fremen, HouseId.Harkonnen, owned));

        // Ordos
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.Deviator, HouseId.Ordos, owned));
        Assert.True(HouseCatalog.CanBuildUnit(UnitType.StealthRaider, HouseId.Ordos, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.Trike, HouseId.Ordos, owned));
        Assert.False(HouseCatalog.CanBuildUnit(UnitType.SonicTank, HouseId.Ordos, owned));
    }

    [Fact]
    public void Harvester_FullAutonomousCycle_HarvestsAndUnloadsSpice()
    {
        var session = CreateCleanSession();
        session.PlayerFaction.Solaris = 0;
        var harv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester);

        // Place spice patch right next to player's refinery so full cycle completes fast
        var refB = session.Buildings.First(b => b.Team == TeamId.Player && b.Type == BuildingType.Refinery);
        int sx = Math.Clamp((int)refB.Center.X, 2, session.Width - 3);
        int sy = Math.Clamp(refB.TileY + refB.Height + 2, 2, session.Height - 3);
        var cell = session.Tiles[sx, sy];
        cell.Terrain = TerrainType.SpiceRich;
        cell.SpiceAmount = 600;
        harv.Position = new SimVec2(sx + 0.5, sy + 0.5);
        harv.LastSpicePos = harv.Position;
        harv.HarvesterState = HarvesterState.Harvesting;

        TickSeconds(session, 16.0);

        Assert.True(session.PlayerFaction.SpiceHarvested >= 400.0, $"Expected >= 400 harvested, got {session.PlayerFaction.SpiceHarvested}");
        Assert.True(session.PlayerFaction.Solaris >= 400.0);
    }

    [Fact]
    public void Carryall_RescuesHarvesterWhenSandwormApproachesOnSand()
    {
        var session = CreateCleanSession(worms: true);
        ForcePlace(session, TeamId.Player, BuildingType.HighTechFactory, session.CurrentMap.PlayerSpawnX + 4, session.CurrentMap.PlayerSpawnY + 3);

        var sandPos = new SimVec2(session.Width / 2.0, session.Height / 2.0);
        session.Tiles[(int)sandPos.X, (int)sandPos.Y].Terrain = TerrainType.Sand;
        session.Tiles[(int)sandPos.X, (int)sandPos.Y].SpiceAmount = 200;

        var harv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester);
        harv.Position = sandPos;
        harv.HarvesterState = HarvesterState.Harvesting;

        var worm = session.Worms[0];
        worm.Position = sandPos + new SimVec2(3.0, 0.0);
        worm.State = WormState.Alerted;
        worm.TargetUnitId = harv.Id;

        session.Update(0.05);
        Assert.Contains(session.Units, u => u.Team == TeamId.Player && u.Type == UnitType.Carryall && u.IsRescuing && u.CarryingUnitId == harv.Id);
    }

    [Fact]
    public void Sandworm_AvoidsRockAndEngulfsUnitOnSand()
    {
        var session = CreateCleanSession(worms: true);
        var worm = session.Worms[0];

        // Put worm near open sand & spawn an enemy trooper moving on sand
        int sx = 40;
        int sy = 30;
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                session.Tiles[sx + dx, sy + dy].Terrain = TerrainType.Sand;
            }
        }
        worm.Position = new SimVec2(sx - 0.5, sy + 0.5);
        worm.State = WormState.Patrolling;
        worm.AlertCooldown = 0.0;

        var prey = session.SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(sx + 0.8, sy + 0.5));
        prey.Order = UnitOrder.Move;
        prey.TargetPos = new SimVec2(sx + 3.2, sy + 0.5);

        TickSeconds(session, 5.0);
        Assert.True(worm.UnitsEaten >= 1 || !prey.IsAlive, "Sandworm should engulf noisy unit on open sand.");
        Assert.True(session.IsSandTerrain(worm.Position), "Sandworm must never enter rock/concrete/cliff.");

        // Also explicitly verify worm refuses to cross a rock wall
        int rx = 35;
        int ry = 25;
        for (int dy = -2; dy <= 2; dy++) session.Tiles[rx, ry + dy].Terrain = TerrainType.Rock;
        session.Tiles[rx - 1, ry].Terrain = TerrainType.Sand;
        worm.Position = new SimVec2(rx - 0.5, ry + 0.5);
        worm.TargetPos = new SimVec2(rx + 2.5, ry + 0.5);
        worm.State = WormState.Patrolling;
        worm.AlertCooldown = 99.0;
        TickSeconds(session, 2.0);
        Assert.True(session.IsSandTerrain(worm.Position), "Sandworm must stay strictly on sand when facing Rock.");
    }

    [Fact]
    public void SonicTank_FiresPiercingLineWithRealFriendlyFire()
    {
        var session = CreateCleanSession(HouseId.Atreides, HouseId.Harkonnen);
        var sonic = session.SpawnUnit(TeamId.Player, UnitType.SonicTank, new SimVec2(20, 20));
        var ally = session.SpawnUnit(TeamId.Player, UnitType.CombatTank, new SimVec2(22, 20));
        var enemy = session.SpawnUnit(TeamId.Enemy, UnitType.CombatTank, new SimVec2(24, 20));

        double allyBefore = ally.Hp;
        double enemyBefore = enemy.Hp;

        session.IssueAttackUnitOrder(sonic.Id, enemy.Id);
        TickSeconds(session, 0.3);

        Assert.True(ally.Hp < allyBefore, "Sonic Tank MUST inflict real friendly fire on allies in line of fire.");
        Assert.True(enemy.Hp < enemyBefore, "Sonic Tank must damage enemies in line of fire.");
    }

    [Fact]
    public void Devastator_ManualSelfDestruct_DealsAreaBlastDamage()
    {
        var session = CreateCleanSession(HouseId.Harkonnen, HouseId.Atreides);
        var dev = session.SpawnUnit(TeamId.Player, UnitType.Devastator, new SimVec2(30, 30));
        var nearbyEnemy = session.SpawnUnit(TeamId.Enemy, UnitType.CombatTank, new SimVec2(31.2, 30));
        double enemyBefore = nearbyEnemy.Hp;

        var res = session.TriggerSelfDestruct(dev.Id);
        Assert.True(res.Success);
        Assert.False(dev.IsAlive);
        Assert.True(nearbyEnemy.Hp < enemyBefore, "Devastator blast should damage nearby enemy.");
    }

    [Fact]
    public void Devastator_CriticalHp_TriggersAutomaticSelfDestruct()
    {
        var session = CreateCleanSession(HouseId.Harkonnen, HouseId.Atreides);
        var dev = session.SpawnUnit(TeamId.Player, UnitType.Devastator, new SimVec2(30, 30));
        var nearbyEnemy = session.SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(31.0, 30));

        // Drop dev HP just above 15% and let an enemy shooter trigger critical threshold
        dev.Hp = dev.MaxHp * 0.16;
        var shooter = session.SpawnUnit(TeamId.Enemy, UnitType.CombatTank, new SimVec2(33.0, 30));
        session.IssueAttackUnitOrder(shooter.Id, dev.Id);

        TickSeconds(session, 2.0);
        Assert.True(dev.HasSelfDestructed, "Devastator should auto-detonate at <= 15% HP.");
        Assert.False(nearbyEnemy.IsAlive);
    }

    [Fact]
    public void Deviator_ConvertsEnemyVehicleTemporarilyAndReverts()
    {
        var session = CreateCleanSession(HouseId.Ordos, HouseId.Harkonnen);
        var deviator = session.SpawnUnit(TeamId.Player, UnitType.Deviator, new SimVec2(20, 20));
        var enemyTank = session.SpawnUnit(TeamId.Enemy, UnitType.CombatTank, new SimVec2(23, 20));
        enemyTank.Order = UnitOrder.Idle;

        session.IssueAttackUnitOrder(deviator.Id, enemyTank.Id);
        TickSeconds(session, 1.5);

        Assert.Equal(TeamId.Player, enemyTank.Team);
        Assert.True(enemyTank.IsTemporarilyConverted);

        // Move deviator away so it stops re-gassing and wait for reversion timer
        deviator.Position = new SimVec2(5, 5);
        TickSeconds(session, DuneSession.DeviationDurationSeconds + 1.0);
        Assert.Equal(TeamId.Enemy, enemyTank.Team);
        Assert.False(enemyTank.IsTemporarilyConverted);
    }

    [Fact]
    public void DeathHandMissile_LaunchesWithRealScatterAndAreaDamage()
    {
        var session = CreateCleanSession(HouseId.Harkonnen, HouseId.Atreides, seed: 123);
        ForcePlace(session, TeamId.Player, BuildingType.Palace, session.CurrentMap.PlayerSpawnX + 4, session.CurrentMap.PlayerSpawnY + 3);
        session.PlayerFaction.PalaceCharge = session.PlayerFaction.PalaceChargeTime;

        var aimPos = new SimVec2(45, 35);
        var res = session.LaunchPalaceSuperweapon(TeamId.Player, aimPos);
        Assert.True(res.Success);

        var missile = session.Projectiles.Single(p => p.Type == ProjectileType.DeathHand);
        Assert.True(missile.TargetPos.DistanceTo(aimPos) >= 0.9, "Death Hand must exhibit real random ballistic scatter.");

        // Place target at actual impact point to verify AoE damage
        var victim = session.SpawnUnit(TeamId.Enemy, UnitType.CombatTank, missile.TargetPos);
        TickSeconds(session, 8.0);
        Assert.False(victim.IsAlive);
    }

    [Fact]
    public void Atreides_PalaceFremenSquad_AndOrnithopterAirstrike_Work()
    {
        var session = CreateCleanSession(HouseId.Atreides, HouseId.Harkonnen);
        ForcePlace(session, TeamId.Player, BuildingType.HighTechFactory, session.CurrentMap.PlayerSpawnX + 4, session.CurrentMap.PlayerSpawnY + 3);
        ForcePlace(session, TeamId.Player, BuildingType.Palace, session.CurrentMap.PlayerSpawnX - 4, session.CurrentMap.PlayerSpawnY);

        session.PlayerFaction.PalaceCharge = session.PlayerFaction.PalaceChargeTime;
        var fremenRes = session.LaunchPalaceSuperweapon(TeamId.Player, new SimVec2(30, 30));
        Assert.True(fremenRes.Success);
        Assert.Equal(3, session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.Fremen));

        session.PlayerFaction.AirstrikeCharge = session.PlayerFaction.AirstrikeChargeTime;
        var airRes = session.LaunchOrnithopterAirstrike(TeamId.Player, new SimVec2(40, 30));
        Assert.True(airRes.Success);
        Assert.Equal(3, session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.Ornithopter));
    }

    [Fact]
    public void Saboteur_InstantlyDestroysEnemyBuilding()
    {
        var session = CreateCleanSession(HouseId.Ordos, HouseId.Harkonnen);
        var enemyRef = session.Buildings.First(b => b.Team == TeamId.Enemy && b.Type == BuildingType.Refinery);
        var sab = session.SpawnUnit(TeamId.Player, UnitType.Saboteur, enemyRef.Center + new SimVec2(1.5, 0));
        sab.Order = UnitOrder.Sabotage;
        sab.TargetBuildingId = enemyRef.Id;
        sab.TargetPos = enemyRef.Center;

        TickSeconds(session, 2.0);
        Assert.False(enemyRef.IsAlive);
        Assert.False(sab.IsAlive);
    }

    [Fact]
    public void Engineer_CapturesEnemyBuilding()
    {
        var session = CreateCleanSession();
        var enemyWindTrap = session.Buildings.First(b => b.Team == TeamId.Enemy && b.Type == BuildingType.WindTrap);
        var eng = session.SpawnUnit(TeamId.Player, UnitType.Engineer, enemyWindTrap.Center + new SimVec2(1.2, 0));
        eng.Order = UnitOrder.Capture;
        eng.TargetBuildingId = enemyWindTrap.Id;
        eng.TargetPos = enemyWindTrap.Center;

        TickSeconds(session, 2.0);
        Assert.True(enemyWindTrap.IsAlive);
        Assert.Equal(TeamId.Player, enemyWindTrap.Team);
        Assert.False(eng.IsAlive);
    }

    [Fact]
    public void Mcv_DeploysIntoConstructionYardOnClearRock()
    {
        var mission1 = CampaignCatalog.Missions[0];
        var session = new DuneSession(HouseId.Atreides, HouseId.Harkonnen, mission1.MapId, mission1.Difficulty, GameMode.Campaign, mission1)
        {
            EnableAi = false,
            EnableSandworms = false
        };
        var mcv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Mcv);
        var res = session.DeployMcv(mcv.Id, TeamId.Player);

        Assert.True(res.Success);
        Assert.False(mcv.IsAlive);
        Assert.Contains(session.Buildings, b => b.Team == TeamId.Player && b.Type == BuildingType.ConstructionYard);
    }

    [Fact]
    public void Starport_OrdersAndCarryallDelivery_Works()
    {
        var session = CreateCleanSession();
        ForcePlace(session, TeamId.Player, BuildingType.Starport, session.CurrentMap.PlayerSpawnX + 4, session.CurrentMap.PlayerSpawnY + 3);
        session.PlayerFaction.Solaris = 2000;

        Assert.True(session.AddToStarportCart(TeamId.Player, UnitType.CombatTank).Success);
        Assert.True(session.AddToStarportCart(TeamId.Player, UnitType.Quad).Success);

        int beforeTanks = session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.CombatTank);
        Assert.True(session.PlaceStarportOrder(TeamId.Player).Success);
        Assert.Contains(session.Units, u => u.Team == TeamId.Player && u.Type == UnitType.Carryall && u.IsStarportDelivery);

        TickSeconds(session, 10.0);
        Assert.Equal(beforeTanks + 1, session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.CombatTank));
        Assert.Contains(session.Units, u => u.Team == TeamId.Player && u.Type == UnitType.Quad);
    }

    [Fact]
    public void EnemyAi_ConstructsAndTrainsUnitsOverTime()
    {
        var session = CreateCleanSession(ai: true, difficulty: Difficulty.Emperador);
        int initialBuildings = session.Buildings.Count(b => b.Team == TeamId.Enemy);
        int initialUnits = session.Units.Count(u => u.Team == TeamId.Enemy);

        TickSeconds(session, 24.0);

        int nowBuildings = session.Buildings.Count(b => b.Team == TeamId.Enemy);
        int nowUnits = session.Units.Count(u => u.Team == TeamId.Enemy);
        Assert.True(nowBuildings > initialBuildings || nowUnits > initialUnits,
            $"AI should expand or train. Buildings {initialBuildings}->{nowBuildings}, Units {initialUnits}->{nowUnits}");
    }

    [Fact]
    public void CampaignProgress_RoundTripsJsonAndFile()
    {
        var progress = new CampaignProgress { House = HouseId.Ordos };
        progress.MarkMissionCompleted(0, 145.5);
        progress.MarkMissionCompleted(1, 220.0);

        string json = progress.ToJson();
        var loaded = CampaignProgress.FromJson(json);

        Assert.Equal(HouseId.Ordos, loaded.House);
        Assert.Equal(2, loaded.CurrentMissionIndex);
        Assert.Equal(2, loaded.TotalVictories);
        Assert.Equal(145.5, loaded.BestTimeSeconds, 1);
        Assert.Contains(0, loaded.CompletedMissions);
        Assert.Contains(1, loaded.CompletedMissions);

        string tmpPath = Path.Combine(Path.GetTempPath(), $"dune2000-test-{Guid.NewGuid():N}.json");
        try
        {
            progress.SaveToFile(tmpPath);
            var fromFile = CampaignProgress.LoadFromFile(tmpPath);
            Assert.Equal(2, fromFile.CurrentMissionIndex);
        }
        finally
        {
            if (File.Exists(tmpPath)) File.Delete(tmpPath);
        }
    }

    [Fact]
    public void TacticalAdvisor_TracksProgressionAndLowPower()
    {
        var mission1 = CampaignCatalog.Missions[0];
        var session = new DuneSession(HouseId.Atreides, HouseId.Harkonnen, mission1.MapId, mission1.Difficulty, GameMode.Campaign, mission1)
        {
            EnableAi = false,
            EnableSandworms = false
        };

        Assert.Contains("MCV", session.GetNextRecommendedStep());

        var mcv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Mcv);
        session.DeployMcv(mcv.Id, TeamId.Player);
        Assert.Contains("Trampa de Viento", session.GetNextRecommendedStep());

        var px = session.CurrentMap.PlayerSpawnX;
        var py = session.CurrentMap.PlayerSpawnY;
        ForcePlace(session, TeamId.Player, BuildingType.WindTrap, px + 4, py);
        Assert.Contains("Refinería", session.GetNextRecommendedStep());

        ForcePlace(session, TeamId.Player, BuildingType.Refinery, px, py + 3);
        ForcePlace(session, TeamId.Player, BuildingType.Palace, px + 4, py + 3);
        session.Update(0.05);
        Assert.Contains("energía", session.GetNextRecommendedStep(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void SellingBuilding_RefundsHalfCostAndSpawnsInfantry()
    {
        var session = CreateCleanSession();
        var wt = session.Buildings.First(b => b.Team == TeamId.Player && b.Type == BuildingType.WindTrap);
        double before = session.PlayerFaction.Solaris;
        int infBefore = session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.LightInfantry);

        var res = session.SellBuilding(wt.Id, TeamId.Player);
        Assert.True(res.Success);
        Assert.False(wt.IsAlive);
        Assert.Equal(before + 150, session.PlayerFaction.Solaris, 1);
        Assert.Equal(infBefore + 1, session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.LightInfantry));
    }

    [Fact]
    public void Campaign_Has6ChainedMissionsWithUniqueTitles()
    {
        Assert.Equal(6, CampaignCatalog.Missions.Count);
        Assert.Equal(6, CampaignCatalog.Missions.Select(m => m.Title).Distinct().Count());
        foreach (var m in CampaignCatalog.Missions)
        {
            Assert.True(MapCatalog.MapsById.ContainsKey(m.MapId), $"Mission {m.Index} references unknown map {m.MapId}");
        }
    }

    [Fact]
    public void Unit_PathfindsAroundBuildingObstacle_AndReachesDestination()
    {
        var session = CreateCleanSession();
        int ox = 40;
        int oy = 30;
        for (int dy = -6; dy <= 6; dy++)
        {
            for (int dx = -6; dx <= 6; dx++)
            {
                var cell = session.Tiles[ox + dx, oy + dy];
                cell.Terrain = TerrainType.Rock;
                cell.BuildingId = 0;
            }
        }

        // Edificio bloqueando la línea recta directa
        ForcePlace(session, TeamId.Player, BuildingType.Barracks, ox - 1, oy - 1);
        var tank = session.SpawnUnit(TeamId.Player, UnitType.CombatTank, new SimVec2(ox - 4.5, oy + 0.5));
        var dest = new SimVec2(ox + 4.5, oy + 0.5);
        session.IssueMoveOrder(new[] { tank.Id }, dest);

        TickSeconds(session, 10.0);
        Assert.True(tank.Position.DistanceTo(dest) < 1.2, $"Expected tank to navigate around building to {dest}, got {tank.Position}");
    }

    [Fact]
    public void Unit_PathfindsAroundCliffWall_ThroughGap()
    {
        var session = CreateCleanSession();
        int ox = 45;
        int oy = 35;
        for (int dy = -8; dy <= 8; dy++)
        {
            for (int dx = -6; dx <= 6; dx++)
            {
                var cell = session.Tiles[ox + dx, oy + dy];
                cell.Terrain = TerrainType.Sand;
                cell.BuildingId = 0;
            }
        }

        // Muro vertical de Cliff de oy-4 a oy+4 con hueco en oy+5
        for (int dy = -4; dy <= 4; dy++)
        {
            session.Tiles[ox, oy + dy].Terrain = TerrainType.Cliff;
        }

        var unit = session.SpawnUnit(TeamId.Player, UnitType.CombatTank, new SimVec2(ox - 3.5, oy + 0.5));
        var dest = new SimVec2(ox + 3.5, oy + 0.5);
        session.IssueMoveOrder(new[] { unit.Id }, dest);

        TickSeconds(session, 12.0);
        Assert.True(unit.Position.DistanceTo(dest) < 1.2, $"Expected unit to route around cliff wall through gap to {dest}, got {unit.Position}");
    }

    [Fact]
    public void Unit_ReplansWhenNewBuildingBlocksPath()
    {
        var session = CreateCleanSession();
        int ox = 38;
        int oy = 38;
        for (int dy = -6; dy <= 6; dy++)
        {
            for (int dx = -6; dx <= 6; dx++)
            {
                var cell = session.Tiles[ox + dx, oy + dy];
                cell.Terrain = TerrainType.Rock;
                cell.BuildingId = 0;
            }
        }

        var tank = session.SpawnUnit(TeamId.Player, UnitType.CombatTank, new SimVec2(ox - 5.5, oy + 0.5));
        var dest = new SimVec2(ox + 4.5, oy + 0.5);
        session.IssueMoveOrder(new[] { tank.Id }, dest);

        // Avanza unos pasos en línea recta y luego colocamos un edificio justo delante
        TickSeconds(session, 0.5);
        ForcePlace(session, TeamId.Player, BuildingType.Barracks, ox - 1, oy - 1);

        TickSeconds(session, 12.0);
        Assert.True(tank.Position.DistanceTo(dest) < 1.2, $"Expected tank to replan around new building to {dest}, got {tank.Position}");
    }

    [Fact]
    public void StartingSolarisAboveSiloCapacity_IsNotWipedWhenHarvesterUnloads()
    {
        var session = CreateCleanSession();
        // Default skirmish starts with 3000 Solaris while initial SiloCapacity is 1500
        Assert.True(session.PlayerFaction.Solaris > session.PlayerFaction.SiloCapacity);
        double startingSolaris = session.PlayerFaction.Solaris;

        var harv = session.Units.First(u => u.Team == TeamId.Player && u.Type == UnitType.Harvester);
        var refB = session.Buildings.First(b => b.Team == TeamId.Player && b.Type == BuildingType.Refinery);
        harv.Position = new SimVec2(refB.Center.X, refB.TileY + refB.Height + 0.5);
        harv.Cargo = 200;
        harv.HarvesterState = HarvesterState.Unloading;

        TickSeconds(session, 2.0);

        Assert.Equal(startingSolaris, session.PlayerFaction.Solaris, 1);
        Assert.True(session.PlayerFaction.SpiceOverflowLost > 0);
    }

    [Fact]
    public void EnemyAi_RespectsPreparationGracePeriod_DoesNotAttackEarly()
    {
        var comandante = CreateCleanSession(ai: true, difficulty: Difficulty.Comandante);
        TickSeconds(comandante, 120.0);
        Assert.DoesNotContain(comandante.Units, u => u.Team == TeamId.Enemy && u.Order == UnitOrder.AttackMove);

        var iniciado = CreateCleanSession(ai: true, difficulty: Difficulty.Iniciado);
        TickSeconds(iniciado, 180.0);
        Assert.DoesNotContain(iniciado.Units, u => u.Team == TeamId.Enemy && u.Order == UnitOrder.AttackMove);
    }

    [Fact]
    public void EnemyAi_LaunchesFirstWaveAfterGracePeriod()
    {
        var session = CreateCleanSession(ai: true, difficulty: Difficulty.Comandante);
        TickSeconds(session, 175.0);

        Assert.True(
            session.Units.Any(u => u.Team == TeamId.Enemy && u.Order == UnitOrder.AttackMove) ||
            session.Units.Count(u => u.Team == TeamId.Enemy && u.Type != UnitType.Harvester) >= 4,
            "After the 155s grace period on Comandante, the AI should have built forces and launched a wave.");
    }

    [Fact]
    public void MultipleProductionFactories_AccelerateUnitTrainingLikeOriginalDune2000()
    {
        var single = CreateCleanSession();
        var px1 = single.CurrentMap.PlayerSpawnX;
        var py1 = single.CurrentMap.PlayerSpawnY;
        ForcePlace(single, TeamId.Player, BuildingType.Barracks, px1 - 3, py1);
        Assert.True(single.QueueUnit(TeamId.Player, UnitType.LightInfantry).Success);
        single.Update(0.05);
        double singleProgress = single.PlayerFaction.InfantryQueue[0].Progress;

        var dual = CreateCleanSession();
        var px2 = dual.CurrentMap.PlayerSpawnX;
        var py2 = dual.CurrentMap.PlayerSpawnY;
        ForcePlace(dual, TeamId.Player, BuildingType.Barracks, px2 - 3, py2);
        ForcePlace(dual, TeamId.Player, BuildingType.Barracks, px2 - 3, py2 + 3);
        Assert.True(dual.QueueUnit(TeamId.Player, UnitType.LightInfantry).Success);
        dual.Update(0.05);
        double dualProgress = dual.PlayerFaction.InfantryQueue[0].Progress;

        Assert.Equal(singleProgress * 1.5, dualProgress, 4);
    }

    [Fact]
    public void ControlGroups_AssignRecallAndPruneDeadUnits()
    {
        var session = CreateCleanSession();
        var u1 = session.SpawnUnit(TeamId.Player, UnitType.CombatTank, new SimVec2(18, 48));
        var u2 = session.SpawnUnit(TeamId.Player, UnitType.Quad, new SimVec2(19, 48));
        var enemy = session.SpawnUnit(TeamId.Enemy, UnitType.Trike, new SimVec2(50, 20));

        // Assigning ignores enemy IDs and keeps alive player units
        session.AssignControlGroup(1, new[] { u1.Id, u2.Id, enemy.Id });
        Assert.Equal(2, session.GetControlGroupIds(1).Count);

        session.ClearSelection();
        var recalled = session.SelectControlGroup(1);
        Assert.Equal(2, recalled.Count);
        Assert.True(u1.IsSelected && u2.IsSelected);
        Assert.False(enemy.IsSelected);

        // Kill one unit and verify pruning on next recall
        u1.Hp = 0;
        session.Update(0.05);
        session.ClearSelection();

        var afterPrune = session.SelectControlGroup(1);
        Assert.Single(afterPrune);
        Assert.Equal(u2.Id, afterPrune[0].Id);
        Assert.True(u2.IsSelected);
        Assert.Single(session.GetControlGroupIds(1));
    }

    [Fact]
    public void FactoryRallyPoint_DirectsNewlyTrainedUnit()
    {
        var session = CreateCleanSession();
        var px = session.CurrentMap.PlayerSpawnX;
        var py = session.CurrentMap.PlayerSpawnY;
        var barracks = ForcePlace(session, TeamId.Player, BuildingType.Barracks, px - 3, py);
        var rallyDest = new SimVec2(px + 9.5, py + 7.5);

        var setRes = session.SetBuildingRallyPoint(barracks.Id, rallyDest);
        Assert.True(setRes.Success);
        Assert.Equal(rallyDest, barracks.RallyPoint);

        int beforeUnits = session.Units.Count(u => u.Team == TeamId.Player && u.Type == UnitType.LightInfantry);
        Assert.True(session.QueueUnit(TeamId.Player, UnitType.LightInfantry).Success);

        TickSeconds(session, 15.0);

        var spawned = session.Units.Where(u => u.Team == TeamId.Player && u.Type == UnitType.LightInfantry).ToList();
        Assert.Equal(beforeUnits + 1, spawned.Count);
        var newest = spawned.OrderByDescending(u => u.Id).First();
        Assert.True(newest.Order == UnitOrder.Move || newest.Position.DistanceTo(rallyDest) < 1.2,
            $"Newly trained unit should move toward rally point {rallyDest}, pos={newest.Position}, order={newest.Order}");
    }

    [Fact]
    public void ThreeHouseSkirmish_SpawnsThreeDistinctHousesAndThirdAiOperates()
    {
        var session = new DuneSession(
            HouseId.Atreides,
            HouseId.Harkonnen,
            "arrakeen_basin",
            Difficulty.Emperador,
            GameMode.Skirmish,
            seedOverride: 101,
            threeHouseSkirmish: true)
        {
            EnableAi = true,
            EnableSandworms = false
        };

        Assert.True(session.ThreeHouseSkirmish);
        Assert.NotNull(session.Enemy2Faction);
        Assert.Equal(HouseId.Atreides, session.PlayerFaction.House);
        Assert.Equal(HouseId.Harkonnen, session.EnemyFaction.House);
        Assert.Equal(HouseId.Ordos, session.Enemy2Faction!.House);

        int e2BuildingsBefore = session.Buildings.Count(b => b.Team == TeamId.Enemy2);
        int e2UnitsBefore = session.Units.Count(u => u.Team == TeamId.Enemy2);
        Assert.True(e2BuildingsBefore >= 3, "Third House should start with CY, WindTrap, and Refinery.");
        Assert.True(e2UnitsBefore >= 3, "Third House should start with Harvester and scout escort.");

        // Victory must NOT trigger when only Enemy1 is wiped out while Enemy2 still lives
        foreach (var b in session.Buildings.Where(b => b.Team == TeamId.Enemy)) b.Hp = 0;
        foreach (var u in session.Units.Where(u => u.Team == TeamId.Enemy)) u.Hp = 0;
        session.Update(0.05);
        Assert.Equal(GameOutcome.Playing, session.Outcome);

        // Let Enemy2 AI expand/train
        TickSeconds(session, 24.0);
        int e2BuildingsNow = session.Buildings.Count(b => b.Team == TeamId.Enemy2);
        int e2UnitsNow = session.Units.Count(u => u.Team == TeamId.Enemy2);
        Assert.True(e2BuildingsNow > e2BuildingsBefore || e2UnitsNow > e2UnitsBefore,
            $"Third AI should expand/train. Buildings {e2BuildingsBefore}->{e2BuildingsNow}, Units {e2UnitsBefore}->{e2UnitsNow}");
    }
}
