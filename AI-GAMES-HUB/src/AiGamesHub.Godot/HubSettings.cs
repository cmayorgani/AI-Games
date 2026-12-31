using Godot;

namespace AiGamesHub.GodotUi;

public sealed class HubSettings
{
    private const string Path = "user://ai_games_hub_settings.cfg";
    private const string Section = "hub";

    public HubPaletteId PaletteId { get; set; } = HubPaletteId.AzulEspacial;
    public float UiScale { get; set; } = 1.0f;

    public static HubSettings Load()
    {
        var s = new HubSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return s;
        s.PaletteId = (HubPaletteId)(int)cfg.GetValue(Section, "palette_id", (int)s.PaletteId);
        s.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", s.UiScale), 1.0f, 2.0f);
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.Save(Path);
    }
}
