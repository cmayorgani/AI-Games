namespace ScorchedTanks.Simulation;

public static class BiomeCatalog
{
    public static readonly IReadOnlyList<BiomeDef> Biomes = new List<BiomeDef>
    {
        new(
            "desierto",
            "Desierto",
            "Dunas clásicas doradas con viento moderado y gravedad estándar (1.00×).",
            GravityMultiplier: 1.00f,
            MaxWind: 24f,
            WindVariance: 9f,
            TerrainProfile.Dunes,
            SkyTopHex: "#1B3B6F",
            SkyMidHex: "#5C7BA6",
            SkyBottomHex: "#F3C68A",
            TopsoilHex: "#E3B25C",
            EarthLightHex: "#C28741",
            EarthDarkHex: "#8F5A2A",
            BedrockHex: "#4E3422",
            ScorchedHex: "#241914"),
        new(
            "alpino",
            "Alpino",
            "Picos escarpados de alta montaña ideales para tiros elevados (1.02×).",
            GravityMultiplier: 1.02f,
            MaxWind: 28f,
            WindVariance: 12f,
            TerrainProfile.Peaks,
            SkyTopHex: "#102A43",
            SkyMidHex: "#3D6C94",
            SkyBottomHex: "#CBD5E1",
            TopsoilHex: "#EEF4F8",
            EarthLightHex: "#7A8794",
            EarthDarkHex: "#4B5563",
            BedrockHex: "#27303B",
            ScorchedHex: "#1F1D1B"),
        new(
            "lunar",
            "Lunar",
            "Baja gravedad (0.42×) y cráteres afilados: arcos gigantes y viento mínimo.",
            GravityMultiplier: 0.42f,
            MaxWind: 4f,
            WindVariance: 2f,
            TerrainProfile.Craters,
            SkyTopHex: "#04060B",
            SkyMidHex: "#0B101B",
            SkyBottomHex: "#1E2636",
            TopsoilHex: "#9CA3AF",
            EarthLightHex: "#6B7280",
            EarthDarkHex: "#4B5563",
            BedrockHex: "#232833",
            ScorchedHex: "#17181B"),
        new(
            "volcanico",
            "Volcánico",
            "Calderas dentadas de basalto y ceniza ardiente (gravedad 1.08×).",
            GravityMultiplier: 1.08f,
            MaxWind: 22f,
            WindVariance: 10f,
            TerrainProfile.Calderas,
            SkyTopHex: "#1A0A0A",
            SkyMidHex: "#5B1E12",
            SkyBottomHex: "#C2410C",
            TopsoilHex: "#574139",
            EarthLightHex: "#3E2C27",
            EarthDarkHex: "#2A1B18",
            BedrockHex: "#1A0F0E",
            ScorchedHex: "#120B0B"),
        new(
            "canon",
            "Cañón",
            "Mesetas planas y caídas profundas de arenisca roja (gravedad 1.00×).",
            GravityMultiplier: 1.00f,
            MaxWind: 26f,
            WindVariance: 10f,
            TerrainProfile.Mesas,
            SkyTopHex: "#23395B",
            SkyMidHex: "#7A6A8C",
            SkyBottomHex: "#E8A26F",
            TopsoilHex: "#C86D45",
            EarthLightHex: "#A14C31",
            EarthDarkHex: "#6E3022",
            BedrockHex: "#3E1E1A",
            ScorchedHex: "#211412"),
        new(
            "tundra",
            "Tundra",
            "Colinas heladas ondulantes con ráfagas árticas constantes (0.96×).",
            GravityMultiplier: 0.96f,
            MaxWind: 32f,
            WindVariance: 13f,
            TerrainProfile.RollingHills,
            SkyTopHex: "#0F2942",
            SkyMidHex: "#2D5F7E",
            SkyBottomHex: "#A8D5E5",
            TopsoilHex: "#E6F4F9",
            EarthLightHex: "#82B2C9",
            EarthDarkHex: "#49758B",
            BedrockHex: "#233F50",
            ScorchedHex: "#1C242B"),
        new(
            "costa",
            "Costa",
            "Acantilados en terrazas sobre el horizonte marino (gravedad 1.00×).",
            GravityMultiplier: 1.00f,
            MaxWind: 30f,
            WindVariance: 11f,
            TerrainProfile.Terraces,
            SkyTopHex: "#0C4A6E",
            SkyMidHex: "#0284C7",
            SkyBottomHex: "#BAE6FD",
            TopsoilHex: "#4D9A52",
            EarthLightHex: "#A3835E",
            EarthDarkHex: "#6B5641",
            BedrockHex: "#3B342E",
            ScorchedHex: "#211D1A"),
        new(
            "nocturno",
            "Nocturno",
            "Cresta de alto viento bajo cielo estrellado (gravedad 0.98×, viento fuerte).",
            GravityMultiplier: 0.98f,
            MaxWind: 42f,
            WindVariance: 18f,
            TerrainProfile.HighRidge,
            SkyTopHex: "#050814",
            SkyMidHex: "#101B38",
            SkyBottomHex: "#273B66",
            TopsoilHex: "#475569",
            EarthLightHex: "#334155",
            EarthDarkHex: "#1E293B",
            BedrockHex: "#0F172A",
            ScorchedHex: "#0B0E14")
    };

    public static readonly IReadOnlyDictionary<string, BiomeDef> ById =
        Biomes.ToDictionary(b => b.Id, StringComparer.OrdinalIgnoreCase);

    public static BiomeDef Get(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id) && ById.TryGetValue(id, out var biome))
        {
            return biome;
        }
        return Biomes[0];
    }
}
