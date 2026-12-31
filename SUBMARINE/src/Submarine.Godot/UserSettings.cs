using System.Collections.Generic;
using System.Linq;
using Godot;
using Submarine.Simulation;

namespace Submarine.GodotUi;

public sealed class UserSettings
{
    private const string Path = "user://submarine_settings.cfg";
    private const string Section = "submarine";

    public SubPaletteId PaletteId { get; set; } = SubPaletteId.SonarP31;
    public float UiScale { get; set; } = 1.0f;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public RealismLevel Realism { get; set; } = RealismLevel.SimulacionRealista;
    public HashSet<string> CompletedMissions { get; set; } = new();

    public static UserSettings Load()
    {
        var s = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(Path) != Error.Ok)
        {
            return s;
        }
        s.PaletteId = (SubPaletteId)(int)cfg.GetValue(Section, "palette_id", (int)s.PaletteId);
        s.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", s.UiScale), 1.0f, 2.0f);
        s.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", s.ReducedMotion);
        s.Muted = (bool)cfg.GetValue(Section, "muted", s.Muted);
        s.Realism = (RealismLevel)(int)cfg.GetValue(Section, "realism", (int)s.Realism);
        string raw = (string)cfg.GetValue(Section, "completed", "");
        if (!string.IsNullOrWhiteSpace(raw))
        {
            s.CompletedMissions = raw.Split(',', System.StringSplitOptions.RemoveEmptyEntries).ToHashSet();
        }
        return s;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.SetValue(Section, "muted", Muted);
        cfg.SetValue(Section, "realism", (int)Realism);
        cfg.SetValue(Section, "completed", string.Join(",", CompletedMissions.OrderBy(x => x)));
        cfg.Save(Path);
    }
}
