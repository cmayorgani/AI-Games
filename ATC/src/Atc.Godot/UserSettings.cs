using System;
using Godot;

namespace Atc.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://atc_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public RadarPaletteId PaletteId { get; set; } = RadarPaletteId.MilitaryP31;
    public float SweepOpacity { get; set; } = 0.22f;
    public bool SweepEnabled { get; set; } = true;
    public bool ShowNavaids { get; set; } = true;
    public bool ShowAirspaces { get; set; } = true;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)RadarPaletteId.MilitaryP31);
                if (Enum.IsDefined(typeof(RadarPaletteId), pal))
                {
                    settings.PaletteId = (RadarPaletteId)pal;
                }
                settings.SweepOpacity = Mathf.Clamp((float)cfg.GetValue("display", "sweep_opacity", 0.22f), 0.0f, 0.45f);
                settings.SweepEnabled = (bool)cfg.GetValue("display", "sweep_enabled", true);
                settings.ShowNavaids = (bool)cfg.GetValue("display", "show_navaids", true);
                settings.ShowAirspaces = (bool)cfg.GetValue("display", "show_airspaces", true);
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
            }
        }
        catch
        {
            // Ignorar errores de lectura y usar valores seguros por defecto
        }

        return settings;
    }

    public void Save()
    {
        try
        {
            var cfg = new ConfigFile();
            cfg.SetValue("display", "ui_scale", UiScale);
            cfg.SetValue("display", "palette", (int)PaletteId);
            cfg.SetValue("display", "sweep_opacity", SweepOpacity);
            cfg.SetValue("display", "sweep_enabled", SweepEnabled);
            cfg.SetValue("display", "show_navaids", ShowNavaids);
            cfg.SetValue("display", "show_airspaces", ShowAirspaces);
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("audio", "muted", Muted);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
