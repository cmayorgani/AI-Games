namespace Asteroides.Simulation;

/// <summary>
/// Estado físico de la nave del jugador bajo inercia newtoniana 0G.
/// </summary>
public sealed class Ship
{
    public const float DefaultRadius = 18f;
    public const float DefaultShieldRegenSeconds = 14f;
    public const int DefaultLives = 3;

    public Vec2 Position { get; set; }
    public Vec2 Velocity { get; set; }
    public float FacingAngle { get; set; } = -MathF.PI * 0.5f;
    public Vec2 LastThrustDirection { get; set; } = Vec2.Up;
    public Vec2 ActiveThrust { get; set; } = Vec2.Zero;
    public bool Braking { get; set; }
    public float Radius { get; } = DefaultRadius;

    public bool ShieldActive { get; set; } = true;
    public float ShieldRegenTimer { get; set; }
    public float InvulnerabilityTimer { get; set; }
    public int Lives { get; set; } = DefaultLives;
    public float FireCooldownTimer { get; set; }

    public float DoubleShotTimer { get; set; }
    public float PiercingLaserTimer { get; set; }
    public bool HasDoubleShot => DoubleShotTimer > 0f;
    public bool HasPiercingLaser => PiercingLaserTimer > 0f;

    public bool IsInvulnerable => InvulnerabilityTimer > 0f;
    public bool IsThrusting => ActiveThrust.LengthSquared > 0.01f;

    public float ShieldRegenProgress => ShieldActive
        ? 1f
        : Math.Clamp(1f - ShieldRegenTimer / DefaultShieldRegenSeconds, 0f, 1f);

    public Ship(Vec2 startPosition)
    {
        Position = startPosition;
        Velocity = Vec2.Zero;
    }

    public void Reset(Vec2 startPosition, bool keepLives = false)
    {
        Position = startPosition;
        Velocity = Vec2.Zero;
        FacingAngle = -MathF.PI * 0.5f;
        LastThrustDirection = Vec2.Up;
        ActiveThrust = Vec2.Zero;
        Braking = false;
        ShieldActive = true;
        ShieldRegenTimer = 0f;
        InvulnerabilityTimer = 2.0f;
        FireCooldownTimer = 0f;
        DoubleShotTimer = 0f;
        PiercingLaserTimer = 0f;
        if (!keepLives)
        {
            Lives = DefaultLives;
        }
    }
}
