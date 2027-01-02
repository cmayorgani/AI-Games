namespace ScorchedTanks.Simulation;

public static class SimulationConstants
{
    public const int TerrainWidth = 960;
    public const int TerrainHeight = 540;
    public const int BedrockFloorThickness = 6;
    public const float TankRadius = 11f;
    public const float TankHalfWidth = 13f;
    public const float TankHeight = 14f;
    public const float BarrelLength = 21f;
    public const float MinPower = 10f;
    public const float MaxPower = 100f;
    public const float PowerToSpeedScale = 4.6f;
    public const float BaseGravity = 210f;
    public const float WindToAccelScale = 4.8f;
    public const float MaxFuelPerTurn = 48f;
    public const float FixedMaxDt = 0.033f;
    public const int RepairKitPrice = 110;
    public const int RepairKitAmount = 35;
}

public enum TerrainMaterial : byte
{
    Empty = 0,
    Topsoil = 1,
    Earth = 2,
    Bedrock = 3,
    Scorched = 4
}

public enum TerrainProfile
{
    Dunes,
    Peaks,
    Craters,
    Calderas,
    Mesas,
    RollingHills,
    Terraces,
    HighRidge
}

public enum GameMode
{
    VsAi,
    Hotseat
}

public enum AiDifficulty
{
    Iniciado,
    Artillero,
    Balistico
}

public enum TurnPhase
{
    Aiming,
    ProjectileFlight,
    Settling,
    NextTurn,
    RoundOver,
    MatchOver
}

public enum WeaponCategory
{
    Ballistic,
    Utility
}

public enum WeaponId
{
    StandardShell,
    HeavyMortar,
    MirvCluster,
    BunkerBuster,
    Napalm,
    Roller,
    TacticalLaser,
    RailRifle,
    TacticalNuke,
    DeflectorShield,
    Parachute,
    Teleport
}

public enum PlayerEmblem
{
    Circle,
    Diamond,
    Triangle,
    Square
}

public enum GameEventKind
{
    CannonFire,
    MortarFire,
    LaserZap,
    RailCrack,
    MirvSplit,
    DirtRumble,
    Explosion,
    NuclearRumble,
    ShieldPing,
    TeleportHum,
    ParachuteDeploy,
    NapalmBurn,
    CashChime,
    RoundOver,
    MatchOver,
    UiAlert
}

public readonly record struct DirtyRect(int MinX, int MinY, int MaxX, int MaxY)
{
    public bool IsEmpty => MaxX < MinX || MaxY < MinY;
    public static DirtyRect Empty => new(int.MaxValue, int.MaxValue, -1, -1);

    public DirtyRect Union(int minX, int minY, int maxX, int maxY)
    {
        if (IsEmpty) return new DirtyRect(minX, minY, maxX, maxY);
        return new DirtyRect(
            Math.Min(MinX, minX),
            Math.Min(MinY, minY),
            Math.Max(MaxX, maxX),
            Math.Max(MaxY, maxY));
    }
}

public sealed record BiomeDef(
    string Id,
    string Name,
    string Description,
    float GravityMultiplier,
    float MaxWind,
    float WindVariance,
    TerrainProfile Profile,
    string SkyTopHex,
    string SkyMidHex,
    string SkyBottomHex,
    string TopsoilHex,
    string EarthLightHex,
    string EarthDarkHex,
    string BedrockHex,
    string ScorchedHex);

public sealed record WeaponDef(
    WeaponId Id,
    string Name,
    string ShortName,
    string Description,
    WeaponCategory Category,
    int Price,
    int PackSize,
    float BlastRadius,
    float CraterRadius,
    float MaxDamage,
    float SpeedMultiplier = 1f,
    float GravityScale = 1f,
    float WindScale = 1f,
    bool Unlimited = false);

public sealed record MatchConfig(
    GameMode Mode = GameMode.VsAi,
    int PlayerCount = 2,
    string BiomeId = "desierto",
    int TotalRounds = 3,
    AiDifficulty Difficulty = AiDifficulty.Artillero,
    int Seed = 1337,
    bool EnableTerrainSettling = false);

public sealed record AiShotSolution(
    float AngleDeg,
    float Power,
    WeaponId Weapon,
    float ExpectedErrorPx);

public sealed record AiShotMemory(
    float LastAngle,
    float LastPower,
    float LastMissX,
    int TargetTankId);

public sealed record BunkerStructure(
    int Id,
    float X,
    float Y,
    float Width,
    float Height,
    int Hp,
    int MaxHp)
{
    public bool IsDestroyed => Hp <= 0;
}

public sealed record SimulationEvent(
    GameEventKind Kind,
    float X,
    float Y,
    float Radius,
    string Message);

public sealed record ShopResult(bool Success, string Message);

public sealed record RoundSummary(
    int RoundNumber,
    int WinnerTankId,
    string WinnerName,
    bool IsDraw,
    IReadOnlyList<TankRoundAward> Awards);

public sealed record TankRoundAward(
    int TankId,
    string Name,
    int CreditsEarned,
    int DamageThisRound,
    int KillsThisRound,
    bool Survived);

public sealed record MatchSummary(
    int WinnerTankId,
    string WinnerName,
    int TotalRounds,
    IReadOnlyList<TankStanding> Standings);

public sealed record TankStanding(
    int Rank,
    int TankId,
    string Name,
    string ColorHex,
    PlayerEmblem Emblem,
    int RoundWins,
    int Score,
    int Kills,
    int TotalDamage,
    int Credits);

public sealed class TankState
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string ColorHex { get; init; } = "#3B82F6";
    public PlayerEmblem Emblem { get; init; }
    public bool IsAi { get; init; }

    public float X { get; set; }
    public float Y { get; set; }
    public float AngleDeg { get; set; } = 45f;
    public float Power { get; set; } = 58f;
    public float Fuel { get; set; } = SimulationConstants.MaxFuelPerTurn;

    public int Hp { get; set; } = 100;
    public int MaxHp { get; set; } = 100;
    public int ShieldHp { get; set; }
    public bool Alive { get; set; } = true;

    public bool IsFalling { get; set; }
    public float FallStartY { get; set; }
    public float FallVelocityY { get; set; }
    public bool ParachuteDeployed { get; set; }

    public int Credits { get; set; } = 220;
    public int Score { get; set; }
    public int Kills { get; set; }
    public int TotalDamage { get; set; }
    public int RoundWins { get; set; }
    public int RoundDamage { get; set; }
    public int RoundKills { get; set; }
    public int RoundCreditsEarned { get; set; }

    public WeaponId SelectedWeapon { get; set; } = WeaponId.StandardShell;
    public Dictionary<WeaponId, int> Inventory { get; } = new();
    public AiShotMemory? AiMemory { get; set; }

    public int ParachuteCount
    {
        get => GetAmmo(WeaponId.Parachute);
        set => Inventory[WeaponId.Parachute] = Math.Max(0, value);
    }

    public int GetAmmo(WeaponId id)
    {
        if (WeaponCatalog.Get(id).Unlimited) return -1;
        return Inventory.TryGetValue(id, out int count) ? count : 0;
    }

    public void AddAmmo(WeaponId id, int amount)
    {
        if (WeaponCatalog.Get(id).Unlimited || amount <= 0) return;
        Inventory[id] = GetAmmo(id) + amount;
    }

    public bool ConsumeAmmo(WeaponId id)
    {
        if (WeaponCatalog.Get(id).Unlimited) return true;
        int current = GetAmmo(id);
        if (current <= 0) return false;
        Inventory[id] = current - 1;
        return true;
    }
}

public sealed class ProjectileState
{
    public int Id { get; init; }
    public int OwnerTankId { get; init; }
    public WeaponId Weapon { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public float PrevX { get; set; }
    public float PrevY { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public bool IsSubmunition { get; init; }
    public bool HasSplit { get; set; }
    public bool IsTunneling { get; set; }
    public float TunnelDistance { get; set; }
    public float MaxTunnelDistance { get; init; }
    public bool IsRolling { get; set; }
    public float RollTime { get; set; }
    public float RollDirection { get; set; } = 1f;
    public float PiercedDistance { get; set; }
    public float MaxPierceDistance { get; init; }
    public float Age { get; set; }
    public bool Active { get; set; } = true;
    public List<(float X, float Y)> Trail { get; } = new();
}

public sealed class NapalmParticle
{
    public int OwnerTankId { get; init; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Vx { get; set; }
    public float Vy { get; set; }
    public float Life { get; set; }
    public float MaxLife { get; init; } = 2.8f;
    public float BurnTickAccum { get; set; }
    public bool Grounded { get; set; }
    public bool Active { get; set; } = true;
}

public sealed class ExplosionEffect
{
    public float X { get; init; }
    public float Y { get; init; }
    public float Radius { get; init; }
    public WeaponId Weapon { get; init; }
    public float Age { get; set; }
    public float Duration { get; init; } = 0.7f;
}

public sealed class LaserBeamEffect
{
    public float X1 { get; init; }
    public float Y1 { get; init; }
    public float X2 { get; init; }
    public float Y2 { get; init; }
    public float Age { get; set; }
    public float Duration { get; init; } = 0.52f;
}

public sealed class FloatingText
{
    public float X { get; set; }
    public float Y { get; set; }
    public string Text { get; init; } = "";
    public string ColorHex { get; init; } = "#FEF08A";
    public float Age { get; set; }
    public float Duration { get; init; } = 1.25f;
}
