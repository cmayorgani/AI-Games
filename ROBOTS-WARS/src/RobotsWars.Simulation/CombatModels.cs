namespace RobotsWars.Simulation;

public enum CombatRulesMode
{
    Tactico,
    ClasicoArcade
}

public enum PaceMode
{
    Deliberado,
    Normal,
    Intenso
}

public enum WeaponKind
{
    Plasma,
    LaserPerforante,
    Dispersion,
    PulsoEmp
}

public enum PickupKind
{
    Reparacion,
    Arma,
    PulsoEmp
}

public enum ExitDirection
{
    North,
    South,
    East,
    West
}

public enum GameState
{
    Ready,
    Running,
    Paused,
    GameOver
}

public enum AudioEventKind
{
    PlayerPlasma,
    PlayerLaser,
    PlayerSpread,
    EmpPulse,
    EnemyShot,
    SniperTelegraph,
    ShieldCrack,
    HullHit,
    BarrierCrack,
    BarrierDestroy,
    EnemyDestroy,
    BossDestroy,
    Pickup,
    Dash,
    GateUnlock,
    RoomTransition,
    Overheat,
    GameOver
}

public sealed class Bullet
{
    public int Id { get; }
    public bool FromPlayer { get; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; }
    public double Radius { get; }
    public int Damage { get; }
    public WeaponKind Weapon { get; }
    public bool Piercing { get; }
    public double RemainingLife { get; set; }
    public HashSet<int> HitEnemyIds { get; } = new();

    public Bullet(
        int id,
        bool fromPlayer,
        Vec2 position,
        Vec2 velocity,
        double radius,
        int damage,
        WeaponKind weapon,
        bool piercing = false,
        double maxLife = 4.0)
    {
        Id = id;
        FromPlayer = fromPlayer;
        Position = position;
        Velocity = velocity;
        Radius = radius;
        Damage = damage;
        Weapon = weapon;
        Piercing = piercing;
        RemainingLife = maxLife;
    }
}

public sealed class Pickup
{
    public int Id { get; }
    public PickupKind Kind { get; }
    public WeaponKind? Weapon { get; }
    public Vec2 Position { get; }
    public double Radius { get; } = 0.36;
    public double RemainingLife { get; set; } = 16.0;
    public double PulsePhase { get; set; }

    public Pickup(int id, PickupKind kind, Vec2 position, WeaponKind? weapon = null)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Weapon = weapon;
    }
}

public sealed record ExplosionEvent(
    Vec2 Position,
    double MaxRadius,
    double Age,
    double Duration,
    bool IsEmp,
    string ColorHint = "orange")
{
    public double Progress => Math.Clamp(Age / Math.Max(0.01, Duration), 0.0, 1.0);
    public bool Finished => Age >= Duration;
}

public sealed record RoomRecord(
    GridCoord Coord,
    int RoomNumber,
    bool IsBossRoom,
    bool Cleared);

public sealed class PlayerState
{
    public const double DefaultRadius = 0.38;
    public const double DefaultShieldRecharge = 6.0;
    public const double DefaultDashDuration = 0.18;
    public const double DefaultDashCooldown = 2.0;
    public const double DefaultDashSpeed = 7.8;

    public Vec2 Position { get; set; } = new(12.5, 8.5);
    public Vec2 Velocity { get; set; }
    public Vec2 AimDir { get; set; } = new(1, 0);
    public double Radius { get; set; } = DefaultRadius;

    public int HullHp { get; set; } = 3;
    public int MaxHullHp { get; set; } = 3;
    public bool ShieldActive { get; set; } = true;
    public double ShieldRechargeTimer { get; set; }
    public double ShieldRechargeDuration { get; } = DefaultShieldRecharge;

    public double WeaponHeat { get; set; }
    public bool Overheated { get; set; }
    public double FireCooldown { get; set; }

    public WeaponKind ActiveWeapon { get; set; } = WeaponKind.Plasma;
    public HashSet<WeaponKind> UnlockedWeapons { get; } = new() { WeaponKind.Plasma };
    public Dictionary<WeaponKind, int> WeaponAmmo { get; } = new();
    public int EmpCharges { get; set; } = 1;

    public double DashTimer { get; set; }
    public double DashCooldown { get; set; }
    public double DashCooldownDuration { get; } = DefaultDashCooldown;
    public Vec2 DashDir { get; set; }
    public bool IsDashing => DashTimer > 0;

    public double InvulnerableTimer { get; set; }
    public double ElectricTickTimer { get; set; }
    public double AnimPhase { get; set; }

    public void ResetForNewRun(CombatRulesMode mode, Vec2 spawn)
    {
        Position = spawn;
        Velocity = Vec2.Zero;
        AimDir = new Vec2(1, 0);
        MaxHullHp = mode == CombatRulesMode.Tactico ? 3 : 1;
        HullHp = MaxHullHp;
        ShieldActive = mode == CombatRulesMode.Tactico;
        ShieldRechargeTimer = 0;
        WeaponHeat = 0;
        Overheated = false;
        FireCooldown = 0;
        ActiveWeapon = WeaponKind.Plasma;
        UnlockedWeapons.Clear();
        UnlockedWeapons.Add(WeaponKind.Plasma);
        WeaponAmmo.Clear();
        EmpCharges = mode == CombatRulesMode.Tactico ? 1 : 0;
        DashTimer = 0;
        DashCooldown = 0;
        InvulnerableTimer = 0.6;
        ElectricTickTimer = 0;
        AnimPhase = 0;
    }
}

public sealed record SessionSummary(
    int RoomsCleared,
    int TotalRoomsVisited,
    int Score,
    int TotalKills,
    IReadOnlyDictionary<EnemyKind, int> KillsByClass,
    int ShotsFired,
    int ShotsHit,
    double AccuracyPercent,
    int DamageTaken,
    int ShieldBlocks,
    int DashesUsed,
    int EmpPulsesUsed,
    int BossesDefeated,
    double ElapsedSeconds,
    string CauseOfDeath,
    CombatRulesMode RulesMode,
    PaceMode PaceMode,
    int Seed);

public static class CombatLabels
{
    public static double PaceMultiplier(PaceMode mode) => mode switch
    {
        PaceMode.Deliberado => 0.72,
        PaceMode.Normal => 1.0,
        PaceMode.Intenso => 1.28,
        _ => 1.0
    };

    public static string PaceName(PaceMode mode) => mode switch
    {
        PaceMode.Deliberado => "Deliberado",
        PaceMode.Normal => "Normal",
        PaceMode.Intenso => "Intenso",
        _ => mode.ToString()
    };

    public static string RulesName(CombatRulesMode mode) => mode switch
    {
        CombatRulesMode.Tactico => "Táctico (Casco + Escudo)",
        CombatRulesMode.ClasicoArcade => "Clásico Arcade (1 impacto)",
        _ => mode.ToString()
    };

    public static string WeaponName(WeaponKind weapon) => weapon switch
    {
        WeaponKind.Plasma => "Plasma",
        WeaponKind.LaserPerforante => "Láser Perforante",
        WeaponKind.Dispersion => "Dispersión",
        WeaponKind.PulsoEmp => "Pulso EMP",
        _ => weapon.ToString()
    };
}
