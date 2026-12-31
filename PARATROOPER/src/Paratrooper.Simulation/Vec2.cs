namespace Paratrooper.Simulation;

public readonly record struct Vec2(double X, double Y)
{
    public static readonly Vec2 Zero = new(0.0, 0.0);

    public double LengthSquared => (X * X) + (Y * Y);
    public double Length => Math.Sqrt(LengthSquared);

    public Vec2 Normalized()
    {
        double len = Length;
        return len > 1e-9 ? new Vec2(X / len, Y / len) : Zero;
    }

    public static double Distance(Vec2 a, Vec2 b) => (a - b).Length;

    public static double DistanceSquared(Vec2 a, Vec2 b) => (a - b).LengthSquared;

    public static Vec2 FromAngleDegrees(double angleFromUpDegrees)
    {
        double rad = angleFromUpDegrees * (Math.PI / 180.0);
        return new Vec2(Math.Sin(rad), -Math.Cos(rad));
    }

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);
}
