using System;
using Godot;

namespace Pinball.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://pinball_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public PinballPaletteId PaletteId { get; set; } = PinballPaletteId.NeonArcade1985;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public long HighScore { get; set; }

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)PinballPaletteId.NeonArcade1985);
                if (Enum.IsDefined(typeof(PinballPaletteId), pal))
                {
                    settings.PaletteId = (PinballPaletteId)pal;
                }
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
                settings.HighScore = Math.Max(0L, (long)cfg.GetValue("game", "high_score", 0L));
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
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("audio", "muted", Muted);
            cfg.SetValue("game", "high_score", HighScore);
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
