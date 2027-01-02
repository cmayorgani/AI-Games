namespace AiGamesHub.Simulation;

public static class HubFilter
{
    public static IReadOnlyList<HubGameEntry> Filter(
        IEnumerable<HubGameEntry> games,
        GameCategory category,
        string? searchQuery)
        => Filter(games as IReadOnlyList<HubGameEntry> ?? games.ToArray(), category, searchQuery, onlyFavorites: false, favoriteSlugs: null);

    public static IReadOnlyList<HubGameEntry> Filter(
        IReadOnlyList<HubGameEntry> games,
        GameCategory category,
        string? search,
        bool onlyFavorites,
        IReadOnlyCollection<string>? favoriteSlugs)
    {
        string q = (search ?? "").Trim();
        HashSet<string>? favSet = null;
        if (onlyFavorites)
        {
            favSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (favoriteSlugs != null)
            {
                foreach (string slug in favoriteSlugs)
                {
                    if (!string.IsNullOrWhiteSpace(slug))
                    {
                        favSet.Add(slug.Trim());
                    }
                }
            }
        }

        return games
            .Where(g => category == GameCategory.Todos || g.Category == category)
            .Where(g => !onlyFavorites || (favSet != null && favSet.Contains(g.Slug)))
            .Where(g =>
                string.IsNullOrEmpty(q)
                || g.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || g.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                || g.Slug.Contains(q, StringComparison.OrdinalIgnoreCase)
                || HubCatalog.CategoryLabel(g.Category).Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    public static List<string> PushRecent(IEnumerable<string>? current, string slug, int max = 4)
    {
        var result = new List<string>();
        if (max <= 0) return result;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        string trimmedSlug = (slug ?? "").Trim();
        if (!string.IsNullOrEmpty(trimmedSlug) && seen.Add(trimmedSlug))
        {
            result.Add(trimmedSlug);
        }

        if (current != null)
        {
            foreach (string item in current)
            {
                if (result.Count >= max) break;
                string trimmed = (item ?? "").Trim();
                if (!string.IsNullOrEmpty(trimmed) && seen.Add(trimmed))
                {
                    result.Add(trimmed);
                }
            }
        }

        return result;
    }

    public static IReadOnlyList<HubGameEntry> ResolveRecents(
        IReadOnlyList<HubGameEntry> games,
        IEnumerable<string>? recentSlugs)
    {
        if (games.Count == 0 || recentSlugs == null)
        {
            return Array.Empty<HubGameEntry>();
        }

        var bySlug = new Dictionary<string, HubGameEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var game in games)
        {
            bySlug.TryAdd(game.Slug, game);
        }

        var resolved = new List<HubGameEntry>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string rawSlug in recentSlugs)
        {
            string slug = (rawSlug ?? "").Trim();
            if (slug.Length == 0 || !seen.Add(slug)) continue;
            if (bySlug.TryGetValue(slug, out var entry))
            {
                resolved.Add(entry);
            }
        }

        return resolved;
    }

    public static string? ResolveExecutablePath(
        HubGameEntry game,
        string? repoRoot,
        bool isWindows,
        Func<string, bool> fileExists)
    {
        var candidates = new List<string>();
        string binary = isWindows ? game.WindowsBinaryName : game.LinuxBinaryName;
        string subDir = isWindows ? "windows" : "linux";

        if (!string.IsNullOrWhiteSpace(repoRoot))
        {
            candidates.Add(Path.Combine(repoRoot, game.FolderName, "build", subDir, binary));
        }

        if (isWindows)
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localApp))
            {
                candidates.Add(Path.Combine(localApp, "AI-Games", game.WindowsInstallFolder, binary));
            }
        }
        else
        {
            candidates.Add(Path.Combine("/opt/ai-games", game.Slug, binary));
            candidates.Add(Path.Combine("/usr/bin", game.Slug));
        }

        return candidates.FirstOrDefault(fileExists);
    }

    public static int ComputeGridColumns(
        float availableWidth,
        float minCardWidth = 490f,
        float hSeparation = 16f,
        int maxColumns = 4)
    {
        if (availableWidth <= 0f || minCardWidth <= 0f) return 1;
        int cols = (int)MathF.Floor((availableWidth + hSeparation) / (minCardWidth + hSeparation));
        return Math.Clamp(cols, 1, Math.Max(1, maxColumns));
    }

    public static string? FindRepoRoot(string startDir, Func<string, bool> dirExists)
    {
        string? cur = startDir;
        for (int i = 0; i < 6 && !string.IsNullOrEmpty(cur); i++)
        {
            if (dirExists(Path.Combine(cur, "ATC")) && dirExists(Path.Combine(cur, "TETRIS")))
            {
                return cur;
            }
            cur = Path.GetDirectoryName(cur);
        }
        return null;
    }
}
