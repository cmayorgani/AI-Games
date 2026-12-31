namespace RobotsWars.Simulation;

public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0, 0);

    public double LengthSquared => X * X + Y * Y;
    public double Length => Math.Sqrt(LengthSquared);

    public Vec2 Normalized()
    {
        double len = Length;
        return len <= 1e-9 ? Zero : new Vec2(X / len, Y / len);
    }

    public double DistanceTo(Vec2 other) => (this - other).Length;
    public double DistanceSquaredTo(Vec2 other) => (this - other).LengthSquared;
    public double Dot(Vec2 other) => X * other.X + Y * other.Y;

    public Vec2 Rotated(double radians)
    {
        double c = Math.Cos(radians);
        double s = Math.Sin(radians);
        return new Vec2(X * c - Y * s, X * s + Y * c);
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
    public static Vec2 operator *(double s, Vec2 a) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, double s) => new(a.X / s, a.Y / s);
}

public readonly record struct GridCoord(int X, int Y);
