namespace Asteroides.Simulation;

/// <summary>
/// Vector 2D inmutable para física newtoniana 0G y geometría toroidal.
/// </summary>
public readonly record struct Vec2(float X, float Y)
{
    public static readonly Vec2 Zero = new(0f, 0f);
    public static readonly Vec2 Right = new(1f, 0f);
    public static readonly Vec2 Left = new(-1f, 0f);
    public static readonly Vec2 Up = new(0f, -1f);
    public static readonly Vec2 Down = new(0f, 1f);

    public float LengthSquared => X * X + Y * Y;
    public float Length => MathF.Sqrt(LengthSquared);

    public Vec2 Normalized()
    {
        float len = Length;
        return len > 1e-6f ? new Vec2(X / len, Y / len) : Zero;
    }

    public float Angle => MathF.Atan2(Y, X);

    public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Y * b.Y;

    public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

    public static Vec2 FromAngle(float radians, float magnitude = 1f) =>
        new(MathF.Cos(radians) * magnitude, MathF.Sin(radians) * magnitude);

    public Vec2 Rotate(float radians)
    {
        float c = MathF.Cos(radians);
        float s = MathF.Sin(radians);
        return new Vec2(X * c - Y * s, X * s + Y * c);
    }

    public Vec2 Perpendicular() => new(-Y, X);

    public static Vec2 ClampLength(Vec2 v, float maxLength)
    {
        float lenSq = v.LengthSquared;
        if (lenSq <= maxLength * maxLength)
        {
            return v;
        }
        float inv = maxLength / MathF.Sqrt(lenSq);
        return new Vec2(v.X * inv, v.Y * inv);
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(float s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, float s) => new(a.X / s, a.Y / s);
}
