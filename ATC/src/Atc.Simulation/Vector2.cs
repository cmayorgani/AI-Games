namespace Atc.Simulation;

public readonly record struct Vector2(double X, double Y)
{
    public static Vector2 Zero => new(0, 0);

    public static Vector2 operator +(Vector2 left, Vector2 right) =>
        new(left.X + right.X, left.Y + right.Y);

    public static Vector2 operator -(Vector2 left, Vector2 right) =>
        new(left.X - right.X, left.Y - right.Y);

    public static Vector2 operator *(Vector2 value, double scalar) =>
        new(value.X * scalar, value.Y * scalar);

    public static Vector2 operator *(double scalar, Vector2 value) =>
        new(value.X * scalar, value.Y * scalar);

    public double LengthSquared => X * X + Y * Y;

    public double Length => Math.Sqrt(LengthSquared);

    public double DistanceTo(Vector2 other) => (this - other).Length;

    public Vector2 Normalized()
    {
        double length = Length;
        return length > 1e-9 ? new Vector2(X / length, Y / length) : Zero;
    }

    public static double Dot(Vector2 left, Vector2 right) =>
        left.X * right.X + left.Y * right.Y;

    /// <summary>
    /// Convierte un rumbo (0 = Norte/-Y, 90 = Este/+X) a un vector 2D.
    /// </summary>
    public static Vector2 FromHeading(double headingDegrees, double length = 1.0)
    {
        double radians = headingDegrees * Math.PI / 180.0;
        return new Vector2(Math.Sin(radians) * length, -Math.Cos(radians) * length);
    }

    /// <summary>
    /// Obtiene el rumbo [0, 360) desde un vector 2D donde Norte es -Y y Este es +X.
    /// </summary>
    public double ToHeadingDegrees()
    {
        double angle = Math.Atan2(X, -Y) * 180.0 / Math.PI;
        return NormalizeDegrees(angle);
    }

    public static double NormalizeDegrees(double degrees)
    {
        double result = degrees % 360.0;
        return result < 0 ? result + 360.0 : result;
    }

    /// <summary>
    /// Diferencia angular firmada más corta [-180, 180] desde from hacia to.
    /// </summary>
    public static double ShortestAngleDelta(double fromDegrees, double toDegrees)
    {
        double delta = NormalizeDegrees(toDegrees - fromDegrees);
        return delta > 180.0 ? delta - 360.0 : delta;
    }
}
