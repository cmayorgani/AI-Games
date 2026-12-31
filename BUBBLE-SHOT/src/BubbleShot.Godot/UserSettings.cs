using System;
using BubbleShot.Simulation;
using Godot;

namespace BubbleShot.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://bubble_shot_settings.cfg";
    private const string Section = "settings";

    public float UiScale { get; set; } = 1.0f;
    public BubblePaletteId PaletteId { get; set; } = BubblePaletteId.NeonCristal;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public bool ShowSymbols { get; set; } = true;
    public AimGuideMode AimGuide { get; set; } = AimGuideMode.Completa;
    public int SelectedLevel { get; set; } = 1;
    public BubbleShotMode SelectedMode { get; set; } = BubbleShotMode.Puzzle;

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
        if (Enum.IsDefined(typeof(BubblePaletteId), paletteInt))
        {
            settings.PaletteId = (BubblePaletteId)paletteInt;
        }

        settings.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", false);
        settings.Muted = (bool)cfg.GetValue(Section, "muted", false);
        settings.ShowSymbols = (bool)cfg.GetValue(Section, "show_symbols", true);

        int guideInt = (int)cfg.GetValue(Section, "aim_guide", 0);
        if (Enum.IsDefined(typeof(AimGuideMode), guideInt))
        {
            settings.AimGuide = (AimGuideMode)guideInt;
        }

        settings.SelectedLevel = Math.Clamp((int)cfg.GetValue(Section, "selected_level", 1), 1, LevelCatalog.TotalLevels);

        int modeInt = (int)cfg.GetValue(Section, "selected_mode", 0);
        if (Enum.IsDefined(typeof(BubbleShotMode), modeInt))
        {
            settings.SelectedMode = (BubbleShotMode)modeInt;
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
        cfg.SetValue(Section, "show_symbols", ShowSymbols);
        cfg.SetValue(Section, "aim_guide", (int)AimGuide);
        cfg.SetValue(Section, "selected_level", Math.Clamp(SelectedLevel, 1, LevelCatalog.TotalLevels));
        cfg.SetValue(Section, "selected_mode", (int)SelectedMode);
        cfg.Save(SettingsPath);
    }
}
