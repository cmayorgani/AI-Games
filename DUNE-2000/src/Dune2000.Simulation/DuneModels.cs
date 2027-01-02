using System;
using System.Collections.Generic;

namespace Dune2000.Simulation;

public readonly record struct SimVec2(double X, double Y)
{
    public static readonly SimVec2 Zero = new(0.0, 0.0);

    public double LengthSquared => (X * X) + (Y * Y);
    public double Length => Math.Sqrt(LengthSquared);

    public double DistanceTo(SimVec2 other)
    {
        double dx = other.X - X;
        double dy = other.Y - Y;
        return Math.Sqrt((dx * dx) + (dy * dy));
    }

    public SimVec2 Normalized()
    {
        double len = Length;
        if (len <= 1e-9)
        {
            return Zero;
        }

        return new SimVec2(X / len, Y / len);
    }

    public SimVec2 Clamp(double minX, double maxX, double minY, double maxY) =>
        new(Math.Clamp(X, minX, maxX), Math.Clamp(Y, minY, maxY));

    public static SimVec2 operator +(SimVec2 a, SimVec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static SimVec2 operator -(SimVec2 a, SimVec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static SimVec2 operator *(SimVec2 a, double s) => new(a.X * s, a.Y * s);
    public static SimVec2 operator /(SimVec2 a, double s) => new(a.X / s, a.Y / s);
}

public enum HouseId
{
    Atreides,
    Harkonnen,
    Ordos
}

public enum TeamId
{
    Player,
    Enemy,
    Enemy2
}

public enum Difficulty
{
    Iniciado,
    Comandante,
    Emperador
}

public enum GameMode
{
    Skirmish,
    Campaign
}

public enum GameOutcome
{
    Playing,
    Victory,
    Defeat
}

public enum TerrainType
{
    Sand,
    Dunes,
    Rock,
    Concrete,
    SpiceLight,
    SpiceRich,
    Cliff
}

public enum FogState
{
    Unexplored,
    Explored,
    Visible
}

public enum UnitCategory
{
    Infantry,
    Vehicle,
    Air
}

public enum BuildingType
{
    ConstructionYard,
    ConcreteSlab,
    WindTrap,
    Refinery,
    SpiceSilo,
    Barracks,
    LightFactory,
    HeavyFactory,
    Outpost,
    GunTurret,
    RocketTurret,
    RepairPad,
    HighTechFactory,
    Starport,
    IxResearchCenter,
    Palace
}

public enum UnitType
{
    LightInfantry,
    Trooper,
    Engineer,
    Fremen,
    Saboteur,
    Harvester,
    Trike,
    StealthRaider,
    Quad,
    CombatTank,
    SiegeTank,
    MissileTank,
    SonicTank,
    Devastator,
    Deviator,
    Mcv,
    Carryall,
    Ornithopter
}

public enum UnitOrder
{
    Idle,
    Move,
    AttackMove,
    AttackTarget,
    Harvest,
    ReturnSpice,
    Capture,
    Sabotage
}

public enum HarvesterState
{
    Idle,
    SeekingSpice,
    Harvesting,
    ReturningToRefinery,
    Unloading,
    RescuedByCarryall
}

public enum WormState
{
    Patrolling,
    Alerted,
    Surfacing,
    Engulfing,
    Submerging
}

public enum SuperweaponType
{
    OrnithopterAirstrike,
    FremenSquad,
    DeathHandMissile,
    SaboteurDrop
}

public enum ProjectileType
{
    Bullet,
    CannonShell,
    Rocket,
    Plasma,
    SonicBeam,
    DeviatorGas,
    DeathHand
}

public enum PlacementStatus
{
    ValidConcrete,
    ValidBareRock,
    Invalid
}

public enum GameEventKind
{
    WeaponFire,
    SonicBeam,
    Explosion,
    BigExplosion,
    BuildingPlaced,
    BuildingDestroyed,
    BuildingCaptured,
    UnitTrained,
    HarvesterUnloaded,
    WormWarning,
    WormAttack,
    SuperweaponReady,
    SuperweaponLaunched,
    StarportDelivered,
    SpiceBloom,
    LowPower,
    UnitConverted,
    ErrorAlert
}

public sealed record HouseDef(
    HouseId Id,
    string Name,
    string ShortName,
    string Motto,
    string Description,
    string PrimaryHex,
    string AccentHex,
    string SpecialUnitLabel,
    string SuperweaponLabel,
    string BonusSummary,
    UnitType SpecialTank,
    UnitType LightScoutUnit,
    SuperweaponType PalaceWeapon,
    bool HasOrnithopterAirstrike,
    bool HasFremenBarracksUnit);

public sealed record BuildingDef(
    BuildingType Type,
    string Name,
    string ShortName,
    string RoleHint,
    int Width,
    int Height,
    int Cost,
    int MaxHp,
    int PowerDelta,
    double BuildTime,
    double SightRange,
    int SpiceStorage,
    double AttackRange,
    double AttackDamage,
    double AttackCooldown,
    ProjectileType Projectile,
    BuildingType[] RequiredBuildings,
    bool IsTurret = false,
    bool IsDefenseOnly = false);

public sealed record UnitDef(
    UnitType Type,
    string Name,
    string ShortName,
    string RoleHint,
    UnitCategory Category,
    int Cost,
    int MaxHp,
    double Speed,
    double SightRange,
    double AttackRange,
    double AttackDamage,
    double AttackCooldown,
    double SplashRadius,
    ProjectileType Projectile,
    double BuildTime,
    BuildingType ProducerBuilding,
    BuildingType[] ExtraRequirements,
    HouseId? HouseOnly = null,
    bool IsStealth = false,
    bool FriendlyFireLine = false,
    bool CanSelfDestruct = false,
    bool AppliesDeviation = false,
    bool CanCapture = false,
    bool CanSabotage = false,
    bool CanDeployMcv = false,
    int MaxCargo = 0,
    bool IsAircraft = false,
    bool AvailableInStarport = false,
    int StarportBasePrice = 0);

public sealed record MapDef(
    string Id,
    string Name,
    string Subtitle,
    int Width,
    int Height,
    int Seed,
    int PlayerSpawnX,
    int PlayerSpawnY,
    int EnemySpawnX,
    int EnemySpawnY,
    int InitialWormCount,
    int LayoutStyle);

public sealed record CampaignMissionDef(
    int Index,
    string Title,
    string Briefing,
    string ObjectiveText,
    string MapId,
    HouseId DefaultEnemyHouse,
    Difficulty Difficulty,
    int PlayerStartSolaris,
    int EnemyStartSolaris,
    int TargetSpiceGoal,
    bool StartWithBaseBuilt,
    int ExtraEnemyUnits,
    int WormCount);

public sealed record CommandResult(bool Success, string Message);

public sealed record PlacementEvaluation(PlacementStatus Status, string Reason);

public sealed record GameEvent(
    GameEventKind Kind,
    SimVec2 Position,
    TeamId? Team,
    string Message = "",
    double Magnitude = 1.0);

public sealed class TileCell
{
    public TerrainType Terrain { get; set; } = TerrainType.Sand;
    public int SpiceAmount { get; set; }
    public FogState Fog { get; set; } = FogState.Unexplored;
    public bool HasConcrete { get; set; }
    public int BuildingId { get; set; }
    public double Variation { get; set; }
}

public sealed class Building
{
    public int Id { get; init; }
    public BuildingType Type { get; init; }
    public TeamId Team { get; set; }
    public HouseId House { get; set; }
    public int TileX { get; init; }
    public int TileY { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public double Hp { get; set; }
    public double MaxHp { get; init; }
    public bool OnFullConcrete { get; set; }
    public bool IsRepairing { get; set; }
    public double AttackTimer { get; set; }
    public double FacingAngle { get; set; }
    public int RallyOffsetX { get; set; }
    public int RallyOffsetY { get; set; }
    public SimVec2? RallyPoint { get; set; }
    public double ErosionWarningAccum { get; set; }
    public double FlashTimer { get; set; }

    public SimVec2 Center => new(TileX + (Width * 0.5), TileY + (Height * 0.5));
    public bool IsAlive => Hp > 0.0;
}

public sealed class Unit
{
    public int Id { get; init; }
    public UnitType Type { get; init; }
    public TeamId Team { get; set; }
    public TeamId OriginalTeam { get; init; }
    public HouseId House { get; set; }
    public SimVec2 Position { get; set; }
    public double FacingAngle { get; set; }
    public double TurretAngle { get; set; }
    public double Hp { get; set; }
    public double MaxHp { get; init; }
    public UnitOrder Order { get; set; } = UnitOrder.Idle;
    public SimVec2 TargetPos { get; set; }
    public int TargetUnitId { get; set; }
    public int TargetBuildingId { get; set; }
    public double AttackTimer { get; set; }
    public double FlashTimer { get; set; }
    public double RevealTimer { get; set; }
    public bool IsSelected { get; set; }
    public bool HasSelfDestructed { get; set; }

    // Deviation (Ordos Deviator)
    public double ConversionTimer { get; set; }

    // Harvester
    public HarvesterState HarvesterState { get; set; } = HarvesterState.Idle;
    public double Cargo { get; set; }
    public SimVec2 LastSpicePos { get; set; }
    public int AssignedRefineryId { get; set; }
    public bool IsCarried { get; set; }

    // Carryall / Ornithopter
    public int CarryingUnitId { get; set; }
    public bool IsRescuing { get; set; }
    public bool IsStarportDelivery { get; set; }
    public List<UnitType> DeliveryPayload { get; } = new();
    public SimVec2 DropTarget { get; set; }
    public double AircraftLifeTimer { get; set; }
    public int BombDropsLeft { get; set; }
    public double BombDropTimer { get; set; }
    public double Altitude { get; set; }

    // Pathfinding (A*)
    public List<SimVec2> PathWaypoints { get; } = new();
    public int PathIndex { get; set; }
    public SimVec2 PathDest { get; set; }
    public int PathObstacleVersion { get; set; } = -1;
    public double PathRecalcCooldown { get; set; }
    public double StuckTimer { get; set; }
    public SimVec2 LastProgressPos { get; set; }

    public void ClearPath()
    {
        PathWaypoints.Clear();
        PathIndex = 0;
        PathObstacleVersion = -1;
    }

    public bool IsAlive => Hp > 0.0;
    public bool IsTemporarilyConverted => ConversionTimer > 0.0;
}

public sealed class Sandworm
{
    public int Id { get; init; }
    public SimVec2 Position { get; set; }
    public SimVec2 TargetPos { get; set; }
    public double Heading { get; set; }
    public WormState State { get; set; } = WormState.Patrolling;
    public double StateTimer { get; set; }
    public double AlertCooldown { get; set; }
    public int TargetUnitId { get; set; }
    public double SeismicPulse { get; set; }
    public double EmergeProgress { get; set; }
    public int PatrolIndex { get; set; }
    public int UnitsEaten { get; set; }
}

public sealed class Projectile
{
    public int Id { get; init; }
    public ProjectileType Type { get; init; }
    public TeamId Team { get; init; }
    public HouseId House { get; init; }
    public int SourceUnitId { get; init; }
    public SimVec2 StartPos { get; init; }
    public SimVec2 Position { get; set; }
    public SimVec2 TargetPos { get; init; }
    public double Speed { get; init; }
    public double Damage { get; init; }
    public double SplashRadius { get; init; }
    public double Age { get; set; }
    public double MaxAge { get; init; }
    public bool Done { get; set; }
    public int TargetUnitId { get; init; }
    public int TargetBuildingId { get; init; }
}

public sealed class VisualEffect
{
    public int Id { get; init; }
    public string Kind { get; init; } = "explosion";
    public SimVec2 Position { get; init; }
    public SimVec2 EndPosition { get; init; }
    public double Radius { get; init; }
    public double Age { get; set; }
    public double Duration { get; init; }
    public HouseId House { get; init; }
}

public sealed class ProductionItem
{
    public bool IsBuilding { get; init; }
    public BuildingType BuildingType { get; init; }
    public UnitType UnitType { get; init; }
    public int CostPaid { get; init; }
    public double Progress { get; set; }
    public double TotalTime { get; init; }
    public bool IsReady { get; set; }
}

public sealed class FactionState
{
    public TeamId Team { get; init; }
    public HouseId House { get; set; }
    public bool IsAi { get; set; }
    public double Solaris { get; set; }
    public int SiloCapacity { get; set; } = 500;
    public int PowerProduced { get; set; }
    public int PowerConsumed { get; set; }
    public bool HasOutpost { get; set; }
    public bool HasLowPower { get; set; }
    public bool RadarOnline { get; set; }
    public double LowPowerNoticeCooldown { get; set; }

    public ProductionItem? ActiveBuilding { get; set; }
    public BuildingType? ReadyBuilding { get; set; }
    public List<ProductionItem> InfantryQueue { get; } = new();
    public List<ProductionItem> LightQueue { get; } = new();
    public List<ProductionItem> HeavyQueue { get; } = new();
    public List<ProductionItem> HighTechQueue { get; } = new();

    public List<UnitType> StarportCart { get; } = new();
    public double StarportCooldown { get; set; }

    public double PalaceCharge { get; set; }
    public double PalaceChargeTime { get; set; } = 75.0;
    public bool PalaceReady => PalaceCharge >= PalaceChargeTime;

    public double AirstrikeCharge { get; set; }
    public double AirstrikeChargeTime { get; set; } = 50.0;
    public bool AirstrikeReady => AirstrikeCharge >= AirstrikeChargeTime;

    // Stats
    public int UnitsTrained { get; set; }
    public int UnitsLost { get; set; }
    public int BuildingsBuilt { get; set; }
    public int BuildingsLost { get; set; }
    public double SpiceHarvested { get; set; }
    public int SpiceOverflowLost { get; set; }
}
