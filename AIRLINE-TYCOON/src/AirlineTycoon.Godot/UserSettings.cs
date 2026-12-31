using Godot;

namespace AirlineTycoon.GodotUi;

public sealed class UserSettings
{
    private const string CfgPath = "user://airline_tycoon_settings.cfg";
    public const string SavePath = "user://airline_tycoon_save.json";
    private const string Section = "airline_tycoon";

    public AirlinePaletteId PaletteId { get; set; } = AirlinePaletteId.EjecutivoNocturno;
    public float UiScale { get; set; } = 1.0f;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }

    public static UserSettings Load()
    {
        var s = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(CfgPath) != Error.Ok) return s;
        s.PaletteId = (AirlinePaletteId)(int)cfg.GetValue(Section, "palette_id", (int)s.PaletteId);
        s.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", s.UiScale), 1.0f, 2.0f);
        s.Muted = (bool)cfg.GetValue(Section, "muted", s.Muted);
        s.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", s.ReducedMotion);
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.SetValue(Section, "muted", Muted);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.Save(CfgPath);
    }

    public static bool HasSavedGame() => FileAccess.FileExists(SavePath);

    public static void WriteSaveJson(string json)
    {
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Write);
        f?.StoreString(json);
    }

    public static string? ReadSaveJson()
    {
        if (!FileAccess.FileExists(SavePath)) return null;
        using var f = FileAccess.Open(SavePath, FileAccess.ModeFlags.Read);
        return f?.GetAsText();
    }
}
