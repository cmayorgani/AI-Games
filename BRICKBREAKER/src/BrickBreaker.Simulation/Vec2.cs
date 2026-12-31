namespace BrickBreaker.Simulation;

/// <summary>
/// Vector 2D inmutable de doble precisión para la simulación física pura a 120 Hz.
/// </summary>
public readonly struct Vec2 : IEquatable<Vec2>
{
    public double X { get; }
    public double Y { get; }

    public Vec2(double x, double y)
    {
        X = x;
        Y = y;
    }

    public static readonly Vec2 Zero = new(0.0, 0.0);
    public static readonly Vec2 UnitX = new(1.0, 0.0);
    public static readonly Vec2 UnitY = new(0.0, 1.0);

    public double LengthSquared => X * X + Y * Y;
    public double Length => Math.Sqrt(LengthSquared);

    public Vec2 Normalized()
    {
        double len = Length;
        return len > 1e-12 ? new Vec2(X / len, Y / len) : Zero;
    }

    public double Dot(Vec2 other) => X * other.X + Y * other.Y;
    public double Cross(Vec2 other) => X * other.Y - Y * other.X;
    public double DistanceTo(Vec2 other) => (other - this).Length;
    public double DistanceSquaredTo(Vec2 other) => (other - this).LengthSquared;

    public Vec2 Rotate(double radians)
    {
        double cos = Math.Cos(radians);
        double sin = Math.Sin(radians);
        return new Vec2(X * cos - Y * sin, X * sin + Y * cos);
    }

    public Vec2 ClampedLength(double maxLength)
    {
        double lenSq = LengthSquared;
        if (lenSq <= maxLength * maxLength || lenSq < 1e-18)
        {
            return this;
        }
        double scale = maxLength / Math.Sqrt(lenSq);
        return new Vec2(X * scale, Y * scale);
    }

    public static Vec2 Lerp(Vec2 a, Vec2 b, double t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 v) => new(-v.X, -v.Y);
    public static Vec2 operator *(Vec2 v, double s) => new(v.X * s, v.Y * s);
    public static Vec2 operator *(double s, Vec2 v) => new(v.X * s, v.Y * s);
    public static Vec2 operator /(Vec2 v, double s) => new(v.X / s, v.Y / s);

    public static bool operator ==(Vec2 a, Vec2 b) => a.Equals(b);
    public static bool operator !=(Vec2 a, Vec2 b) => !a.Equals(b);

    public bool Equals(Vec2 other) =>
        Math.Abs(X - other.X) <= 1e-12 && Math.Abs(Y - other.Y) <= 1e-12;

    public override bool Equals(object? obj) => obj is Vec2 other && Equals(other);
    public override int GetHashCode() => HashCode.Combine(X, Y);
    public override string ToString() => $"({X:0.###}, {Y:0.###})";
}
