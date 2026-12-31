using System;
using Godot;
using Paratrooper.Simulation;

namespace Paratrooper.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://paratrooper_settings.cfg";
    private const string Section = "settings";

    public float UiScale { get; set; } = 1.0f;
    public ParatrooperPaletteId PaletteId { get; set; } = ParatrooperPaletteId.CgaClasico1982;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool UseMouseAim { get; set; } = true;
    public ParatrooperMode SelectedMode { get; set; } = ParatrooperMode.Clasico1982;

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok)
        {
            return settings;
        }

        settings.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", 1.0f), 1.0f, 2.0f);

        int paletteInt = (int)cfg.GetValue(Section, "palette", 0);
        if (Enum.IsDefined(typeof(ParatrooperPaletteId), paletteInt))
        {
            settings.PaletteId = (ParatrooperPaletteId)paletteInt;
        }

        settings.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", false);
        settings.Muted = (bool)cfg.GetValue(Section, "muted", false);
        settings.UseMouseAim = (bool)cfg.GetValue(Section, "use_mouse_aim", true);

        int modeInt = (int)cfg.GetValue(Section, "selected_mode", 0);
        if (Enum.IsDefined(typeof(ParatrooperMode), modeInt))
        {
            settings.SelectedMode = (ParatrooperMode)modeInt;
        }

        return settings;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "ui_scale", Mathf.Clamp(UiScale, 1.0f, 2.0f));
        cfg.SetValue(Section, "palette", (int)PaletteId);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.SetValue(Section, "muted", Muted);
        cfg.SetValue(Section, "use_mouse_aim", UseMouseAim);
        cfg.SetValue(Section, "selected_mode", (int)SelectedMode);
        cfg.Save(SettingsPath);
    }
}
