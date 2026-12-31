using Godot;
using Tetris.Simulation;

namespace Tetris.GodotUi;

public sealed class UserSettings
{
    private const string SettingsPath = "user://tetris_settings.cfg";
    private const string Section = "tetris";

    public TetrisPaletteId PaletteId { get; set; } = TetrisPaletteId.NeonArcade;
    public float UiScale { get; set; } = 1.0f;
    public bool ShowGhost { get; set; } = true;
    public bool ShowPatterns { get; set; } = true;
    public bool ReducedMotion { get; set; }
    public bool Muted { get; set; }
    public int HighScoreMarathon { get; set; }
    public double BestSprintSeconds { get; set; }
    public int HighScoreUltra { get; set; }

    public int GetHighScore(TetrisMode mode) => mode switch
    {
        TetrisMode.Ultra2Min => HighScoreUltra,
        _ => HighScoreMarathon
    };

    public void RecordResult(TetrisSummary summary)
    {
        bool changed = false;
        if (summary.Mode == TetrisMode.Maraton && summary.FinalScore > HighScoreMarathon)
        {
            HighScoreMarathon = summary.FinalScore;
            changed = true;
        }
        else if (summary.Mode == TetrisMode.Ultra2Min && summary.FinalScore > HighScoreUltra)
        {
            HighScoreUltra = summary.FinalScore;
            changed = true;
        }
        else if (summary.Mode == TetrisMode.Sprint40 && summary.IsVictory &&
                 (BestSprintSeconds <= 0.0 || summary.ElapsedSeconds < BestSprintSeconds))
        {
            BestSprintSeconds = summary.ElapsedSeconds;
            changed = true;
        }

        if (changed)
        {
            Save();
        }
    }

    public static UserSettings Load()
    {
        var settings = new UserSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok)
        {
            return settings;
        }

        settings.PaletteId = (TetrisPaletteId)(int)cfg.GetValue(Section, "palette_id", (int)settings.PaletteId);
        settings.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", settings.UiScale), 1.0f, 2.0f);
        settings.ShowGhost = (bool)cfg.GetValue(Section, "show_ghost", settings.ShowGhost);
        settings.ShowPatterns = (bool)cfg.GetValue(Section, "show_patterns", settings.ShowPatterns);
        settings.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", settings.ReducedMotion);
        settings.Muted = (bool)cfg.GetValue(Section, "muted", settings.Muted);
        settings.HighScoreMarathon = (int)cfg.GetValue(Section, "high_score_marathon", 0);
        settings.BestSprintSeconds = (double)cfg.GetValue(Section, "best_sprint_seconds", 0.0);
        settings.HighScoreUltra = (int)cfg.GetValue(Section, "high_score_ultra", 0);
        return settings;
    }

    public void Save()
    {
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.SetValue(Section, "show_ghost", ShowGhost);
        cfg.SetValue(Section, "show_patterns", ShowPatterns);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.SetValue(Section, "muted", Muted);
        cfg.SetValue(Section, "high_score_marathon", HighScoreMarathon);
        cfg.SetValue(Section, "best_sprint_seconds", BestSprintSeconds);
        cfg.SetValue(Section, "high_score_ultra", HighScoreUltra);
        cfg.Save(SettingsPath);
    }
}
