using ScorchedTanks.Simulation;
using Xunit;

namespace ScorchedTanks.Simulation.Tests;

public class ScorchedTanksTests
{
    private static ScorchedSession CreateFlatArena(
        int groundY = 380,
        GameMode mode = GameMode.Hotseat,
        int playerCount = 2,
        int totalRounds = 3,
        string biomeId = "desierto",
        int seed = 42)
    {
        var session = new ScorchedSession(new MatchConfig(
            Mode: mode,
            PlayerCount: playerCount,
            BiomeId: biomeId,
            TotalRounds: totalRounds,
            Seed: seed));

        // Build deterministic flat earth arena with bedrock floor
        for (int y = 0; y < session.Height; y++)
        {
            for (int x = 0; x < session.Width; x++)
            {
                byte mat = 0;
                if (y >= session.Height - SimulationConstants.BedrockFloorThickness)
                    mat = (byte)TerrainMaterial.Bedrock;
                else if (y >= groundY + 6)
                    mat = (byte)TerrainMaterial.Earth;
                else if (y >= groundY)
                    mat = (byte)TerrainMaterial.Topsoil;
                session.Terrain[y * session.Width + x] = mat;
            }
        }

        session.Wind = 0f;
        session.Tanks[0].X = 220f;
        session.Tanks[0].Y = groundY;
        session.Tanks[0].Hp = 100;
        session.Tanks[0].MaxHp = 100;
        session.Tanks[0].ShieldHp = 0;
        session.Tanks[0].Alive = true;

        session.Tanks[1].X = 740f;
        session.Tanks[1].Y = groundY;
        session.Tanks[1].Hp = 100;
        session.Tanks[1].MaxHp = 100;
        session.Tanks[1].ShieldHp = 0;
        session.Tanks[1].Alive = true;

        session.Bunkers.Clear();
        return session;
    }

    private static void StepUntilPhase(ScorchedSession session, Func<bool> stopCondition, int maxSteps = 900)
    {
        for (int i = 0; i < maxSteps && !stopCondition(); i++)
        {
            session.Update(0.02);
        }
    }

    [Fact]
    public void BiomeCatalog_HasAllEightDistinctBiomes()
    {
        Assert.Equal(8, BiomeCatalog.Biomes.Count);
        string[] expected = ["desierto", "alpino", "lunar", "volcanico", "canon", "tundra", "costa", "nocturno"];
        foreach (string id in expected)
        {
            Assert.True(BiomeCatalog.ById.ContainsKey(id), $"Missing biome {id}");
        }

        var lunar = BiomeCatalog.Get("lunar");
        Assert.Equal(0.42f, lunar.GravityMultiplier, 0.01f);

        // Verify terrain generation produces non-empty solid ground for every biome
        foreach (var biome in BiomeCatalog.Biomes)
        {
            var s = new ScorchedSession(new MatchConfig(BiomeId: biome.Id, Seed: 777));
            int solidCount = s.Terrain.Count(b => b != 0);
            Assert.True(solidCount > s.Width * 80, $"Biome {biome.Id} generated too little terrain");
        }
    }

    [Fact]
    public void WeaponCatalog_HasAllTwelveWeaponsAndUtilities()
    {
        Assert.Equal(12, WeaponCatalog.Weapons.Count);
        Assert.Equal(12, Enum.GetValues<WeaponId>().Length);
        Assert.True(WeaponCatalog.Get(WeaponId.StandardShell).Unlimited);
        Assert.Equal(WeaponCategory.Utility, WeaponCatalog.Get(WeaponId.DeflectorShield).Category);
        Assert.Equal(WeaponCategory.Utility, WeaponCatalog.Get(WeaponId.Parachute).Category);
        Assert.Equal(WeaponCategory.Utility, WeaponCatalog.Get(WeaponId.Teleport).Category);
    }

    [Fact]
    public void SeedDeterminism_ProducesIdenticalTerrainAndWind()
    {
        var a = new ScorchedSession(new MatchConfig(BiomeId: "alpino", Seed: 90210));
        var b = new ScorchedSession(new MatchConfig(BiomeId: "alpino", Seed: 90210));
        Assert.Equal(a.Wind, b.Wind);
        Assert.Equal(a.Terrain, b.Terrain);
        Assert.Equal(a.Tanks[0].X, b.Tanks[0].X);
        Assert.Equal(a.Tanks[1].X, b.Tanks[1].X);
    }

    [Fact]
    public void CarveCrater_RemovesTerrainScorchesRimAndProtectsBedrock()
    {
        var s = CreateFlatArena(groundY: 420);
        int carved = s.CarveCrater(480f, 520f, 40f, scorchThickness: 4);
        Assert.True(carved > 100);
        Assert.Equal(TerrainMaterial.Empty, s.GetMaterial(480, 520));

        // Bottom bedrock floor must stay intact
        Assert.Equal(TerrainMaterial.Bedrock, s.GetMaterial(480, s.Height - 2));

        // Outer rim contains scorched pixels
        bool foundScorched = s.Terrain.Any(b => b == (byte)TerrainMaterial.Scorched);
        Assert.True(foundScorched);
    }

    [Fact]
    public void SettleTerrain_CollapsesFloatingDirtColumns()
    {
        var s = CreateFlatArena(groundY: 300);
        // Carve horizontal cave under column x=480
        s.CarveCrater(480f, 360f, 25f);
        Assert.Equal(TerrainMaterial.Empty, s.GetMaterial(480, 360));

        int moved = s.SettleTerrain(450, 510);
        Assert.True(moved > 0);
        Assert.NotEqual(TerrainMaterial.Empty, s.GetMaterial(480, s.Height - 20));
        Assert.Equal(TerrainMaterial.Empty, s.GetMaterial(480, 300));
    }

    [Fact]
    public void TankGravity_DropsTankAndDealsFallDamage()
    {
        var s = CreateFlatArena(groundY: 300);
        s.Tanks[1].ParachuteCount = 0;
        s.CarveCrater(s.Tanks[1].X, 340f, 58f);

        StepUntilPhase(s, () => s.Tanks[1].Y > 360f && !s.Tanks[1].IsFalling, 400);

        Assert.True(s.Tanks[1].Y > 360f);
        Assert.True(s.Tanks[1].Hp < 100, $"Expected fall damage, got HP={s.Tanks[1].Hp}");
    }

    [Fact]
    public void Parachute_AutoDeploysAndPreventsFallDamage()
    {
        var s = CreateFlatArena(groundY: 300);
        s.Tanks[1].ParachuteCount = 2;
        s.CarveCrater(s.Tanks[1].X, 340f, 62f);

        bool sawDeployed = false;
        for (int i = 0; i < 600; i++)
        {
            s.Update(0.02);
            if (s.Tanks[1].ParachuteDeployed) sawDeployed = true;
            if (i > 40 && !s.Tanks[1].IsFalling) break;
        }

        Assert.True(sawDeployed);
        Assert.Equal(100, s.Tanks[1].Hp);
        Assert.Equal(1, s.Tanks[1].ParachuteCount);
    }

    [Fact]
    public void WindAndGravity_AlterProjectileLandingDeterministically()
    {
        var s1 = CreateFlatArena(groundY: 380);
        s1.Wind = 0f;
        s1.SetAim(50f, 60f);
        s1.SelectWeapon(WeaponId.StandardShell);
        s1.FireSelectedWeapon();
        StepUntilPhase(s1, () => s1.Projectiles.Count == 0, 500);
        float impactXNoWind = s1.Explosions.Last().X;

        var s2 = CreateFlatArena(groundY: 380);
        s2.Wind = 22f;
        s2.SetAim(50f, 60f);
        s2.SelectWeapon(WeaponId.StandardShell);
        s2.FireSelectedWeapon();
        StepUntilPhase(s2, () => s2.Projectiles.Count == 0, 500);
        float impactXTailwind = s2.Explosions.Last().X;

        Assert.True(impactXTailwind > impactXNoWind + 40f,
            $"Tailwind should push shell farther: noWind={impactXNoWind}, tailwind={impactXTailwind}");

        // Compare Lunar low gravity range against Desierto at same moderate power so both land inside arena
        var stdLow = CreateFlatArena(groundY: 380, biomeId: "desierto");
        stdLow.Wind = 0f;
        stdLow.SetAim(45f, 34f);
        stdLow.FireSelectedWeapon();
        StepUntilPhase(stdLow, () => stdLow.Projectiles.Count == 0, 500);
        float stdLowX = stdLow.Explosions.Last().X;

        var lunar = CreateFlatArena(groundY: 380, biomeId: "lunar");
        lunar.Wind = 0f;
        lunar.SetAim(45f, 34f);
        lunar.FireSelectedWeapon();
        StepUntilPhase(lunar, () => lunar.Projectiles.Count == 0, 800);
        float lunarImpactX = lunar.Explosions.Last().X;
        Assert.True(lunarImpactX > stdLowX + 120f);
    }

    [Fact]
    public void HeavyMortar_CreatesLargerCraterThanStandardShell()
    {
        var std = CreateFlatArena(groundY: 380);
        std.SetAim(45f, 45f);
        std.SelectWeapon(WeaponId.StandardShell);
        std.FireSelectedWeapon();
        StepUntilPhase(std, () => std.Projectiles.Count == 0, 500);
        int stdEmpty = std.Terrain.Count(b => b == 0);

        var mortar = CreateFlatArena(groundY: 380);
        mortar.Tanks[0].AddAmmo(WeaponId.HeavyMortar, 2);
        mortar.SetAim(45f, 45f);
        mortar.SelectWeapon(WeaponId.HeavyMortar);
        mortar.FireSelectedWeapon();
        StepUntilPhase(mortar, () => mortar.Projectiles.Count == 0, 500);
        int mortarEmpty = mortar.Terrain.Count(b => b == 0);

        Assert.True(mortarEmpty > stdEmpty + 900);
    }

    [Fact]
    public void MirvCluster_SplitsIntoFiveSubmunitionsAtApex()
    {
        var s = CreateFlatArena(groundY: 420);
        s.Tanks[0].AddAmmo(WeaponId.MirvCluster, 1);
        s.SetAim(60f, 58f);
        Assert.True(s.SelectWeapon(WeaponId.MirvCluster));
        Assert.True(s.FireSelectedWeapon());

        int maxProjectiles = 0;
        for (int i = 0; i < 400; i++)
        {
            s.Update(0.02);
            if (s.Projectiles.Count > maxProjectiles) maxProjectiles = s.Projectiles.Count;
            if (s.Projectiles.Count == 0) break;
        }

        Assert.Equal(5, maxProjectiles);
    }

    [Fact]
    public void BunkerBuster_TunnelsDeepBeforeDetonating()
    {
        var std = CreateFlatArena(groundY: 320);
        std.SetAim(30f, 48f);
        std.SelectWeapon(WeaponId.StandardShell);
        std.FireSelectedWeapon();
        StepUntilPhase(std, () => std.Projectiles.Count == 0, 400);
        float stdDepth = std.Explosions.Last().Y;

        var bb = CreateFlatArena(groundY: 320);
        bb.Tanks[0].AddAmmo(WeaponId.BunkerBuster, 1);
        bb.SetAim(30f, 48f);
        bb.SelectWeapon(WeaponId.BunkerBuster);
        bb.FireSelectedWeapon();
        StepUntilPhase(bb, () => bb.Projectiles.Count == 0, 400);
        float bbDepth = bb.Explosions.Last().Y;

        Assert.True(bbDepth > stdDepth + 20f, $"Bunker buster should detonate deeper: std={stdDepth}, bb={bbDepth}");
    }

    [Fact]
    public void Napalm_SpawnsBurningParticlesFlowingDownhill()
    {
        var s = CreateFlatArena(groundY: 380);
        // Raise a small slope left of impact so particles flow rightward
        for (int x = 340; x < 420; x++)
        {
            int top = 330 + (x - 340) / 2;
            for (int y = top; y < 380; y++) s.Terrain[y * s.Width + x] = (byte)TerrainMaterial.Earth;
        }

        s.Tanks[0].AddAmmo(WeaponId.Napalm, 1);
        s.SetAim(45f, 42f);
        s.SelectWeapon(WeaponId.Napalm);
        s.FireSelectedWeapon();

        bool sawParticles = false;
        float initialAvgX = 0f;
        float laterAvgX = 0f;
        int tick = 0;

        for (int i = 0; i < 450; i++)
        {
            s.Update(0.02);
            if (s.NapalmParticles.Count > 0)
            {
                if (!sawParticles)
                {
                    sawParticles = true;
                    initialAvgX = s.NapalmParticles.Average(p => p.X);
                }
                tick++;
                if (tick == 40) laterAvgX = s.NapalmParticles.Average(p => p.X);
            }
            if (i > 100 && s.Projectiles.Count == 0 && s.NapalmParticles.Count == 0) break;
        }

        Assert.True(sawParticles);
        Assert.NotEqual(initialAvgX, laterAvgX);
    }

    [Fact]
    public void Roller_RollsAlongTerrainBeforeDetonating()
    {
        var s = CreateFlatArena(groundY: 380);
        s.Tanks[0].AddAmmo(WeaponId.Roller, 2);
        s.SetAim(35f, 38f);
        s.SelectWeapon(WeaponId.Roller);
        s.FireSelectedWeapon();

        bool sawRolling = false;
        float startRollX = 0f;
        float lastRollX = 0f;

        for (int i = 0; i < 500; i++)
        {
            s.Update(0.02);
            if (s.Projectiles.Count > 0 && s.Projectiles[0].IsRolling)
            {
                if (!sawRolling)
                {
                    sawRolling = true;
                    startRollX = s.Projectiles[0].X;
                }
                lastRollX = s.Projectiles[0].X;
            }
            if (s.Projectiles.Count == 0) break;
        }

        Assert.True(sawRolling);
        Assert.True(MathF.Abs(lastRollX - startRollX) > 25f);
        Assert.NotEmpty(s.Explosions);
    }

    [Fact]
    public void TacticalLaser_IgnoresWindAndCarvesStraightLine()
    {
        var s = CreateFlatArena(groundY: 380);
        s.Wind = 40f; // Extreme wind must be ignored
        s.Tanks[0].AddAmmo(WeaponId.TacticalLaser, 1);
        s.Tanks[1].X = 480f;
        s.Tanks[1].Y = 380f;

        s.SetAim(0f, 50f);
        Assert.True(s.SelectWeapon(WeaponId.TacticalLaser));
        Assert.True(s.FireSelectedWeapon());

        Assert.Single(s.LaserBeams);
        Assert.True(s.Tanks[1].Hp < 100);
        Assert.True(MathF.Abs(s.LaserBeams[0].Y1 - s.LaserBeams[0].Y2) < 1f);
    }

    [Fact]
    public void RailRifle_PiercesThinRidge()
    {
        var s = CreateFlatArena(groundY: 380);
        // Add a thin vertical earth wall (12 px wide) between shooter and target
        for (int x = 400; x <= 412; x++)
        {
            for (int y = 300; y < 380; y++)
            {
                s.Terrain[y * s.Width + x] = (byte)TerrainMaterial.Earth;
            }
        }

        s.Tanks[0].AddAmmo(WeaponId.RailRifle, 1);
        s.SetAim(0.5f, 75f);
        s.SelectWeapon(WeaponId.RailRifle);
        s.FireSelectedWeapon();
        StepUntilPhase(s, () => s.Projectiles.Count == 0, 300);

        bool piercedHole = false;
        for (int y = 300; y < 380; y++)
        {
            if (s.GetMaterial(406, y) == TerrainMaterial.Empty)
            {
                piercedHole = true;
                break;
            }
        }
        Assert.True(piercedHole, "Expected Rail Rifle to carve an empty hole through the thin ridge");
        Assert.True(s.Tanks[1].Hp < 100 || (s.Explosions.Count > 0 && s.Explosions.Last().X > 420f));
    }

    [Fact]
    public void TacticalNuke_ProducesMassiveCraterAndDamage()
    {
        var s = CreateFlatArena(groundY: 380);
        s.Tanks[0].AddAmmo(WeaponId.TacticalNuke, 1);
        s.SetAim(45f, 45f);
        s.SelectWeapon(WeaponId.TacticalNuke);
        s.FireSelectedWeapon();
        StepUntilPhase(s, () => s.Projectiles.Count == 0, 500);

        var nukeExp = s.Explosions.Last();
        Assert.Equal(WeaponId.TacticalNuke, nukeExp.Weapon);
        Assert.True(nukeExp.Radius >= 85f);
        int carved = s.Terrain.Count(b => b == 0) - (s.Width * 380);
        Assert.True(carved > 6000, $"Expected massive nuke crater, carved={carved}");
    }

    [Fact]
    public void DeflectorShield_AbsorbsDamageBeforeHp()
    {
        var s = CreateFlatArena(groundY: 380);
        s.Tanks[0].AddAmmo(WeaponId.DeflectorShield, 1);
        Assert.True(s.ActivateShield());
        Assert.Equal(50, s.Tanks[0].ShieldHp);

        s.ApplyDamage(1, s.Tanks[0], 35);
        Assert.Equal(15, s.Tanks[0].ShieldHp);
        Assert.Equal(100, s.Tanks[0].Hp);

        s.ApplyDamage(1, s.Tanks[0], 35);
        Assert.Equal(0, s.Tanks[0].ShieldHp);
        Assert.Equal(80, s.Tanks[0].Hp);
    }

    [Fact]
    public void Teleport_RelocatesTankSafelyToTargetColumn()
    {
        var s = CreateFlatArena(groundY: 380);
        s.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        Assert.True(s.TeleportActiveTank(620f));
        Assert.Equal(620f, s.Tanks[0].X, 0.5f);
        Assert.Equal(380f, s.Tanks[0].Y, 0.5f);
        Assert.Equal(0, s.Tanks[0].GetAmmo(WeaponId.Teleport));
    }

    [Fact]
    public void BallisticAi_IsMoreAccurateAtBalisticoThanIniciado()
    {
        float balErr = 0f;
        float iniErr = 0f;
        for (int trial = 0; trial < 8; trial++)
        {
            var s = CreateFlatArena(groundY: 380, mode: GameMode.VsAi, seed: 100 + trial);
            s.Wind = (trial - 4) * 3f;
            var bal = BallisticAi.ComputeShot(s, s.Tanks[0], AiDifficulty.Balistico, new Random(200 + trial));
            var ini = BallisticAi.ComputeShot(s, s.Tanks[0], AiDifficulty.Iniciado, new Random(200 + trial));
            balErr += bal.ExpectedErrorPx;
            iniErr += ini.ExpectedErrorPx;
        }
        Assert.True(balErr <= iniErr + 1f);
        Assert.True(balErr / 8f < 25f, $"Expected accurate Balístico shot, avg error={balErr / 8f}");
    }

    [Fact]
    public void HotseatFourPlayers_TurnRotationSkipsEliminatedTanks()
    {
        var s = CreateFlatArena(groundY: 380, mode: GameMode.Hotseat, playerCount: 4);
        s.Tanks[1].Alive = false;
        s.Tanks[1].Hp = 0;
        s.Tanks[3].Alive = false;
        s.Tanks[3].Hp = 0;

        // Trigger turn transition via Teleport utility
        s.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        s.TeleportActiveTank(200f);
        StepUntilPhase(s, () => s.Phase == TurnPhase.Aiming, 250);

        Assert.Equal(2, s.ActiveTankIndex);
    }

    [Fact]
    public void BetweenRoundShop_DeductsCreditsAndAddsAmmo()
    {
        var s = CreateFlatArena(groundY: 380, totalRounds: 3);
        s.Tanks[0].Credits = 300;
        // Eliminate tank 1 to enter RoundOver
        s.ApplyDamage(0, s.Tanks[1], 120);
        s.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        s.TeleportActiveTank(220f);
        StepUntilPhase(s, () => s.Phase == TurnPhase.RoundOver, 300);

        Assert.Equal(TurnPhase.RoundOver, s.Phase);
        int creditsBefore = s.Tanks[0].Credits;
        var res = s.BuyWeapon(0, WeaponId.HeavyMortar);
        Assert.True(res.Success);
        Assert.Equal(creditsBefore - 120, s.Tanks[0].Credits);

        // Insufficient funds check
        s.Tanks[0].Credits = 10;
        var fail = s.BuyWeapon(0, WeaponId.TacticalNuke);
        Assert.False(fail.Success);

        // Repair kit check
        s.Tanks[0].Credits = 200;
        var rep = s.BuyRepairKit(0);
        Assert.True(rep.Success);
        Assert.Equal(115, s.Tanks[0].MaxHp);
    }

    [Fact]
    public void MultiRoundMatch_ProducesWinnerSummaryOnMatchOver()
    {
        var s = CreateFlatArena(groundY: 380, totalRounds: 2);
        // Round 1 win for P1
        s.ApplyDamage(0, s.Tanks[1], 150);
        s.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        s.TeleportActiveTank(220f);
        StepUntilPhase(s, () => s.Phase == TurnPhase.RoundOver, 300);
        Assert.Equal(TurnPhase.RoundOver, s.Phase);

        s.ProceedToNextRound();
        Assert.Equal(2, s.CurrentRound);
        Assert.Equal(TurnPhase.Aiming, s.Phase);

        // Round 2 win for P1 (Round 2 alternates starter to P2, so let P2 pass turn via Teleport after damaging P2)
        s.Tanks[1].AddAmmo(WeaponId.Teleport, 1);
        Assert.True(s.TeleportActiveTank(740f));
        StepUntilPhase(s, () => s.Phase == TurnPhase.Aiming, 300);
        Assert.Equal(0, s.ActiveTankIndex);

        s.ApplyDamage(0, s.Tanks[1], 150);
        s.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        s.TeleportActiveTank(220f);
        StepUntilPhase(s, () => s.Phase == TurnPhase.MatchOver, 300);

        Assert.Equal(TurnPhase.MatchOver, s.Phase);
        Assert.NotNull(s.FinalSummary);
        Assert.Equal(0, s.FinalSummary!.WinnerTankId);
        Assert.Equal(2, s.FinalSummary.Standings[0].RoundWins);
    }

    [Fact]
    public void AiShotMemory_BracketsCloserOnSecondShotAgainstSameTarget()
    {
        var s = CreateFlatArena(groundY: 380, mode: GameMode.VsAi, seed: 303);
        s.Wind = 0f;
        var ai = s.Tanks[1];
        var target = s.Tanks[0]; // at X = 220

        // Simulate a short previous shot from AI (at X=740) toward player (at X=220): landed at X=340 -> missX = +120
        s.RecordAiShotResult(ai.Id, angleDeg: 135f, power: 58f, impactX: 340f);
        Assert.NotNull(ai.AiMemory);
        Assert.Equal(target.Id, ai.AiMemory!.TargetTankId);
        Assert.Equal(120f, ai.AiMemory.LastMissX, 0.5f);

        var bracketed = BallisticAi.ComputeShot(s, ai, AiDifficulty.Balistico, new Random(17));
        // Confirm the bracketed shot lands much closer than the previous 120px miss
        var sCheck = CreateFlatArena(groundY: 380, mode: GameMode.VsAi, seed: 303);
        sCheck.Bunkers.Clear();
        sCheck.Wind = 0f;
        // Advance turn from tank 0 to tank 1 via Teleport utility
        sCheck.Tanks[0].AddAmmo(WeaponId.Teleport, 1);
        sCheck.TeleportActiveTank(sCheck.Tanks[0].X);
        StepUntilPhase(sCheck, () => sCheck.Phase == TurnPhase.Aiming, 250);
        Assert.Equal(1, sCheck.ActiveTankIndex);
        sCheck.Wind = 0f;
        sCheck.SetAim(bracketed.AngleDeg, bracketed.Power);
        sCheck.SelectWeapon(WeaponId.StandardShell);
        sCheck.FireSelectedWeapon();
        StepUntilPhase(sCheck, () => sCheck.Projectiles.Count == 0, 500);
        float newMiss = MathF.Abs(sCheck.Explosions.Last().X - target.X);
        Assert.True(newMiss < MathF.Abs(ai.AiMemory.LastMissX) * 0.45f,
            $"Expected bracketed shot to improve over 120px miss, got {newMiss:0.0}px");
    }

    [Fact]
    public void Bunkers_SpawnDeterministicallyWithoutOverlappingTanks()
    {
        var a = new ScorchedSession(new MatchConfig(BiomeId: "alpino", Seed: 555, PlayerCount: 3));
        var b = new ScorchedSession(new MatchConfig(BiomeId: "alpino", Seed: 555, PlayerCount: 3));

        Assert.InRange(a.Bunkers.Count, 1, 3);
        Assert.Equal(a.Bunkers.Count, b.Bunkers.Count);
        for (int i = 0; i < a.Bunkers.Count; i++)
        {
            Assert.Equal(a.Bunkers[i], b.Bunkers[i]);
            foreach (var tank in a.Tanks)
            {
                Assert.True(MathF.Abs(a.Bunkers[i].X - tank.X) >= 50f,
                    $"Bunker {a.Bunkers[i].Id} too close to tank {tank.Id}");
            }
        }
    }

    [Fact]
    public void Bunker_TakesBlastDamageAndCollapsesWithBonus()
    {
        var s = CreateFlatArena(groundY: 380, mode: GameMode.Hotseat);
        s.Bunkers.Clear();
        s.Bunkers.Add(new BunkerStructure(1, 480f, 380f, 34f, 20f, 40, 40));
        int creditsBefore = s.Tanks[0].Credits;

        int destroyed = s.ApplyDamageToBunkers(0, 480f, 372f, 45f, 60f);
        Assert.Equal(1, destroyed);
        Assert.True(s.Bunkers[0].IsDestroyed);
        Assert.Equal(0, s.Bunkers[0].Hp);
        Assert.Equal(creditsBefore + 80, s.Tanks[0].Credits);
        Assert.NotEmpty(s.Explosions);
    }
}
