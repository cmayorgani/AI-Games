namespace AirlineTycoon.Simulation;

public readonly record struct SimVec2(float X, float Y);

public readonly record struct GeoPoint(double LonDeg, double LatDeg);

public enum RouteVisualTier
{
    SinAvion,
    Perdidas,
    Limite,
    Rentable,
    MuyRentable
}

public sealed record ContinentPolygon(string Name, IReadOnlyList<GeoPoint> Points);

public readonly record struct LabelBox(float X, float Y, float Width, float Height)
{
    public bool Overlaps(LabelBox other, float padding = 2f) =>
        X - padding < other.X + other.Width &&
        X + Width + padding > other.X &&
        Y - padding < other.Y + other.Height &&
        Y + Height + padding > other.Y;
}

public static class GeoMath
{
    // Miller cylindrical limits: lat from -60° (Antarctica excluded for aviation clarity) to +78°
    public const double MinLatDeg = -60.0;
    public const double MaxLatDeg = 78.0;
    private static readonly double MinMillerY = RawMillerY(MinLatDeg);
    private static readonly double MaxMillerY = RawMillerY(MaxLatDeg);

    private static double RawMillerY(double latDeg)
    {
        double clamped = Math.Clamp(latDeg, -85.0, 85.0);
        double rad = clamped * Math.PI / 180.0;
        return 1.25 * Math.Log(Math.Tan((Math.PI / 4.0) + (0.4 * rad)));
    }

    /// <summary>
    /// Proyección cilíndrica de Miller normalizada a [0..1] en X e Y (Y=0 norte, Y=1 sur).
    /// </summary>
    public static SimVec2 ProjectMiller(double lonDeg, double latDeg)
    {
        double wrappedLon = WrapLon180(lonDeg);
        float u = (float)((wrappedLon + 180.0) / 360.0);
        double my = RawMillerY(latDeg);
        float v = (float)((MaxMillerY - my) / (MaxMillerY - MinMillerY));
        return new SimVec2(u, v);
    }

    /// <summary>
    /// Inversa de la proyección de Miller desde coordenadas normalizadas [0..1].
    /// </summary>
    public static GeoPoint UnprojectMiller(double u, double v)
    {
        double lon = (u * 360.0) - 180.0;
        double my = MaxMillerY - (v * (MaxMillerY - MinMillerY));
        double latRad = 2.5 * (Math.Atan(Math.Exp(0.8 * my)) - (Math.PI / 4.0));
        double lat = latRad * 180.0 / Math.PI;
        return new GeoPoint(WrapLon180(lon), Math.Clamp(lat, -85.0, 85.0));
    }

    public static double WrapLon180(double lonDeg)
    {
        double x = (lonDeg + 180.0) % 360.0;
        if (x < 0.0) x += 360.0;
        return x - 180.0;
    }

    /// <summary>
    /// Muestrea una ruta geodésica (gran círculo por interpolación esférica slerp)
    /// y la divide en tramos si cruza el antimeridiano (±180°).
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<GeoPoint>> SampleGreatCircle(
        double lon1Deg, double lat1Deg,
        double lon2Deg, double lat2Deg,
        int segments = 32)
    {
        segments = Math.Max(4, segments);
        var (x1, y1, z1) = ToUnitVector(lon1Deg, lat1Deg);
        var (x2, y2, z2) = ToUnitVector(lon2Deg, lat2Deg);

        double dot = Math.Clamp((x1 * x2) + (y1 * y2) + (z1 * z2), -1.0, 1.0);
        double omega = Math.Acos(dot);

        var result = new List<IReadOnlyList<GeoPoint>>();
        var current = new List<GeoPoint>(segments + 1);

        GeoPoint? prev = null;
        for (int i = 0; i <= segments; i++)
        {
            double t = i / (double)segments;
            double x, y, z;
            if (omega < 1e-5)
            {
                x = x1 + ((x2 - x1) * t);
                y = y1 + ((y2 - y1) * t);
                z = z1 + ((z2 - z1) * t);
            }
            else
            {
                double sinO = Math.Sin(omega);
                double a = Math.Sin((1.0 - t) * omega) / sinO;
                double b = Math.Sin(t * omega) / sinO;
                x = (a * x1) + (b * x2);
                y = (a * y1) + (b * y2);
                z = (a * z1) + (b * z2);
            }

            double lat = Math.Atan2(z, Math.Sqrt((x * x) + (y * y))) * 180.0 / Math.PI;
            double lon = Math.Atan2(y, x) * 180.0 / Math.PI;
            var pt = new GeoPoint(lon, Math.Clamp(lat, -84.0, 84.0));

            if (prev.HasValue && Math.Abs(pt.LonDeg - prev.Value.LonDeg) > 180.0)
            {
                if (current.Count >= 2) result.Add(current);
                current = new List<GeoPoint>();
            }
            current.Add(pt);
            prev = pt;
        }
        if (current.Count >= 2) result.Add(current);
        return result;
    }

    /// <summary>
    /// Devuelve posición y ángulo (radianes) sobre un arco geodésico en progreso t [0..1].
    /// </summary>
    public static (GeoPoint Point, GeoPoint NextPoint) SampleGreatCircleAt(
        double lon1Deg, double lat1Deg,
        double lon2Deg, double lat2Deg,
        double t)
    {
        t = Math.Clamp(t, 0.0, 1.0);
        double dt = 0.015;
        double t0 = Math.Clamp(t - dt, 0.0, 1.0);
        double t1 = Math.Clamp(t + dt, 0.0, 1.0);
        if (Math.Abs(t1 - t0) < 1e-4) t1 = Math.Min(1.0, t0 + dt);
        return (InterpolatePoint(lon1Deg, lat1Deg, lon2Deg, lat2Deg, t),
                InterpolatePoint(lon1Deg, lat1Deg, lon2Deg, lat2Deg, t1));
    }

    private static GeoPoint InterpolatePoint(double lon1Deg, double lat1Deg, double lon2Deg, double lat2Deg, double t)
    {
        var (x1, y1, z1) = ToUnitVector(lon1Deg, lat1Deg);
        var (x2, y2, z2) = ToUnitVector(lon2Deg, lat2Deg);
        double dot = Math.Clamp((x1 * x2) + (y1 * y2) + (z1 * z2), -1.0, 1.0);
        double omega = Math.Acos(dot);
        double x, y, z;
        if (omega < 1e-5)
        {
            x = x1 + ((x2 - x1) * t);
            y = y1 + ((y2 - y1) * t);
            z = z1 + ((z2 - z1) * t);
        }
        else
        {
            double sinO = Math.Sin(omega);
            double a = Math.Sin((1.0 - t) * omega) / sinO;
            double b = Math.Sin(t * omega) / sinO;
            x = (a * x1) + (b * x2);
            y = (a * y1) + (b * y2);
            z = (a * z1) + (b * z2);
        }
        double lat = Math.Atan2(z, Math.Sqrt((x * x) + (y * y))) * 180.0 / Math.PI;
        double lon = Math.Atan2(y, x) * 180.0 / Math.PI;
        return new GeoPoint(lon, Math.Clamp(lat, -84.0, 84.0));
    }

    private static (double X, double Y, double Z) ToUnitVector(double lonDeg, double latDeg)
    {
        double lon = lonDeg * Math.PI / 180.0;
        double lat = latDeg * Math.PI / 180.0;
        double cosLat = Math.Cos(lat);
        return (cosLat * Math.Cos(lon), cosLat * Math.Sin(lon), Math.Sin(lat));
    }

    /// <summary>
    /// Longitud subsolar aproximada (grados) según la hora UTC del día simulado.
    /// </summary>
    public static double SolarSubpointLonDeg(double elapsedDays)
    {
        double frac = elapsedDays - Math.Floor(elapsedDays); // 0 = 00:00 UTC (sol en +180°), 0.5 = 12:00 UTC (sol en 0°)
        return WrapLon180(180.0 - (frac * 360.0));
    }

    /// <summary>
    /// Declinación solar aproximada (grados) para un ciclo anual de 365 días.
    /// </summary>
    public static double SolarDeclinationDeg(double elapsedDays)
    {
        double phase = 2.0 * Math.PI * ((elapsedDays % 365.0) - 81.0) / 365.0;
        return 23.44 * Math.Sin(phase);
    }

    /// <summary>
    /// Determina si un punto geográfico está en la noche (con margen suave opcional).
    /// </summary>
    public static double SolarElevationSin(double lonDeg, double latDeg, double subsolarLonDeg, double declDeg)
    {
        double lat = latDeg * Math.PI / 180.0;
        double decl = declDeg * Math.PI / 180.0;
        double ha = (lonDeg - subsolarLonDeg) * Math.PI / 180.0;
        return (Math.Sin(lat) * Math.Sin(decl)) + (Math.Cos(lat) * Math.Cos(decl) * Math.Cos(ha));
    }

    /// <summary>
    /// Clasifica visualmente una ruta según ocupación y beneficio diario.
    /// </summary>
    public static RouteVisualTier ClassifyRouteTier(AirlineRoute route, int assignedAircraftCount)
    {
        if (assignedAircraftCount <= 0) return RouteVisualTier.SinAvion;
        if (route.DailyProfitUsd < 0) return RouteVisualTier.Perdidas;
        if (route.DailyProfitUsd < 18_000 || route.LastLoadFactor < 0.48) return RouteVisualTier.Limite;
        if (route.DailyProfitUsd >= 65_000 && route.LastLoadFactor >= 0.65) return RouteVisualTier.MuyRentable;
        return RouteVisualTier.Rentable;
    }

    /// <summary>
    /// Grosor recomendado de trazo de ruta según factor de ocupación.
    /// </summary>
    public static float RouteLineWidth(double loadFactor, bool selected)
    {
        float baseW = 1.8f + (float)(Math.Clamp(loadFactor, 0.0, 1.0) * 2.6);
        return selected ? baseW + 2.4f : baseW;
    }

    /// <summary>
    /// Filtra cajas de etiqueta por prioridad evitando solapamientos en pantalla.
    /// Devuelve los índices de las etiquetas visibles.
    /// </summary>
    public static List<int> ResolveNonOverlappingLabels(IReadOnlyList<LabelBox> boxesInPriorityOrder, float padding = 2f)
    {
        var accepted = new List<int>(boxesInPriorityOrder.Count);
        var placed = new List<LabelBox>(boxesInPriorityOrder.Count);
        for (int i = 0; i < boxesInPriorityOrder.Count; i++)
        {
            var candidate = boxesInPriorityOrder[i];
            bool overlaps = false;
            for (int j = 0; j < placed.Count; j++)
            {
                if (candidate.Overlaps(placed[j], padding))
                {
                    overlaps = true;
                    break;
                }
            }
            if (!overlaps)
            {
                accepted.Add(i);
                placed.Add(candidate);
            }
        }
        return accepted;
    }

    // Polígonos simplificados de costas reales (lon, lat) de los 6 continentes + islas principales
    public static readonly IReadOnlyList<ContinentPolygon> Continents = new[]
    {
        Poly("América del Norte", new[] {
            (-168.0, 65.7), (-164.5, 69.0), (-156.0, 71.2), (-141.0, 69.7), (-128.0, 70.2),
            (-115.0, 68.5), (-96.0, 68.0), (-82.0, 66.5), (-82.5, 62.0), (-94.0, 58.8),
            (-84.0, 54.5), (-79.5, 51.5), (-78.5, 58.5), (-76.0, 62.2), (-65.0, 60.0),
            (-55.6, 51.5), (-60.0, 47.0), (-64.5, 44.5), (-67.0, 45.0), (-70.0, 41.8),
            (-74.0, 40.5), (-75.8, 36.8), (-78.5, 33.8), (-81.2, 30.8), (-80.1, 25.4),
            (-81.8, 25.2), (-82.8, 28.5), (-85.0, 29.8), (-89.2, 29.0), (-94.5, 29.5),
            (-97.2, 26.0), (-97.5, 22.0), (-95.0, 18.8), (-91.5, 18.5), (-89.5, 21.4),
            (-86.8, 21.2), (-88.2, 16.0), (-83.2, 15.0), (-83.5, 10.8), (-80.0, 9.2),
            (-77.5, 8.2), (-78.8, 7.6), (-82.8, 8.3), (-85.6, 10.2), (-87.7, 13.0),
            (-92.2, 14.5), (-97.0, 15.8), (-103.5, 18.3), (-105.5, 20.5), (-108.5, 25.0),
            (-112.0, 29.5), (-114.8, 31.8), (-110.2, 24.5), (-111.0, 23.0), (-114.2, 27.5),
            (-117.2, 32.6), (-120.5, 34.5), (-122.6, 37.8), (-124.5, 42.5), (-124.5, 48.3),
            (-127.8, 51.0), (-133.5, 55.5), (-138.0, 59.5), (-148.0, 60.5), (-154.0, 57.2),
            (-163.5, 55.0), (-166.0, 59.5), (-161.5, 63.0), (-166.5, 63.8)
        }),
        Poly("Groenlandia", new[] {
            (-44.0, 60.0), (-51.5, 62.5), (-54.0, 67.5), (-57.5, 72.5), (-65.0, 76.2),
            (-52.0, 77.5), (-25.0, 77.2), (-18.5, 73.5), (-21.0, 69.5), (-29.0, 67.5),
            (-36.0, 65.0), (-41.0, 61.5)
        }),
        Poly("Cuba", new[] {
            (-84.9, 21.9), (-82.0, 23.1), (-77.5, 21.8), (-74.1, 20.2), (-77.3, 19.9), (-80.5, 21.8), (-83.8, 22.0)
        }),
        Poly("Hispaniola", new[] {
            (-74.4, 18.4), (-72.0, 19.9), (-68.4, 18.6), (-71.2, 17.6), (-73.6, 18.2)
        }),
        Poly("América del Sur", new[] {
            (-77.5, 8.2), (-75.5, 10.6), (-72.0, 12.1), (-68.5, 11.2), (-62.0, 10.5),
            (-58.0, 6.8), (-52.0, 4.5), (-50.0, 1.0), (-46.0, -1.2), (-40.5, -2.8),
            (-35.0, -5.8), (-34.8, -8.8), (-38.8, -13.0), (-39.5, -18.0), (-41.2, -22.8),
            (-45.5, -23.9), (-48.5, -26.5), (-50.5, -31.0), (-53.5, -34.6), (-57.8, -36.5),
            (-58.5, -38.5), (-63.5, -40.8), (-65.0, -45.5), (-67.8, -50.2), (-66.5, -54.8),
            (-69.5, -55.4), (-73.5, -52.5), (-75.5, -46.0), (-73.5, -40.0), (-72.0, -33.0),
            (-71.5, -25.0), (-70.3, -18.5), (-76.0, -14.5), (-81.2, -5.0), (-79.5, 1.0),
            (-77.8, 4.8)
        }),
        Poly("Islandia", new[] {
            (-24.0, 64.8), (-22.0, 66.2), (-16.0, 66.3), (-13.6, 65.0), (-16.5, 63.6), (-22.5, 63.9)
        }),
        Poly("Gran Bretaña", new[] {
            (-5.5, 50.1), (-3.0, 50.6), (1.4, 51.1), (1.7, 52.8), (-0.5, 54.5),
            (-2.0, 56.8), (-2.5, 58.6), (-5.2, 58.5), (-5.8, 56.5), (-4.2, 53.4), (-5.2, 51.8)
        }),
        Poly("Irlanda", new[] {
            (-10.2, 51.8), (-6.3, 52.2), (-5.6, 54.8), (-8.5, 55.2), (-10.0, 53.5)
        }),
        Poly("Europa", new[] {
            (-9.3, 37.0), (-9.4, 41.8), (-8.8, 43.3), (-4.8, 43.4), (-1.8, 43.4),
            (-4.6, 48.2), (-1.2, 49.5), (1.8, 50.9), (4.5, 52.5), (7.8, 53.8),
            (8.6, 56.9), (10.8, 57.6), (12.6, 55.8), (11.2, 54.0), (16.0, 54.3),
            (19.5, 54.8), (21.5, 57.5), (24.5, 59.5), (29.5, 60.1), (22.0, 60.5),
            (21.2, 63.5), (25.2, 65.8), (20.5, 63.2), (17.5, 59.8), (15.5, 56.1),
            (12.2, 56.2), (11.2, 59.2), (8.2, 58.2), (5.2, 60.5), (6.8, 63.5),
            (13.5, 67.5), (20.0, 70.0), (28.5, 71.0), (33.0, 69.5), (41.0, 67.2),
            (44.5, 66.5), (56.0, 69.0), (62.0, 68.0), (59.5, 56.0), (52.0, 47.0),
            (47.0, 45.5), (40.5, 44.0), (37.5, 45.0), (33.5, 44.8), (29.5, 46.2),
            (28.0, 42.5), (26.5, 40.5), (23.5, 38.0), (22.2, 36.8), (20.0, 39.8),
            (16.0, 43.2), (13.6, 45.6), (12.5, 43.5), (16.0, 41.2), (18.4, 40.1),
            (16.0, 38.0), (14.2, 40.8), (10.2, 43.8), (7.5, 43.7), (3.2, 43.2),
            (2.8, 41.8), (0.0, 38.6), (-2.0, 36.7), (-5.5, 36.0), (-7.8, 37.0)
        }),
        Poly("África", new[] {
            (-17.5, 14.8), (-16.2, 21.0), (-12.5, 28.0), (-9.2, 32.5), (-5.8, 35.8),
            (-1.0, 35.2), (5.0, 36.8), (10.8, 37.2), (11.5, 33.6), (15.5, 32.5),
            (20.0, 32.2), (25.0, 31.6), (32.5, 31.5), (34.2, 27.8), (37.5, 21.0),
            (41.0, 14.5), (43.4, 11.8), (51.2, 11.6), (48.0, 4.5), (41.0, -2.5),
            (39.8, -10.5), (40.5, -16.5), (35.5, -20.5), (35.2, -24.5), (31.5, -29.8),
            (27.0, -33.5), (20.5, -34.8), (18.2, -34.0), (16.5, -28.0), (14.0, -21.5),
            (12.2, -14.5), (12.8, -6.0), (9.2, -1.0), (9.5, 4.0), (5.0, 4.5),
            (0.0, 5.6), (-4.0, 5.2), (-8.2, 4.5), (-13.5, 9.2), (-16.5, 12.2)
        }),
        Poly("Madagascar", new[] {
            (49.2, -12.2), (50.4, -15.5), (48.8, -20.5), (46.8, -25.1), (44.0, -24.8), (43.8, -20.0), (46.5, -15.2)
        }),
        Poly("Asia", new[] {
            (26.5, 40.5), (29.0, 41.2), (35.0, 42.0), (41.5, 41.5), (40.0, 44.5),
            (47.0, 45.5), (52.0, 47.0), (59.5, 56.0), (62.0, 68.0), (70.0, 72.5),
            (85.0, 73.5), (104.0, 76.5), (122.0, 73.5), (140.0, 72.5), (160.0, 70.0),
            (178.0, 66.5), (170.0, 61.5), (162.0, 58.0), (161.0, 55.0), (156.5, 51.0),
            (155.5, 55.5), (142.0, 59.5), (140.5, 53.0), (138.0, 46.5), (132.0, 42.5), (129.2, 35.2),
            (126.2, 34.8), (126.0, 38.5), (122.0, 40.0), (118.0, 38.2), (122.2, 37.0),
            (121.8, 31.2), (120.5, 27.0), (117.0, 23.0), (113.5, 22.0), (108.5, 21.5),
            (109.2, 13.0), (106.5, 9.5), (103.5, 10.5), (100.8, 13.5), (100.8, 7.5),
            (103.8, 1.3), (101.2, 3.0), (98.8, 8.5), (97.5, 16.5), (92.2, 21.0),
            (88.5, 22.2), (85.0, 19.5), (80.2, 12.8), (77.5, 8.1), (74.5, 14.5),
            (72.5, 21.5), (67.0, 25.0), (59.5, 25.2), (56.5, 26.8), (50.0, 29.8),
            (51.5, 25.5), (56.2, 25.0), (59.8, 22.5), (54.0, 16.8), (43.5, 12.7),
            (39.0, 21.2), (35.0, 29.5), (34.5, 31.5), (36.0, 36.2), (32.5, 36.8), (27.2, 37.0)
        }),
        Poly("Sri Lanka", new[] {
            (79.8, 9.5), (81.8, 7.5), (80.6, 5.9), (79.7, 7.2)
        }),
        Poly("Japón", new[] {
            (130.0, 31.2), (132.5, 33.2), (136.5, 34.4), (140.8, 35.6), (141.6, 39.2),
            (144.8, 43.2), (141.8, 45.2), (139.6, 40.5), (136.8, 37.2), (132.5, 35.4), (129.8, 33.4)
        }),
        Poly("Sumatra", new[] {
            (95.4, 5.5), (100.8, 2.0), (105.8, -5.8), (103.5, -5.2), (98.5, -0.5), (95.4, 4.0)
        }),
        Poly("Java", new[] {
            (105.8, -6.2), (114.5, -8.2), (113.8, -8.8), (105.6, -6.8)
        }),
        Poly("Borneo", new[] {
            (109.2, 1.5), (115.2, 5.2), (119.0, 4.2), (116.8, -3.4), (111.0, -3.2), (109.2, -0.5)
        }),
        Poly("Filipinas", new[] {
            (120.2, 18.2), (122.4, 18.0), (124.2, 13.0), (126.2, 7.2), (122.4, 7.0), (121.0, 13.8)
        }),
        Poly("Australia", new[] {
            (114.0, -22.2), (122.0, -17.5), (129.5, -14.2), (136.5, -12.0), (141.5, -16.8),
            (142.5, -10.8), (146.0, -16.5), (150.5, -22.5), (153.5, -27.5), (151.4, -33.8),
            (149.8, -37.5), (143.5, -38.8), (138.2, -35.8), (131.0, -31.8), (123.5, -33.8),
            (115.2, -34.2), (113.5, -26.5)
        }),
        Poly("Tasmania", new[] {
            (144.8, -40.8), (148.2, -41.0), (147.6, -43.4), (145.4, -43.0)
        }),
        Poly("Nueva Zelanda", new[] {
            (172.8, -34.5), (175.8, -36.8), (178.4, -37.8), (175.5, -41.3), (174.0, -40.8), (174.0, -37.0)
        }),
        Poly("Nueva Zelanda Sur", new[] {
            (173.2, -40.8), (174.2, -42.0), (170.5, -46.2), (167.2, -45.6), (170.5, -42.5)
        })
    };

    private static ContinentPolygon Poly(string name, (double Lon, double Lat)[] coords)
    {
        var pts = new GeoPoint[coords.Length];
        for (int i = 0; i < coords.Length; i++) pts[i] = new GeoPoint(coords[i].Lon, coords[i].Lat);
        return new ContinentPolygon(name, pts);
    }
}
