using System;
using System.Collections.Generic;
using System.Linq;

namespace FlightSim.Simulation;

public static class RegionCatalog
{
    public const double HalfWorldSizeM = 8000.0;

    public static readonly IReadOnlyList<RegionDef> All = new List<RegionDef>
    {
        new(
            Id: "bahia_calma",
            Name: "Bahía Calma",
            Description: "Costa tranquila de entrenamiento con pista larga y colinas suaves.",
            Seed: 101,
            BaseElevationM: 12.0,
            MaxTerrainHeightM: 240.0,
            HasCitySkyline: false,
            HasOcean: true,
            DefaultCrosswindKt: 4.0,
            BiomeStyle: "coastal",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKBC",
                    Name: "Aeródromo Bahía Calma",
                    CenterX: 0.0, CenterZ: 0.0, ElevationM: 16.0, ApronRadiusM: 460.0,
                    Runway: new RunwayDef("36", 0.0, 0.0, 16.0, 0.0, 2100.0, 48.0, true, "109.50"))
            }),

        new(
            Id: "valle_alpino",
            Name: "Valle Alpino",
            Description: "Anillo montañoso rodeando un valle glaciar con aproximación encajonada.",
            Seed: 202,
            BaseElevationM: 320.0,
            MaxTerrainHeightM: 1350.0,
            HasCitySkyline: false,
            HasOcean: false,
            DefaultCrosswindKt: 8.0,
            BiomeStyle: "alpine",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKVA",
                    Name: "Pista Valle Alpino",
                    CenterX: 0.0, CenterZ: 0.0, ElevationM: 360.0, ApronRadiusM: 480.0,
                    Runway: new RunwayDef("36", 0.0, 0.0, 360.0, 0.0, 2000.0, 46.0, true, "110.10"))
            }),

        new(
            Id: "isla_viento",
            Name: "Isla del Viento",
            Description: "Pista corta oceánica expuesta a rachas de viento cruzado.",
            Seed: 303,
            BaseElevationM: 6.0,
            MaxTerrainHeightM: 280.0,
            HasCitySkyline: false,
            HasOcean: true,
            DefaultCrosswindKt: 18.0,
            BiomeStyle: "island",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKIV",
                    Name: "Isla del Viento",
                    CenterX: 0.0, CenterZ: 0.0, ElevationM: 14.0, ApronRadiusM: 380.0,
                    Runway: new RunwayDef("09", 0.0, 0.0, 14.0, 90.0, 1350.0, 40.0, true, "108.90"))
            }),

        new(
            Id: "metropoli_nocturna",
            Name: "Metrópoli Nocturna",
            Description: "Skyline iluminado y pista internacional con ILS CAT II.",
            Seed: 404,
            BaseElevationM: 18.0,
            MaxTerrainHeightM: 210.0,
            HasCitySkyline: true,
            HasOcean: true,
            DefaultCrosswindKt: 9.0,
            BiomeStyle: "metro",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKMN",
                    Name: "Intl. Metrópoli",
                    CenterX: 0.0, CenterZ: 0.0, ElevationM: 22.0, ApronRadiusM: 540.0,
                    Runway: new RunwayDef("36", 0.0, 0.0, 22.0, 0.0, 2600.0, 56.0, true, "111.30"))
            }),

        new(
            Id: "archipielago_tropical",
            Name: "Archipiélago Tropical",
            Description: "3 islas con aeropuertos distintos para navegación punto a punto y ATC.",
            Seed: 505,
            BaseElevationM: 4.0,
            MaxTerrainHeightM: 340.0,
            HasCitySkyline: false,
            HasOcean: true,
            DefaultCrosswindKt: 7.0,
            BiomeStyle: "tropical",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKAP",
                    Name: "Isla Palma (Salida)",
                    CenterX: -2400.0, CenterZ: 1800.0, ElevationM: 14.0, ApronRadiusM: 410.0,
                    Runway: new RunwayDef("05", -2400.0, 1800.0, 14.0, 50.0, 1750.0, 44.0, true, "109.10")),
                new AirportDef(
                    Icao: "SKAC",
                    Name: "Cayo Coral (Escala)",
                    CenterX: 600.0, CenterZ: -1200.0, ElevationM: 18.0, ApronRadiusM: 390.0,
                    Runway: new RunwayDef("09", 600.0, -1200.0, 18.0, 90.0, 1650.0, 44.0, true, "110.70")),
                new AirportDef(
                    Icao: "SKAB",
                    Name: "Bahía Esmeralda (Destino)",
                    CenterX: 3400.0, CenterZ: 1900.0, ElevationM: 16.0, ApronRadiusM: 430.0,
                    Runway: new RunwayDef("36", 3400.0, 1900.0, 16.0, 0.0, 1900.0, 46.0, true, "111.90"))
            }),

        new(
            Id: "desierto_canon",
            Name: "Desierto / Cañón",
            Description: "Meseta alta (~1100 m) con aire más tenue y gargantas rojizas.",
            Seed: 606,
            BaseElevationM: 1080.0,
            MaxTerrainHeightM: 1650.0,
            HasCitySkyline: false,
            HasOcean: false,
            DefaultCrosswindKt: 11.0,
            BiomeStyle: "desert",
            Airports: new[]
            {
                new AirportDef(
                    Icao: "SKDC",
                    Name: "Base Cañón Rojo",
                    CenterX: 0.0, CenterZ: 0.0, ElevationM: 1100.0, ApronRadiusM: 500.0,
                    Runway: new RunwayDef("36", 0.0, 0.0, 1100.0, 0.0, 2700.0, 52.0, true, "110.50"))
            })
    };

    public static RegionDef Get(string id) =>
        All.FirstOrDefault(r => r.Id.Equals(id, StringComparison.OrdinalIgnoreCase)) ?? All[0];

    public static double SampleTerrainHeight(RegionDef region, double x, double z)
    {
        double raw = SampleRawTerrain(region, x, z);

        // Strictly flatten every airport runway & apron with a smooth transition outside.
        double result = raw;
        foreach (var airport in region.Airports)
        {
            var rwy = airport.Runway;
            double dx = x - rwy.CenterX;
            double dz = z - rwy.CenterZ;
            var fwd = rwy.Forward;
            var right = rwy.Right;
            double along = dx * fwd.X + dz * fwd.Z;
            double cross = dx * right.X + dz * right.Z;

            double halfLen = rwy.LengthM * 0.5 + 240.0;
            double halfWid = rwy.WidthM * 0.5 + 220.0;

            double ox = Math.Max(0.0, Math.Abs(along) - halfLen);
            double oz = Math.Max(0.0, Math.Abs(cross) - halfWid);
            double rectDist = Math.Sqrt(ox * ox + oz * oz);
            double apronDist = Math.Sqrt(dx * dx + dz * dz);

            if (rectDist <= 1.0 || apronDist <= airport.ApronRadiusM)
            {
                return rwy.ElevationM;
            }

            double blendDist = Math.Min(rectDist, Math.Max(0.0, apronDist - airport.ApronRadiusM));
            double blendRange = 460.0;
            if (blendDist < blendRange)
            {
                double t = blendDist / blendRange;
                double s = t * t * (3.0 - 2.0 * t);
                double candidate = rwy.ElevationM + (raw - rwy.ElevationM) * s;
                if (Math.Abs(candidate - rwy.ElevationM) < Math.Abs(result - rwy.ElevationM))
                {
                    result = candidate;
                }
            }
        }

        return result;
    }

    private static double SampleRawTerrain(RegionDef region, double x, double z)
    {
        double nx = x / 1000.0;
        double nz = z / 1000.0;
        double distKm = Math.Sqrt(nx * nx + nz * nz);
        double seed = region.Seed * 0.173;

        double wave1 = Math.Sin(nx * 0.65 + seed) * Math.Cos(nz * 0.58 - seed * 0.7);
        double wave2 = Math.Sin(nx * 1.45 - nz * 1.15 + seed * 1.3) * 0.5;
        double wave3 = Math.Cos(nx * 2.6 + nz * 2.1 - seed) * 0.25;
        double fbm = (wave1 + wave2 + wave3) / 1.75; // roughly [-1, 1]

        switch (region.BiomeStyle)
        {
            case "coastal":
            {
                // Bay opens to the South/West, gentle coastal hills North/East
                double landMask = Math.Clamp((nx * 0.35 - nz * 0.45 + 0.85), -1.0, 1.0);
                double h = region.BaseElevationM + landMask * 65.0 + Math.Max(0.0, fbm + 0.25) * 180.0;
                return Math.Max(-8.0, Math.Min(region.MaxTerrainHeightM, h));
            }
            case "alpine":
            {
                // Surrounding mountain ring with calm central valley
                double ring = Math.Clamp((distKm - 1.9) / 3.8, 0.0, 1.0);
                double ridges = Math.Abs(wave1 * 0.8 + wave2 * 0.6) * 0.8 + 0.2;
                double h = region.BaseElevationM + 35.0 + ring * ring * (region.MaxTerrainHeightM - region.BaseElevationM) * ridges;
                return Math.Min(region.MaxTerrainHeightM, h);
            }
            case "island":
            {
                double islandFalloff = Math.Exp(-(distKm * distKm) / 4.2);
                double h = -18.0 + islandFalloff * (46.0 + Math.Max(0.0, fbm + 0.5) * 190.0);
                return Math.Min(region.MaxTerrainHeightM, h);
            }
            case "metro":
            {
                double bay = nx > 2.2 ? -6.0 : 0.0;
                double hills = distKm > 3.5 ? Math.Max(0.0, fbm + 0.2) * 165.0 : 0.0;
                return Math.Max(-6.0, region.BaseElevationM + bay + hills);
            }
            case "tropical":
            {
                // Separate volcanic islands centered on each airport
                double h = -14.0;
                foreach (var ap in region.Airports)
                {
                    double d = Math.Sqrt((x - ap.CenterX) * (x - ap.CenterX) + (z - ap.CenterZ) * (z - ap.CenterZ)) / 1000.0;
                    double mound = Math.Exp(-(d * d) / 2.2) * (42.0 + Math.Max(0.0, fbm + 0.45) * 210.0);
                    h = Math.Max(h, -14.0 + mound);
                }
                return Math.Min(region.MaxTerrainHeightM, h);
            }
            case "desert":
            {
                double mesa = region.BaseElevationM + 18.0;
                // Carve a scenic canyon running diagonally east of the runway
                double canyonDist = Math.Abs(nx - 2.4 - Math.Sin(nz * 0.6) * 0.9);
                double canyonCut = canyonDist < 1.1 ? Math.Cos(canyonDist / 1.1 * Math.PI * 0.5) * 260.0 : 0.0;
                double buttes = Math.Max(0.0, Math.Sin(nx * 0.9 + seed) * Math.Cos(nz * 0.85)) * 340.0;
                return Math.Clamp(mesa - canyonCut + buttes + fbm * 48.0, 740.0, region.MaxTerrainHeightM);
            }
            default:
                return region.BaseElevationM;
        }
    }
}
