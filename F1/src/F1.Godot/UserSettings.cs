using System;
using F1.Simulation;
using Godot;

namespace F1.GodotUi;

public enum CameraViewMode
{
    Arcade3D = 0,
    Arcade2D = 1,
    MapaCircuito = 2,
    TopDown2DRacing = 3
}

public sealed class UserSettings
{
    private const string SettingsPath = "user://f1_settings.cfg";
    public static readonly float[] ZoomLevels = { 1.0f, 1.25f, 1.50f, 1.75f, 2.0f };

    public float UiScale { get; set; } = 1.0f;
    public F1PaletteId PaletteId { get; set; } = F1PaletteId.BroadcastTv;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool ShowRacingLine { get; set; } = true;
    public CameraViewMode CameraMode { get; set; } = CameraViewMode.TopDown2DRacing;
    public bool TopDownRotateWithCar { get; set; }
    public WeatherCondition PreferredWeather { get; set; } = WeatherCondition.Dry;
    public string ChampionshipJson { get; set; } = "";

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        try
        {
            var cfg = new ConfigFile();
            if (cfg.Load(SettingsPath) == Error.Ok)
            {
                settings.UiScale = Mathf.Clamp((float)cfg.GetValue("display", "ui_scale", 1.0f), 1.0f, 2.0f);
                int pal = (int)cfg.GetValue("display", "palette", (int)F1PaletteId.BroadcastTv);
                if (Enum.IsDefined(typeof(F1PaletteId), pal))
                {
                    settings.PaletteId = (F1PaletteId)pal;
                }
                int cam = (int)cfg.GetValue("display", "camera_mode_v2", (int)CameraViewMode.TopDown2DRacing);
                if (Enum.IsDefined(typeof(CameraViewMode), cam))
                {
                    settings.CameraMode = (CameraViewMode)cam;
                }
                settings.TopDownRotateWithCar = (bool)cfg.GetValue("display", "topdown_rotate_with_car", false);
                settings.ReducedMotion = (bool)cfg.GetValue("display", "reduced_motion", false);
                settings.ShowRacingLine = (bool)cfg.GetValue("display", "show_racing_line", true);
                int weather = (int)cfg.GetValue("display", "preferred_weather", (int)WeatherCondition.Dry);
                if (Enum.IsDefined(typeof(WeatherCondition), weather))
                {
                    settings.PreferredWeather = (WeatherCondition)weather;
                }
                settings.Muted = (bool)cfg.GetValue("audio", "muted", false);
                settings.ChampionshipJson = (string)cfg.GetValue("championship", "state_json", "");
            }
        }
        catch
        {
            // Ignorar errores de lectura y usar valores seguros por defecto
        }

        return settings;
    }

    public ChampionshipState LoadChampionship() => ChampionshipState.Deserialize(ChampionshipJson);

    public void SaveChampionship(ChampionshipState state)
    {
        ChampionshipJson = state.Serialize();
        Save();
    }

    public void Save()
    {
        try
        {
            var cfg = new ConfigFile();
            cfg.SetValue("display", "ui_scale", UiScale);
            cfg.SetValue("display", "palette", (int)PaletteId);
            cfg.SetValue("display", "camera_mode_v2", (int)CameraMode);
            cfg.SetValue("display", "topdown_rotate_with_car", TopDownRotateWithCar);
            cfg.SetValue("display", "reduced_motion", ReducedMotion);
            cfg.SetValue("display", "show_racing_line", ShowRacingLine);
            cfg.SetValue("display", "preferred_weather", (int)PreferredWeather);
            cfg.SetValue("audio", "muted", Muted);
            cfg.SetValue("championship", "state_json", ChampionshipJson ?? "");
            cfg.Save(SettingsPath);
        }
        catch
        {
            // No bloquear la UI si el entorno no permite escribir preferencias
        }
    }
}
