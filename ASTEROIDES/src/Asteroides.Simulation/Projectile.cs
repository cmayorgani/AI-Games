namespace Asteroides.Simulation;

/// <summary>
/// Proyectil láser disparado desde la nave.
/// </summary>
public sealed class Projectile
{
    public int Id { get; }
    public Vec2 Position { get; set; }
    public Vec2 PreviousPosition { get; set; }
    public Vec2 Velocity { get; }
    public float RemainingLifetime { get; set; }
    public bool Piercing { get; }
    public bool Alive { get; set; } = true;
    public bool HitSomething { get; set; }
    public float Radius { get; }
    public HashSet<int> HitAsteroidIds { get; } = new();

    public Projectile(
        int id,
        Vec2 position,
        Vec2 velocity,
        float lifetime = 1.25f,
        bool piercing = false,
        float radius = 4f)
    {
        Id = id;
        Position = position;
        PreviousPosition = position;
        Velocity = velocity;
        RemainingLifetime = lifetime;
        Piercing = piercing;
        Radius = radius;
    }
}
