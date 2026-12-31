namespace F1.Simulation;

public readonly record struct TrackSample(
    Vec2 Position,
    Vec2 Tangent,
    Vec2 Normal,
    double Curvature,
    double ArcDistanceM,
    double NormalizedT);

public readonly record struct TrackProjection(
    double NormalizedT,
    double LateralOffsetM,
    Vec2 ClosestPoint,
    Vec2 Tangent,
    Vec2 Normal,
    double Curvature,
    int SegmentIndex);

/// <summary>
/// Spline Catmull-Rom cerrado remuestreado uniformemente por longitud de arco.
/// </summary>
public sealed class TrackSpline
{
    public IReadOnlyList<Vec2> ControlPoints { get; }
    public IReadOnlyList<TrackSample> Samples { get; }
    public double TotalLengthM { get; }

    public TrackSpline(IReadOnlyList<Vec2> controlPoints, int sampleCount = 320, double? targetLengthM = null)
    {
        if (controlPoints.Count < 4)
        {
            throw new ArgumentException("Un circuito cerrado requiere al menos 4 puntos de control.", nameof(controlPoints));
        }

        ControlPoints = controlPoints.ToArray();
        sampleCount = Math.Max(64, sampleCount);

        // Sobremuestreo denso para construir la tabla acumulada de longitud de arco.
        int denseCount = Math.Max(sampleCount * 8, controlPoints.Count * 40);
        var densePoints = new Vec2[denseCount];
        var cumLen = new double[denseCount + 1];

        for (int i = 0; i < denseCount; i++)
        {
            double u = (double)i / denseCount * controlPoints.Count;
            densePoints[i] = EvaluateCatmullRom(controlPoints, u);
        }

        cumLen[0] = 0.0;
        for (int i = 1; i <= denseCount; i++)
        {
            var a = densePoints[i - 1];
            var b = densePoints[i % denseCount];
            cumLen[i] = cumLen[i - 1] + a.DistanceTo(b);
        }

        double rawLength = cumLen[denseCount];
        if (rawLength <= 1e-6)
        {
            throw new InvalidOperationException("El spline del circuito es degenerado (longitud nula).");
        }

        double scale = targetLengthM.HasValue && targetLengthM.Value > 0 ? targetLengthM.Value / rawLength : 1.0;
        if (Math.Abs(scale - 1.0) > 1e-6)
        {
            var scaledControl = new Vec2[controlPoints.Count];
            for (int i = 0; i < controlPoints.Count; i++)
            {
                scaledControl[i] = controlPoints[i] * scale;
            }
            ControlPoints = scaledControl;
            for (int i = 0; i < denseCount; i++)
            {
                densePoints[i] *= scale;
            }
            for (int i = 0; i <= denseCount; i++)
            {
                cumLen[i] *= scale;
            }
        }

        TotalLengthM = cumLen[denseCount];
        var uniformPositions = new Vec2[sampleCount];

        int searchIdx = 0;
        for (int i = 0; i < sampleCount; i++)
        {
            double targetDist = (double)i / sampleCount * TotalLengthM;
            while (searchIdx < denseCount - 1 && cumLen[searchIdx + 1] < targetDist)
            {
                searchIdx++;
            }

            double d0 = cumLen[searchIdx];
            double d1 = cumLen[searchIdx + 1];
            double frac = d1 > d0 ? (targetDist - d0) / (d1 - d0) : 0.0;
            uniformPositions[i] = Vec2.Lerp(densePoints[searchIdx], densePoints[(searchIdx + 1) % denseCount], frac);
        }

        double segLen = TotalLengthM / sampleCount;
        var samples = new TrackSample[sampleCount];
        for (int i = 0; i < sampleCount; i++)
        {
            var prev = uniformPositions[(i - 1 + sampleCount) % sampleCount];
            var curr = uniformPositions[i];
            var next = uniformPositions[(i + 1) % sampleCount];

            var tVec = next - prev;
            var tangent = tVec.Normalized();
            if (tangent.LengthSquared < 1e-6)
            {
                tangent = new Vec2(1, 0);
            }
            var normal = tangent.PerpRight; // Derecha respecto a la dirección de marcha

            var d1 = (curr - prev).Normalized();
            var d2 = (next - curr).Normalized();
            double cross = d1.Cross(d2);
            double dot = Math.Clamp(d1.Dot(d2), -1.0, 1.0);
            double angleChange = Math.Atan2(cross, dot);
            double curvature = segLen > 1e-6 ? angleChange / segLen : 0.0;

            samples[i] = new TrackSample(
                Position: curr,
                Tangent: tangent,
                Normal: normal,
                Curvature: curvature,
                ArcDistanceM: i * segLen,
                NormalizedT: (double)i / sampleCount);
        }

        Samples = samples;
    }

    public static double WrapT(double t)
    {
        double wrapped = t % 1.0;
        return wrapped < 0.0 ? wrapped + 1.0 : wrapped;
    }

    public static double ForwardDeltaT(double fromT, double toT)
    {
        double diff = WrapT(toT) - WrapT(fromT);
        if (diff < 0.0)
        {
            diff += 1.0;
        }
        return diff;
    }

    public TrackSample SampleAt(double normalizedT)
    {
        double t = WrapT(normalizedT);
        int n = Samples.Count;
        double f = t * n;
        int i0 = (int)Math.Floor(f) % n;
        int i1 = (i0 + 1) % n;
        double alpha = f - Math.Floor(f);

        var a = Samples[i0];
        var b = Samples[i1];
        var pos = Vec2.Lerp(a.Position, b.Position, alpha);
        var tangent = Vec2.Lerp(a.Tangent, b.Tangent, alpha).Normalized();
        if (tangent.LengthSquared < 1e-6)
        {
            tangent = a.Tangent;
        }
        var normal = tangent.PerpRight;
        double curvature = a.Curvature + (b.Curvature - a.Curvature) * alpha;
        return new TrackSample(pos, tangent, normal, curvature, t * TotalLengthM, t);
    }

    public TrackProjection ProjectPoint(Vec2 point)
    {
        int n = Samples.Count;
        double bestDistSq = double.MaxValue;
        int bestIdx = 0;
        double bestAlpha = 0.0;
        Vec2 bestClosest = Samples[0].Position;

        for (int i = 0; i < n; i++)
        {
            var a = Samples[i].Position;
            var b = Samples[(i + 1) % n].Position;
            var ab = b - a;
            double abLenSq = ab.LengthSquared;
            double alpha = abLenSq > 1e-12 ? Math.Clamp((point - a).Dot(ab) / abLenSq, 0.0, 1.0) : 0.0;
            var closest = a + ab * alpha;
            double dSq = point.DistanceSquaredTo(closest);
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                bestIdx = i;
                bestAlpha = alpha;
                bestClosest = closest;
            }
        }

        double normalizedT = WrapT((bestIdx + bestAlpha) / n);
        var sample = SampleAt(normalizedT);
        double lateral = (point - bestClosest).Dot(sample.Normal);

        return new TrackProjection(
            NormalizedT: normalizedT,
            LateralOffsetM: lateral,
            ClosestPoint: bestClosest,
            Tangent: sample.Tangent,
            Normal: sample.Normal,
            Curvature: sample.Curvature,
            SegmentIndex: bestIdx);
    }

    public Vec2 PointAtOffset(double normalizedT, double lateralOffsetM)
    {
        var s = SampleAt(normalizedT);
        return s.Position + s.Normal * lateralOffsetM;
    }

    public double DistanceAlongTrackM(double fromT, double toT) => ForwardDeltaT(fromT, toT) * TotalLengthM;

    public (Vec2 Min, Vec2 Max) ComputeBounds()
    {
        double minX = double.MaxValue, minY = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue;
        for (int i = 0; i < Samples.Count; i++)
        {
            var p = Samples[i].Position;
            if (p.X < minX) minX = p.X;
            if (p.Y < minY) minY = p.Y;
            if (p.X > maxX) maxX = p.X;
            if (p.Y > maxY) maxY = p.Y;
        }
        return (new Vec2(minX, minY), new Vec2(maxX, maxY));
    }

    private static Vec2 EvaluateCatmullRom(IReadOnlyList<Vec2> pts, double u)
    {
        int n = pts.Count;
        int seg = ((int)Math.Floor(u) % n + n) % n;
        double t = u - Math.Floor(u);

        var p0 = pts[(seg - 1 + n) % n];
        var p1 = pts[seg];
        var p2 = pts[(seg + 1) % n];
        var p3 = pts[(seg + 2) % n];

        double t2 = t * t;
        double t3 = t2 * t;

        double x = 0.5 * (
            (2.0 * p1.X) +
            (-p0.X + p2.X) * t +
            (2.0 * p0.X - 5.0 * p1.X + 4.0 * p2.X - p3.X) * t2 +
            (-p0.X + 3.0 * p1.X - 3.0 * p2.X + p3.X) * t3);
        double y = 0.5 * (
            (2.0 * p1.Y) +
            (-p0.Y + p2.Y) * t +
            (2.0 * p0.Y - 5.0 * p1.Y + 4.0 * p2.Y - p3.Y) * t2 +
            (-p0.Y + 3.0 * p1.Y - 3.0 * p2.Y + p3.Y) * t3);

        return new Vec2(x, y);
    }
}
