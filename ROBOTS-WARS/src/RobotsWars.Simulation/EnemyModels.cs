namespace RobotsWars.Simulation;

public enum EnemyKind
{
    Scout,
    Trooper,
    Heavy,
    Sniper,
    EmpDrone,
    SectorBoss
}

public sealed class Enemy
{
    public const double SniperTelegraphDurationSeconds = 1.2;

    public int Id { get; }
    public EnemyKind Kind { get; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public Vec2 Facing { get; set; } = new(1, 0);
    public double Radius { get; }
    public int Hp { get; set; }
    public int MaxHp { get; }
    public double Speed { get; }
    public double FireInterval { get; }
    public double FireCooldown { get; set; }
    public double ProjectileSpeed { get; }
    public int ScoreValue { get; }
    public double StunTimer { get; set; }
    public double AnimPhase { get; set; }
    public bool IsBoss => Kind == EnemyKind.SectorBoss;
    public bool IsStunned => StunTimer > 0;
    public bool IsAlive => Hp > 0;

    // Telegraph láser para Sniper (1.2 s)
    public bool IsTelegraphing { get; set; }
    public double TelegraphTimer { get; set; }
    public double TelegraphDuration { get; } = SniperTelegraphDurationSeconds;
    public Vec2 TelegraphTarget { get; set; }

    // Sub-torretas destructibles del jefe de sector
    public int TurretHp { get; set; }
    public int MaxTurretHp { get; }
    public bool TurretsActive => IsBoss && TurretHp > 0;
    public double TurretAngle { get; set; }

    public Enemy(
        int id,
        EnemyKind kind,
        Vec2 position,
        double radius,
        int maxHp,
        double speed,
        double fireInterval,
        double projectileSpeed,
        int scoreValue,
        double initialCooldown,
        int maxTurretHp = 0)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Radius = radius;
        MaxHp = maxHp;
        Hp = maxHp;
        Speed = speed;
        FireInterval = fireInterval;
        ProjectileSpeed = projectileSpeed;
        ScoreValue = scoreValue;
        FireCooldown = initialCooldown;
        MaxTurretHp = maxTurretHp;
        TurretHp = maxTurretHp;
    }

    public static Enemy Create(int id, EnemyKind kind, Vec2 position, double initialCooldownOffset = 0.0)
    {
        return kind switch
        {
            EnemyKind.Scout => new Enemy(
                id, kind, position,
                radius: 0.34, maxHp: 1, speed: 1.95,
                fireInterval: 2.5, projectileSpeed: 3.8,
                scoreValue: 120, initialCooldown: 0.9 + initialCooldownOffset),

            EnemyKind.Trooper => new Enemy(
                id, kind, position,
                radius: 0.40, maxHp: 2, speed: 1.35,
                fireInterval: 2.2, projectileSpeed: 3.4,
                scoreValue: 180, initialCooldown: 1.1 + initialCooldownOffset),

            EnemyKind.Heavy => new Enemy(
                id, kind, position,
                radius: 0.50, maxHp: 4, speed: 0.85,
                fireInterval: 2.8, projectileSpeed: 3.0,
                scoreValue: 320, initialCooldown: 1.3 + initialCooldownOffset),

            EnemyKind.Sniper => new Enemy(
                id, kind, position,
                radius: 0.38, maxHp: 2, speed: 0.95,
                fireInterval: 3.2, projectileSpeed: 6.8,
                scoreValue: 260, initialCooldown: 1.2 + initialCooldownOffset),

            EnemyKind.EmpDrone => new Enemy(
                id, kind, position,
                radius: 0.34, maxHp: 1, speed: 1.55,
                fireInterval: 3.0, projectileSpeed: 3.2,
                scoreValue: 220, initialCooldown: 1.5 + initialCooldownOffset),

            EnemyKind.SectorBoss => new Enemy(
                id, kind, position,
                radius: 0.85, maxHp: 18, speed: 0.68,
                fireInterval: 1.9, projectileSpeed: 4.0,
                scoreValue: 1500, initialCooldown: 1.1 + initialCooldownOffset,
                maxTurretHp: 6),

            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Clase de enemigo desconocida.")
        };
    }

    public static string DisplayName(EnemyKind kind) => kind switch
    {
        EnemyKind.Scout => "Explorador",
        EnemyKind.Trooper => "Soldado",
        EnemyKind.Heavy => "Blindado",
        EnemyKind.Sniper => "Francotirador",
        EnemyKind.EmpDrone => "Dron EMP",
        EnemyKind.SectorBoss => "Jefe de Sector",
        _ => kind.ToString()
    };
}
