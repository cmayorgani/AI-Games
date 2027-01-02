namespace EagleLander.Simulation;

public sealed record GeneratedTerrain(
    IReadOnlyList<Vec2> Points,
    IReadOnlyList<LandingPad> Pads);

public static class TerrainGenerator
{
    public const double WorldWidth = 10000.0;
    public const double WorldHeight = 2800.0;
    public const double TerrainStep = 20.0;

    private static readonly double[] CandidateCenters =
    {
        900.0, 2150.0, 3400.0, 4700.0, 6000.0, 7300.0, 8600.0
    };

    public static GeneratedTerrain Generate(CelestialBody body, int seed)
    {
        var rng = new Random(seed);
        int padCount = rng.Next(3, 6); // 3 a 5 plataformas horizontales

        var selectedCenters = CandidateCenters
            .OrderBy(_ => rng.Next())
            .Take(padCount)
            .OrderBy(x => x)
            .ToArray();

        double oceanLevel = 2050.0;
        var padHeights = new Dictionary<double, double>();
        var padHalfWidths = new Dictionary<double, double>();
        var padMultipliers = new Dictionary<double, int>();

        for (int i = 0; i < selectedCenters.Length; i++)
        {
            double center = selectedCenters[i];
            int tier = rng.Next(0, 3); // 0=ancha(x1), 1=media(x2), 2=estrecha(x3)
            double baseHalfWidth = tier switch
            {
                0 => 115.0,
                1 => 86.0,
                _ => 64.0
            };
            double scaledHalfWidth = Math.Max(46.0, baseHalfWidth * body.PadWidthScale);
            int multiplier = tier switch
            {
                0 => 1,
                1 => 2,
                _ => 3
            };

            padHalfWidths[center] = scaledHalfWidth;
            padMultipliers[center] = multiplier;
            padHeights[center] = body.HasMovingBarge
                ? oceanLevel
                : (body.HasOcean ? oceanLevel - rng.Next(0, 40) : 1920.0 + rng.Next(-130, 120));
        }

        // Asegurar variedad real de multiplicadores si hay >= 3 pads
        if (selectedCenters.Length >= 3)
        {
            bool hasX1 = padMultipliers.Values.Any(m => m == 1);
            bool hasX3 = padMultipliers.Values.Any(m => m == 3);
            if (!hasX1)
            {
                double c = selectedCenters[0];
                padMultipliers[c] = 1;
                padHalfWidths[c] = Math.Max(70.0, 115.0 * body.PadWidthScale);
            }
            if (!hasX3)
            {
                double c = selectedCenters[^1];
                padMultipliers[c] = 3;
                padHalfWidths[c] = Math.Max(46.0, 64.0 * body.PadWidthScale);
            }
        }

        int anchorCount = (int)(WorldWidth / 200.0) + 3;
        var anchors = new double[anchorCount];
        for (int i = 0; i < anchorCount; i++)
        {
            if (body.HasMovingBarge)
            {
                anchors[i] = oceanLevel;
            }
            else if (body.HasOcean)
            {
                anchors[i] = 1940.0 + rng.Next(-150, 110);
            }
            else
            {
                anchors[i] = 1900.0 + rng.Next(-170, 150);
            }
        }

        int pointCount = (int)(WorldWidth / TerrainStep) + 1;
        var points = new List<Vec2>(pointCount);

        for (int idx = 0; idx < pointCount; idx++)
        {
            double x = idx * TerrainStep;
            double? padCenter = null;
            double flatMargin = 0.0;
            for (int p = 0; p < selectedCenters.Length; p++)
            {
                double c = selectedCenters[p];
                double margin = padHalfWidths[c] + 24.0;
                if (Math.Abs(x - c) <= margin)
                {
                    padCenter = c;
                    flatMargin = margin;
                    break;
                }
            }

            double y;
            if (padCenter.HasValue)
            {
                y = padHeights[padCenter.Value];
            }
            else if (body.HasMovingBarge)
            {
                y = oceanLevel;
            }
            else
            {
                int anchorIdx = Math.Clamp((int)(x / 200.0), 0, anchorCount - 2);
                double fraction = (x - anchorIdx * 200.0) / 200.0;
                double smooth = fraction * fraction * (3.0 - 2.0 * fraction);
                y = anchors[anchorIdx] + (anchors[anchorIdx + 1] - anchors[anchorIdx]) * smooth;

                // Pequeña rugosidad determinista lejos de pads (escalada por TerrainRoughness)
                double ripple = (Math.Sin(x * 0.031 + seed * 0.37) * 14.0 + Math.Cos(x * 0.073 - seed * 0.19) * 7.0) * body.TerrainRoughness;
                double nearestDist = selectedCenters.Min(c => Math.Abs(x - c) - (padHalfWidths[c] + 24.0));
                double blend = Math.Clamp(nearestDist / 140.0, 0.0, 1.0);
                y += ripple * blend;
                _ = flatMargin;
            }

            points.Add(new Vec2(x, Math.Clamp(y, 1450.0, WorldHeight - 250.0)));
        }

        var pads = new List<LandingPad>(selectedCenters.Length);
        for (int i = 0; i < selectedCenters.Length; i++)
        {
            double center = selectedCenters[i];
            double half = padHalfWidths[center];
            double y = SampleTerrain(points, center);
            pads.Add(new LandingPad
            {
                Index = i + 1,
                BaseX1 = center - half,
                BaseX2 = center + half,
                BaseY = y,
                X1 = center - half,
                X2 = center + half,
                Y = y,
                Multiplier = padMultipliers[center],
                IsMovingBarge = body.HasMovingBarge,
                MotionAmplitude = body.HasMovingBarge ? (120.0 + (i % 3) * 45.0) : 0.0,
                MotionFrequency = body.HasMovingBarge ? (0.45 + (i % 3) * 0.12) : 0.0,
                MotionPhase = i * 1.4
            });
        }

        return new GeneratedTerrain(points, pads);
    }

    public static double SampleTerrain(IReadOnlyList<Vec2> points, double x)
    {
        if (points.Count == 0)
        {
            return 1900.0;
        }
        double clamped = Math.Clamp(x, 0.0, WorldWidth);
        int index = Math.Clamp((int)(clamped / TerrainStep), 0, points.Count - 2);
        var p1 = points[index];
        var p2 = points[index + 1];
        double span = p2.X - p1.X;
        double fraction = span > 1e-9 ? (clamped - p1.X) / span : 0.0;
        return p1.Y + (p2.Y - p1.Y) * fraction;
    }
}
