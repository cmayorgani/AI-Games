using Godot;
using RailDispatch.Simulation;

namespace RailDispatch.GodotUi;

public sealed record GamePalette(
    string Id,
    string DisplayName,
    bool IsHighContrast,
    Color BgWindow,
    Color BgPanel,
    Color BgCard,
    Color BgHeader,
    Color Border,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color Success,
    Color Warning,
    Color Danger,
    Color TerrainBase,
    Color TerrainContour,
    Color TerrainHigh,
    Color RiverDeep,
    Color RiverEdge,
    Color RiverHighlight,
    Color RidgeRock,
    Color RidgeSnow,
    Color CityBlock,
    Color ForestDot,
    Color Ballast,
    Color Sleeper,
    Color RailSteel,
    Color RailGleam,
    Color BridgeSteel,
    Color TunnelStone,
    Color PlatformConcrete,
    Color GridLine);

public static class GameTheme
{
    public const int BaseFontSize = 18;
    public const int SmallFontSize = 15;
    public const int HeaderFontSize = 22;
    public const int TitleFontSize = 36;

    public static readonly GamePalette[] Palettes =
    {
        // 1. Cartográfico Alpino (crisp blueprint-meets-topographic daytime dispatch table)
        new(
            "alpine",
            "Cartográfico Alpino",
            false,
            new Color("#101A24"),
            new Color("#162330"),
            new Color("#1E2F40"),
            new Color("#24394E"),
            new Color("#4A6B8A"),
            new Color("#F59E0B"),
            new Color("#F1F5F9"),
            new Color("#A8BDD0"),
            new Color("#22C55E"),
            new Color("#FBBF24"),
            new Color("#EF4444"),
            new Color("#D8DFC8"), // warm alpine meadow / parchment
            new Color("#C3CDB2"),
            new Color("#B2B99E"),
            new Color("#3B82A8"),
            new Color("#64A8C7"),
            new Color("#A5D8EC"),
            new Color("#7A756E"),
            new Color("#E8E6DF"),
            new Color("#C4BEAF"),
            new Color("#6E8B5E"),
            new Color("#7D766B"),
            new Color("#4E3C2C"),
            new Color("#CBD5E1"),
            new Color("#FFFFFF"),
            new Color("#334155"),
            new Color("#57534E"),
            new Color("#94A3B8"),
            new Color(0.28f, 0.36f, 0.25f, 0.14f)),
        // 2. Despacho Nocturno (midnight CTC railway operations room)
        new(
            "night",
            "Despacho Nocturno",
            false,
            new Color("#070B12"),
            new Color("#0D1420"),
            new Color("#141F30"),
            new Color("#19273D"),
            new Color("#3B82F6"),
            new Color("#38BDF8"),
            new Color("#F1F5F9"),
            new Color("#94A3B8"),
            new Color("#34D399"),
            new Color("#FBBF24"),
            new Color("#F87171"),
            new Color("#101A26"),
            new Color("#162334"),
            new Color("#1D2E44"),
            new Color("#0C3554"),
            new Color("#14537A"),
            new Color("#38BDF8"),
            new Color("#283447"),
            new Color("#586B84"),
            new Color("#1E293B"),
            new Color("#193836"),
            new Color("#2B3544"),
            new Color("#1C222D"),
            new Color("#94A3B8"),
            new Color("#E2E8F0"),
            new Color("#475569"),
            new Color("#334155"),
            new Color("#334155"),
            new Color(0.22f, 0.56f, 0.90f, 0.14f)),
        // 3. Alto Contraste (WCAG maximal clarity, minimal background noise)
        new(
            "high_contrast",
            "Alto Contraste",
            true,
            new Color("#000000"),
            new Color("#0A0A0A"),
            new Color("#161616"),
            new Color("#222222"),
            new Color("#FFFFFF"),
            new Color("#FACC15"),
            new Color("#FFFFFF"),
            new Color("#E5E5E5"),
            new Color("#4ADE80"),
            new Color("#FACC15"),
            new Color("#FF4D4D"),
            new Color("#080808"),
            new Color("#1B1B1B"),
            new Color("#2A2A2A"),
            new Color("#003A6B"),
            new Color("#38BDF8"),
            new Color("#FFFFFF"),
            new Color("#3D3D3D"),
            new Color("#D4D4D4"),
            new Color("#262626"),
            new Color("#1F4D2B"),
            new Color("#383838"),
            new Color("#1A1A1A"),
            new Color("#F8FAFC"),
            new Color("#FFFFFF"),
            new Color("#FACC15"),
            new Color("#E5E5E5"),
            new Color("#FFFFFF"),
            new Color(1.0f, 1.0f, 1.0f, 0.16f))
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static Color GetTrainColor(TrainType type) => type switch
    {
        TrainType.Commuter => new Color("#2563EB"),
        TrainType.Freight => new Color("#D97706"),
        TrainType.Express => new Color("#DC2626"),
        _ => new Color("#94A3B8")
    };

    public static Color GetTrainAccent(TrainType type) => type switch
    {
        TrainType.Commuter => new Color("#BAE6FD"),
        TrainType.Freight => new Color("#FEF3C7"),
        TrainType.Express => new Color("#F8FAFC"),
        _ => new Color("#FFFFFF")
    };

    public static Color GetSignalColor(SignalAspect aspect) => aspect switch
    {
        SignalAspect.Green => new Color("#22C55E"),
        SignalAspect.Yellow => new Color("#FACC15"),
        SignalAspect.Red => new Color("#EF4444"),
        _ => new Color("#94A3B8")
    };

    public static StyleBoxFlat MakePanelStyle(Color bg, Color border, int borderWidth = 2, int radius = 6, int pad = 8)
    {
        return new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomLeft = radius,
            CornerRadiusBottomRight = radius,
            ContentMarginLeft = pad,
            ContentMarginRight = pad,
            ContentMarginTop = pad,
            ContentMarginBottom = pad
        };
    }

    public static Theme BuildTheme(GamePalette p)
    {
        var theme = new Theme();
        theme.DefaultFontSize = BaseFontSize;

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", p.BgWindow);
        theme.SetColor("font_pressed_color", "Button", p.BgWindow);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Darkened(0.28f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.BgCard, p.Border, 1, 5, 6));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Lightened(0.15f), p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.BgPanel.Darkened(0.15f), p.Border.Darkened(0.45f), 1, 5, 6));

        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.BgPanel, p.Border, 2, 6, 8));
        theme.SetColor("font_color", "CheckBox", p.TextPrimary);
        theme.SetFontSize("font_size", "CheckBox", BaseFontSize - 1);

        theme.SetColor("font_color", "OptionButton", p.TextPrimary);
        theme.SetStylebox("normal", "OptionButton", MakePanelStyle(p.BgCard, p.Border, 1, 5, 6));
        theme.SetStylebox("hover", "OptionButton", MakePanelStyle(p.BgHeader, p.Accent, 1, 5, 6));

        theme.SetStylebox("background", "ProgressBar", MakePanelStyle(p.BgWindow, p.Border.Darkened(0.3f), 1, 3, 1));
        theme.SetStylebox("fill", "ProgressBar", MakePanelStyle(p.Accent, p.Accent, 0, 2, 0));

        return theme;
    }
}
