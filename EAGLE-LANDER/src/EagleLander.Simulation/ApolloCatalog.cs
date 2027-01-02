namespace EagleLander.Simulation;

public sealed record ApolloMission(
    string Id,
    string Name,
    string SiteName,
    int Year,
    int Difficulty,
    double PadWidthScale,
    double TerrainRoughness,
    int Seed,
    string Description,
    CelestialBody Body);

public static class ApolloCatalog
{
    public static readonly IReadOnlyList<ApolloMission> Missions = new[]
    {
        CreateMission(
            id: "apollo-11",
            name: "Apollo 11",
            siteName: "Mare Tranquillitatis",
            year: 1969,
            difficulty: 1,
            difficultyLabel: "Fácil",
            padWidthScale: 1.00,
            terrainRoughness: 1.00,
            seed: 196911,
            description: "20 jul 1969. Descenso histórico de Armstrong y Aldrin en el Mar de la Tranquilidad. Alarma 1202 y esquiva de cráter."),
        CreateMission(
            id: "apollo-12",
            name: "Apollo 12",
            siteName: "Oceanus Procellarum",
            year: 1969,
            difficulty: 2,
            difficultyLabel: "Media",
            padWidthScale: 0.90,
            terrainRoughness: 1.15,
            seed: 196912,
            description: "19 nov 1969. Aterrizaje de precisión junto a la sonda Surveyor 3 sobre llanuras basalticas."),
        CreateMission(
            id: "apollo-14",
            name: "Apollo 14",
            siteName: "Fra Mauro",
            year: 1971,
            difficulty: 3,
            difficultyLabel: "Alta",
            padWidthScale: 0.84,
            terrainRoughness: 1.35,
            seed: 197114,
            description: "5 feb 1971. Terreno ondulado de eyecta lunar con zonas de descenso más estrechas."),
        CreateMission(
            id: "apollo-15",
            name: "Apollo 15",
            siteName: "Hadley-Apennine",
            year: 1971,
            difficulty: 4,
            difficultyLabel: "Difícil",
            padWidthScale: 0.76,
            terrainRoughness: 1.55,
            seed: 197115,
            description: "30 jul 1971. Aproximación empinada entre los Montes Apeninos y la grieta Hadley Rille."),
        CreateMission(
            id: "apollo-16",
            name: "Apollo 16",
            siteName: "Descartes Highlands",
            year: 1972,
            difficulty: 4,
            difficultyLabel: "Difícil",
            padWidthScale: 0.74,
            terrainRoughness: 1.65,
            seed: 197216,
            description: "21 abr 1972. Tierras altas escarpadas y craterizadas en la meseta de Descartes."),
        CreateMission(
            id: "apollo-17",
            name: "Apollo 17",
            siteName: "Taurus-Littrow",
            year: 1972,
            difficulty: 5,
            difficultyLabel: "Experto",
            padWidthScale: 0.68,
            terrainRoughness: 1.85,
            seed: 197217,
            description: "11 dic 1972. Última misión lunar en un estrecho valle rodeado de altos macizos montañosos.")
    };

    private static ApolloMission CreateMission(
        string id,
        string name,
        string siteName,
        int year,
        int difficulty,
        string difficultyLabel,
        double padWidthScale,
        double terrainRoughness,
        int seed,
        string description)
    {
        var body = CelestialBody.Luna with
        {
            Id = id,
            Name = name,
            SiteName = siteName,
            Difficulty = difficulty,
            DifficultyLabel = difficultyLabel,
            PadWidthScale = padWidthScale,
            TerrainRoughness = terrainRoughness,
            Description = description,
            PadAccentHex = difficulty >= 4 ? "#FACC15" : "#4ADE80"
        };
        return new ApolloMission(id, name, siteName, year, difficulty, padWidthScale, terrainRoughness, seed, description, body);
    }

    public static ApolloMission? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }
        return Missions.FirstOrDefault(m => string.Equals(m.Id, id, StringComparison.OrdinalIgnoreCase));
    }
}
