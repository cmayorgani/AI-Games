namespace Asteroides.Simulation;

public enum AsteroidSize
{
    Colosal,
    Grande,
    Mediano,
    Pequeno
}

public enum AsteroidKind
{
    Rocoso,
    Metalico,
    Helado,
    Volatil
}

public enum PowerUpKind
{
    DobleDisparo,
    LaserPerforante,
    EscudoExtra,
    PulsoChoque
}

public enum GameMode
{
    Oleadas,
    Infinito,
    Practica
}

public enum AudioEventKind
{
    Laser,
    ExplosionPequena,
    ExplosionMediana,
    ExplosionGrande,
    ExplosionVolatil,
    MetalHit,
    ShieldHit,
    ShipDestroyed,
    PowerUp,
    Pulse,
    WaveCleared,
    WaveStart
}

public sealed record AudioEvent(AudioEventKind Kind, float Intensity = 1f);

public sealed class Asteroid
{
    public int Id { get; }
    public AsteroidSize Size { get; }
    public AsteroidKind Kind { get; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public float Rotation { get; set; }
    public float AngularVelocity { get; set; }
    public float Radius { get; }
    public float Mass { get; }
    public int MaxHp { get; }
    public int Hp { get; set; }
    public int BaseScore { get; }
    public int ShapeSeed { get; }
    public float PulsePhase { get; set; }
    public bool Alive { get; set; } = true;
    public IReadOnlyList<Vec2> VertexOffsets { get; }
    public List<Vec2> IceTrail { get; } = new();

    public float DamageRatio => MaxHp <= 0 ? 1f : Math.Clamp(1f - (float)Hp / MaxHp, 0f, 1f);

    public Asteroid(
        int id,
        AsteroidSize size,
        AsteroidKind kind,
        Vec2 position,
        Vec2 velocity,
        float rotation,
        float angularVelocity,
        int shapeSeed)
    {
        Id = id;
        Size = size;
        Kind = kind;
        Position = position;
        Velocity = velocity;
        Rotation = rotation;
        AngularVelocity = angularVelocity;
        ShapeSeed = shapeSeed;

        (Radius, Mass, BaseScore) = size switch
        {
            AsteroidSize.Colosal => (78f, 8f, 250),
            AsteroidSize.Grande => (52f, 4f, 120),
            AsteroidSize.Mediano => (30f, 2f, 60),
            _ => (16f, 1f, 30)
        };

        MaxHp = kind == AsteroidKind.Metalico
            ? size switch
            {
                AsteroidSize.Colosal => 4,
                AsteroidSize.Grande => 3,
                AsteroidSize.Mediano => 2,
                _ => 2
            }
            : 1;
        Hp = MaxHp;

        VertexOffsets = BuildPolygonOffsets(shapeSeed, size);
    }

    public AsteroidSize? NextSize => Size switch
    {
        AsteroidSize.Colosal => AsteroidSize.Grande,
        AsteroidSize.Grande => AsteroidSize.Mediano,
        AsteroidSize.Mediano => AsteroidSize.Pequeno,
        _ => null
    };

    private static Vec2[] BuildPolygonOffsets(int seed, AsteroidSize size)
    {
        var rng = new Random(seed);
        int vertices = size switch
        {
            AsteroidSize.Colosal => 14,
            AsteroidSize.Grande => 12,
            AsteroidSize.Mediano => 10,
            _ => 8
        };

        var pts = new Vec2[vertices];
        for (int i = 0; i < vertices; i++)
        {
            float baseAngle = i / (float)vertices * MathF.Tau;
            float jitterAngle = ((float)rng.NextDouble() - 0.5f) * (MathF.Tau / vertices) * 0.25f;
            float radialFactor = 0.76f + (float)rng.NextDouble() * 0.36f;
            pts[i] = Vec2.FromAngle(baseAngle + jitterAngle, radialFactor);
        }
        return pts;
    }
}

public sealed class PowerUp
{
    public int Id { get; }
    public PowerUpKind Kind { get; }
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public float RemainingLifetime { get; set; }
    public float Radius { get; } = 18f;
    public float PulsePhase { get; set; }
    public bool Alive { get; set; } = true;

    public PowerUp(int id, PowerUpKind kind, Vec2 position, Vec2 velocity, float lifetime = 14f)
    {
        Id = id;
        Kind = kind;
        Position = position;
        Velocity = velocity;
        RemainingLifetime = lifetime;
    }
}

public sealed class ExplosionEvent
{
    public Vec2 Position { get; }
    public float Radius { get; set; }
    public float MaxRadius { get; }
    public float Age { get; set; }
    public float Duration { get; }
    public AsteroidKind? Kind { get; }
    public bool IsShockwave { get; }
    public bool IsPulse { get; }

    public float Progress => Math.Clamp(Age / Math.Max(0.001f, Duration), 0f, 1f);
    public bool Finished => Age >= Duration;

    public ExplosionEvent(
        Vec2 position,
        float maxRadius,
        float duration,
        AsteroidKind? kind = null,
        bool isShockwave = false,
        bool isPulse = false)
    {
        Position = position;
        MaxRadius = maxRadius;
        Radius = isShockwave ? 12f : maxRadius * 0.2f;
        Duration = duration;
        Kind = kind;
        IsShockwave = isShockwave;
        IsPulse = isPulse;
    }
}

public sealed class DebrisParticle
{
    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public float Rotation { get; set; }
    public float AngularVelocity { get; set; }
    public float Age { get; set; }
    public float Duration { get; }
    public float Size { get; }
    public AsteroidKind? Kind { get; }
    public bool IsSpark { get; }

    public float Alpha => Math.Clamp(1f - Age / Math.Max(0.001f, Duration), 0f, 1f);
    public bool Finished => Age >= Duration;

    public DebrisParticle(
        Vec2 position,
        Vec2 velocity,
        float rotation,
        float angularVelocity,
        float duration,
        float size,
        AsteroidKind? kind = null,
        bool isSpark = false)
    {
        Position = position;
        Velocity = velocity;
        Rotation = rotation;
        AngularVelocity = angularVelocity;
        Duration = duration;
        Size = size;
        Kind = kind;
        IsSpark = isSpark;
    }
}

public sealed record SessionSummary(
    GameMode Mode,
    int Seed,
    int Score,
    int HighScore,
    bool IsNewHighScore,
    int WaveReached,
    int WavesCleared,
    int AsteroidsDestroyed,
    int ShotsFired,
    int ShotsHit,
    int MaxCombo,
    int ChainReactions,
    float ElapsedSeconds)
{
    public float AccuracyPercent => ShotsFired == 0 ? 0f : Math.Clamp(ShotsHit * 100f / ShotsFired, 0f, 100f);
}
