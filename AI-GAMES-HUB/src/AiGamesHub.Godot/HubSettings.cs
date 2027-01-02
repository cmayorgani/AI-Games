using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using AiGamesHub.Simulation;
using Godot;

namespace AiGamesHub.GodotUi;

public sealed class HubSettings
{
    public const int MaxRecents = 4;
    private const string SettingsFileName = "ai_games_hub_settings.cfg";
    private const string SettingsPath = "user://" + SettingsFileName;
    private const string Section = "hub";

    public HubPaletteId PaletteId { get; set; } = HubPaletteId.AzulEspacial;
    public float UiScale { get; set; } = 1.0f;
    public bool ReducedMotion { get; set; }
    public List<string> FavoriteSlugs { get; set; } = new();
    public List<string> RecentSlugs { get; set; } = new();

    public bool IsFavorite(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return false;
        string trimmed = slug.Trim();
        return FavoriteSlugs.Any(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
    }

    public bool ToggleFavorite(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return false;
        string trimmed = slug.Trim();
        int idx = FavoriteSlugs.FindIndex(s => string.Equals(s, trimmed, StringComparison.OrdinalIgnoreCase));
        if (idx >= 0)
        {
            FavoriteSlugs.RemoveAt(idx);
            return false;
        }
        FavoriteSlugs.Add(trimmed);
        return true;
    }

    public void RecordRecent(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return;
        RecentSlugs = HubFilter.PushRecent(RecentSlugs, slug, MaxRecents);
    }

    public static HubSettings Load()
    {
        var s = new HubSettings();
        var cfg = new ConfigFile();
        if (cfg.Load(SettingsPath) != Error.Ok) return s;

        s.PaletteId = (HubPaletteId)(int)cfg.GetValue(Section, "palette_id", (int)s.PaletteId);
        s.UiScale = Mathf.Clamp((float)cfg.GetValue(Section, "ui_scale", s.UiScale), 1.0f, 2.0f);
        s.ReducedMotion = (bool)cfg.GetValue(Section, "reduced_motion", s.ReducedMotion);
        s.FavoriteSlugs = ReadSlugList(cfg, "favorite_slugs", max: int.MaxValue);
        s.RecentSlugs = ReadSlugList(cfg, "recent_slugs", max: MaxRecents);
        return s;
    }

    public void Save()
    {
        NormalizeLists();
        var cfg = new ConfigFile();
        cfg.SetValue(Section, "palette_id", (int)PaletteId);
        cfg.SetValue(Section, "ui_scale", UiScale);
        cfg.SetValue(Section, "reduced_motion", ReducedMotion);
        cfg.SetValue(Section, "favorite_slugs", string.Join(",", FavoriteSlugs));
        cfg.SetValue(Section, "recent_slugs", string.Join(",", RecentSlugs));
        cfg.Save(SettingsPath);
    }

    private void NormalizeLists()
    {
        var favs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string slug in FavoriteSlugs)
        {
            string trimmed = (slug ?? "").Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                favs.Add(trimmed);
            }
        }
        FavoriteSlugs = favs;
        RecentSlugs = HubFilter.PushRecent(RecentSlugs, "", MaxRecents);
    }

    private static List<string> ReadSlugList(ConfigFile cfg, string key, int max)
    {
        if (!cfg.HasSectionKey(Section, key)) return new List<string>();
        Variant val = cfg.GetValue(Section, key, "");
        IEnumerable<string> raw;
        if (val.VariantType == Variant.Type.Array)
        {
            raw = val.AsGodotArray().Select(item => item.AsString());
        }
        else if (val.VariantType == Variant.Type.PackedStringArray)
        {
            raw = val.AsStringArray();
        }
        else
        {
            raw = val.AsString().Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string item in raw)
        {
            if (result.Count >= max) break;
            string trimmed = (item ?? "").Trim();
            if (trimmed.Length > 0 && seen.Add(trimmed))
            {
                result.Add(trimmed);
            }
        }
        return result;
    }

    public static int PropagateAccessibilityToGames(float uiScale, bool reducedMotion, string? repoRoot)
    {
        float clampedScale = Mathf.Clamp(MathF.Round(uiScale * 4f) / 4f, 1.0f, 2.0f);
        int scalePercent = Math.Clamp((int)MathF.Round(clampedScale * 100f), 100, 200);
        var candidates = CollectCandidateSettingsFiles(repoRoot);

        int updated = 0;
        foreach (string filePath in candidates)
        {
            try
            {
                string ext = Path.GetExtension(filePath);
                if (ext.Equals(".cfg", StringComparison.OrdinalIgnoreCase))
                {
                    if (UpdateCfgFile(filePath, clampedScale, reducedMotion)) updated++;
                }
                else if (ext.Equals(".json", StringComparison.OrdinalIgnoreCase))
                {
                    if (UpdateJsonFile(filePath, clampedScale, scalePercent, reducedMotion)) updated++;
                }
            }
            catch
            {
                // Skip unreadable, locked, or incompatible settings files safely.
            }
        }

        return updated;
    }

    private static HashSet<string> CollectCandidateSettingsFiles(string? repoRoot)
    {
        var files = new HashSet<string>(StringComparer.Ordinal);
        var knownNames = new HashSet<string>(
            HubCatalog.Games.Select(g => g.SettingsFileName),
            StringComparer.OrdinalIgnoreCase);

        string hubFile = Path.GetFullPath(ProjectSettings.GlobalizePath(SettingsPath));
        string? hubDir = Path.GetDirectoryName(hubFile);
        string? appUserDataDir = string.IsNullOrEmpty(hubDir) ? null : Path.GetDirectoryName(hubDir);

        if (!string.IsNullOrEmpty(appUserDataDir) && Directory.Exists(appUserDataDir))
        {
            foreach (string subDir in Directory.EnumerateDirectories(appUserDataDir))
            {
                try
                {
                    foreach (string f in Directory.EnumerateFiles(subDir))
                    {
                        string name = Path.GetFileName(f);
                        if (string.Equals(name, SettingsFileName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (knownNames.Contains(name)
                            || name.EndsWith("_settings.cfg", StringComparison.OrdinalIgnoreCase)
                            || name.EndsWith("_settings.json", StringComparison.OrdinalIgnoreCase))
                        {
                            files.Add(Path.GetFullPath(f));
                        }
                    }
                }
                catch
                {
                    // Ignore inaccessible directories.
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(repoRoot) && Directory.Exists(repoRoot))
        {
            foreach (var game in HubCatalog.Games)
            {
                string repoFile = Path.Combine(repoRoot, game.FolderName, game.SettingsFileName);
                if (File.Exists(repoFile))
                {
                    files.Add(Path.GetFullPath(repoFile));
                }
            }
        }

        files.Remove(hubFile);
        return files;
    }

    private static bool UpdateCfgFile(string path, float uiScale, bool reducedMotion)
    {
        var cfg = new ConfigFile();
        if (cfg.Load(path) != Error.Ok) return false;

        bool changed = false;
        foreach (string section in cfg.GetSections())
        {
            if (cfg.HasSectionKey(section, "ui_scale"))
            {
                cfg.SetValue(section, "ui_scale", Math.Round(uiScale, 2));
                changed = true;
            }
            if (reducedMotion && cfg.HasSectionKey(section, "reduced_motion"))
            {
                cfg.SetValue(section, "reduced_motion", true);
                changed = true;
            }
        }

        return changed && cfg.Save(path) == Error.Ok;
    }

    private static bool UpdateJsonFile(string path, float uiScale, int scalePercent, bool reducedMotion)
    {
        string text = File.ReadAllText(path);
        if (JsonNode.Parse(text) is not JsonObject obj) return false;

        bool changed = false;
        foreach (string key in obj.Select(kv => kv.Key).ToArray())
        {
            if (key.Equals("UiScalePercent", StringComparison.OrdinalIgnoreCase)
                || key.Equals("ui_scale_percent", StringComparison.OrdinalIgnoreCase))
            {
                obj[key] = scalePercent;
                changed = true;
            }
            else if (key.Equals("UiScale", StringComparison.OrdinalIgnoreCase)
                     || key.Equals("ui_scale", StringComparison.OrdinalIgnoreCase))
            {
                obj[key] = Math.Round(uiScale, 2);
                changed = true;
            }
            else if (reducedMotion && (key.Equals("ReducedMotion", StringComparison.OrdinalIgnoreCase)
                                       || key.Equals("reduced_motion", StringComparison.OrdinalIgnoreCase)))
            {
                obj[key] = true;
                changed = true;
            }
        }

        if (!changed) return false;
        string serialized = obj.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        File.WriteAllText(path, serialized + System.Environment.NewLine);
        return true;
    }
}
