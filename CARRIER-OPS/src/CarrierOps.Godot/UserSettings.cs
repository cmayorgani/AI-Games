using System.Collections.Generic;
using System.Linq;
using Godot;

namespace CarrierOps.GodotUi;

public sealed class UserSettings
{
    private const string Path = "user://carrier_ops_settings.cfg";
    private const string Section = "carrier_ops";

    public CarrierPaletteId PaletteId { get; set; } = CarrierPaletteId.PriFlyNocturno;
    public float UiScale { get; set; } = 1.0f;
    public bool Muted { get; set; }
    public bool ReducedMotion { get; set; }
    public HashSet<string> CompletedMissions { get; set; } = new();

    public static UserSettings Load()
    {
        var s = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok) return s;
        s.PaletteId = (CarrierPaletteId)(int)cfg.GetValue(Section, "palette_id", (int)s.PaletteId);
        s.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", s.UiScale), 1.0f, 2.0f);
        s.Muted = (bool)cfg.GetValue(Section, "muted", s.Muted);
        s.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", s.ReducedMotion);
        string raw = (string)cfg.GetValue(Section, "completed", "");
        if (!string.IsNullOrWhiteSpace(raw)) s.CompletedMissions = raw.Split(',', System.StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.SetValue(Section, "muted", Muted);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.SetValue(Section, "completed", string.Join(",", CompletedMissions.OrderBy(x => x)));
        cfg.Save(Path);
    }
}
