namespace AiGamesHub.Simulation;

public static class HubFilter
{
    public static IReadOnlyList<HubGameEntry> Filter(
        IEnumerable<HubGameEntry> games,
        GameCategory category,
        string? searchQuery)
    {
        string q = (searchQuery ?? "").Trim();
        return games
            .Where(g => category == GameCategory.Todos || g.Category == category)
            .Where(g =>
                string.IsNullOrEmpty(q)
                || g.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
                || g.Description.Contains(q, StringComparison.OrdinalIgnoreCase)
                || g.Slug.Contains(q, StringComparison.OrdinalIgnoreCase)
                || HubCatalog.CategoryLabel(g.Category).Contains(q, StringComparison.OrdinalIgnoreCase))
            .ToArray();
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
