namespace RunHorse.Simulation;

/// <summary>
/// Estilo de carrera táctico para el modo Grand Prix Táctico.
/// </summary>
public enum PaceStyle
{
    Punta,
    Acecho,
    Remate
}

/// <summary>
/// Patrones geométricos de chaquetilla (seda) para accesibilidad daltónica.
/// </summary>
public enum SilkPattern
{
    Solid,
    Stripes,
    Diamonds,
    Stars,
    Chevrons,
    Hoops
}

public sealed record HorseProfile(
    string Id,
    string Name,
    string ColorHex,
    SilkPattern Pattern,
    PaceStyle DefaultPace,
    string NumberCode,
    string CoatHex,
    string ManeHex);

public static class HorseCatalog
{
    public const int TotalHorses = 12;

    public static readonly IReadOnlyList<HorseProfile> All = Array.AsReadOnly(new[]
    {
        // 6 caballos originales de RUN-HORSES (pelajes claramente distintos)
        new HorseProfile("sol", "Sol de Oro", "#F59E0B", SilkPattern.Solid, PaceStyle.Punta, "01", "#E0A526", "#FEF3C7"),
        new HorseProfile("brisa", "Brisa", "#34D399", SilkPattern.Stripes, PaceStyle.Acecho, "02", "#F1F5F9", "#CBD5E1"),
        new HorseProfile("trueno", "Trueno", "#38BDF8", SilkPattern.Chevrons, PaceStyle.Punta, "03", "#1E293B", "#090D16"),
        new HorseProfile("canela", "Canela", "#FB7185", SilkPattern.Diamonds, PaceStyle.Remate, "04", "#C2410C", "#7C2D12"),
        new HorseProfile("luna", "Luna", "#C084FC", SilkPattern.Stars, PaceStyle.Remate, "05", "#94A3B8", "#E2E8F0"),
        new HorseProfile("cometa", "Cometa", "#22D3EE", SilkPattern.Hoops, PaceStyle.Acecho, "06", "#7F1D1D", "#450A0A"),
        // 6 nuevos caballos para la plantilla ampliada de 12
        new HorseProfile("relampago", "Relámpago", "#FACC15", SilkPattern.Chevrons, PaceStyle.Punta, "07", "#EAB308", "#713F12"),
        new HorseProfile("estrella", "Estrella", "#F472B6", SilkPattern.Stars, PaceStyle.Acecho, "08", "#BE185D", "#FCE7F3"),
        new HorseProfile("vientosur", "Viento Sur", "#4ADE80", SilkPattern.Stripes, PaceStyle.Remate, "09", "#A16207", "#1C1917"),
        new HorseProfile("ambar", "Ámbar", "#FB923C", SilkPattern.Diamonds, PaceStyle.Punta, "10", "#EA580C", "#FED7AA"),
        new HorseProfile("zafiro", "Zafiro", "#60A5FA", SilkPattern.Hoops, PaceStyle.Acecho, "11", "#3B5B8A", "#0F172A"),
        new HorseProfile("sombra", "Sombra", "#94A3B8", SilkPattern.Solid, PaceStyle.Remate, "12", "#4A2C2A", "#1C1211")
    });

    private static readonly Dictionary<string, HorseProfile> ById =
        All.ToDictionary(h => h.Id, StringComparer.OrdinalIgnoreCase);

    public static HorseProfile GetById(string id)
    {
        if (string.IsNullOrWhiteSpace(id) || !ById.TryGetValue(id.Trim(), out var profile))
        {
            throw new ArgumentException($"Caballo desconocido: '{id}'.", nameof(id));
        }

        return profile;
    }

    public static bool TryGetById(string id, out HorseProfile? profile)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            profile = null;
            return false;
        }

        return ById.TryGetValue(id.Trim(), out profile);
    }

    public static string ResolveDisplayName(
        string horseId,
        IReadOnlyDictionary<string, string>? customNames = null)
    {
        var profile = GetById(horseId);
        if (customNames != null &&
            customNames.TryGetValue(profile.Id, out var custom) &&
            !string.IsNullOrWhiteSpace(custom))
        {
            string trimmed = custom.Trim();
            return trimmed.Length > 28 ? trimmed[..28] : trimmed;
        }

        return profile.Name;
    }

    public static string PatternLabel(SilkPattern pattern) => pattern switch
    {
        SilkPattern.Solid => "Liso",
        SilkPattern.Stripes => "Franjas",
        SilkPattern.Diamonds => "Rombos",
        SilkPattern.Stars => "Estrellas",
        SilkPattern.Chevrons => "Galones",
        SilkPattern.Hoops => "Aros",
        _ => "Liso"
    };

    public static string PaceLabel(PaceStyle pace) => pace switch
    {
        PaceStyle.Punta => "Punta",
        PaceStyle.Acecho => "Acecho",
        PaceStyle.Remate => "Remate",
        _ => "Acecho"
    };
}
