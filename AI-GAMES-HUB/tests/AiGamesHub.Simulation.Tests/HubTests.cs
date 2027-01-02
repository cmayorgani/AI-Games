using AiGamesHub.Simulation;

namespace AiGamesHub.Simulation.Tests;

public sealed class HubTests
{
    [Fact]
    public void Catalog_ContainsAllTwentyThreeGamesWithUniqueSlugs()
    {
        Assert.Equal(23, HubCatalog.Games.Count);
        Assert.Equal(23, HubCatalog.Games.Select(g => g.Slug).Distinct().Count());
    }

    [Fact]
    public void Filter_ByCategoryReturnsExpectedGroups()
    {
        Assert.Equal(8, HubFilter.Filter(HubCatalog.Games, GameCategory.Simulacion, null).Count);
        Assert.Equal(2, HubFilter.Filter(HubCatalog.Games, GameCategory.Carreras, null).Count);
        Assert.Equal(4, HubFilter.Filter(HubCatalog.Games, GameCategory.Puzzle, null).Count);
        Assert.Equal(9, HubFilter.Filter(HubCatalog.Games, GameCategory.Arcade, null).Count);
        Assert.Equal(23, HubFilter.Filter(HubCatalog.Games, GameCategory.Todos, null).Count);
    }

    [Fact]
    public void Filter_BySearchQueryMatchesTitleDescriptionOrSlug()
    {
        var sub = HubFilter.Filter(HubCatalog.Games, GameCategory.Todos, "termoclina");
        Assert.Single(sub);
        Assert.Equal("submarine", sub[0].Slug);

        var tet = HubFilter.Filter(HubCatalog.Games, GameCategory.Puzzle, "t-spin");
        Assert.Single(tet);
        Assert.Equal("tetris", tet[0].Slug);
    }

    [Fact]
    public void ResolveExecutablePath_PrefersRepoLocalBuild()
    {
        var atc = HubCatalog.Games.First(g => g.Slug == "atc");
        string expected = Path.Combine("/repo", "ATC", "build", "linux", "ATC-Linux.x86_64");
        string? resolved = HubFilter.ResolveExecutablePath(atc, "/repo", isWindows: false, p => p == expected);
        Assert.Equal(expected, resolved);
    }

    [Fact]
    public void ResolveExecutablePath_FallsBackToOptOnLinux()
    {
        var tetris = HubCatalog.Games.First(g => g.Slug == "tetris");
        string optPath = "/opt/ai-games/tetris/Tetris-Linux.x86_64";
        string? resolved = HubFilter.ResolveExecutablePath(tetris, "/repo", isWindows: false, p => p == optPath);
        Assert.Equal(optPath, resolved);
    }

    [Fact]
    public void ResolveExecutablePath_ReturnsNullWhenMissing()
    {
        var pong = HubCatalog.Games.First(g => g.Slug == "pong");
        Assert.Null(HubFilter.ResolveExecutablePath(pong, "/repo", isWindows: false, _ => false));
    }

    [Fact]
    public void FindRepoRoot_DetectsParentDirectoryContainingGames()
    {
        string? found = HubFilter.FindRepoRoot(
            "/home/user/AI-Games/AI-GAMES-HUB",
            d => d is "/home/user/AI-Games/ATC" or "/home/user/AI-Games/TETRIS");
        Assert.Equal("/home/user/AI-Games", found);
    }

    [Fact]
    public void CategoryLabel_CoversAllEnumValues()
    {
        foreach (GameCategory c in Enum.GetValues<GameCategory>())
        {
            Assert.False(string.IsNullOrWhiteSpace(HubCatalog.CategoryLabel(c)));
        }
    }

    [Theory]
    [InlineData(1872f, 3)]
    [InlineData(1488f, 2)]
    [InlineData(1232f, 2)]
    [InlineData(1049f, 2)]
    [InlineData(912f, 1)]
    [InlineData(2100f, 4)]
    [InlineData(300f, 1)]
    [InlineData(0f, 1)]
    public void ComputeGridColumns_ReflowsAcrossZoomWidths(float availableWidth, int expectedColumns)
    {
        Assert.Equal(expectedColumns, HubFilter.ComputeGridColumns(availableWidth));
    }

    [Fact]
    public void Filter_OnlyFavoritesFiltersBySlugCaseInsensitively()
    {
        var favorites = new[] { "ATC", "tetris" };
        var result = HubFilter.Filter(HubCatalog.Games, GameCategory.Todos, null, onlyFavorites: true, favorites);
        Assert.Equal(2, result.Count);
        Assert.Contains(result, g => g.Slug == "atc");
        Assert.Contains(result, g => g.Slug == "tetris");

        var filteredCat = HubFilter.Filter(HubCatalog.Games, GameCategory.Puzzle, "t-spin", onlyFavorites: true, favorites);
        Assert.Single(filteredCat);
        Assert.Equal("tetris", filteredCat[0].Slug);
    }

    [Fact]
    public void Filter_OnlyFavoritesWithEmptyOrNullSetReturnsEmpty()
    {
        Assert.Empty(HubFilter.Filter(HubCatalog.Games, GameCategory.Todos, null, onlyFavorites: true, null));
        Assert.Empty(HubFilter.Filter(HubCatalog.Games, GameCategory.Todos, null, onlyFavorites: true, Array.Empty<string>()));
    }

    [Fact]
    public void Filter_ThreeParameterOverloadMatchesFiveParameterDefault()
    {
        var threeArg = HubFilter.Filter(HubCatalog.Games, GameCategory.Simulacion, "radar");
        var fiveArg = HubFilter.Filter(HubCatalog.Games, GameCategory.Simulacion, "radar", onlyFavorites: false, favoriteSlugs: null);
        Assert.Equal(fiveArg.Select(g => g.Slug), threeArg.Select(g => g.Slug));
    }

    [Fact]
    public void PushRecent_MovesToFrontDeduplicatesAndCaps()
    {
        var start = new[] { "atc", "f1", "tetris", "pong" };
        var moved = HubFilter.PushRecent(start, "TETRIS", max: 4);
        Assert.Equal(new[] { "TETRIS", "atc", "f1", "pong" }, moved);

        var capped = HubFilter.PushRecent(moved, "sokoban", max: 4);
        Assert.Equal(new[] { "sokoban", "TETRIS", "atc", "f1" }, capped);

        var fromNull = HubFilter.PushRecent(null, "pinball", max: 4);
        Assert.Equal(new[] { "pinball" }, fromNull);
    }

    [Fact]
    public void ResolveRecents_PreservesOrderSkipsUnknownAndDuplicates()
    {
        var resolved = HubFilter.ResolveRecents(
            HubCatalog.Games,
            new[] { "tetris", "no-such-game", "ATC", "tetris", "  ", "pong" });
        Assert.Equal(new[] { "tetris", "atc", "pong" }, resolved.Select(g => g.Slug));
        Assert.Empty(HubFilter.ResolveRecents(HubCatalog.Games, null));
    }
}
