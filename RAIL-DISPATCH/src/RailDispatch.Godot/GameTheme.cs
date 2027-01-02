using Godot;
using RailDispatch.Simulation;

namespace RailDispatch.GodotUi;

public sealed record GamePalette(
    string Id,
    string DisplayName,
    bool IsDark,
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
        // 0. Modo Oscuro (Default — midnight CTC railway operations room)
        new(
            "dark",
            "Modo Oscuro",
            true,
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
        // 1. Modo Claro (clean daytime topographic dispatch board)
        new(
            "light",
            "Modo Claro",
            false,
            false,
            new Color("#E8E6DF"),
            new Color("#FFFFFF"),
            new Color("#F3F1EA"),
            new Color("#EBE8DF"),
            new Color("#B4AEA0"),
            new Color("#1D4ED8"),
            new Color("#18202C"),
            new Color("#4B5563"),
            new Color("#15803D"),
            new Color("#D97706"),
            new Color("#DC2626"),
            new Color("#DCE3CE"),
            new Color("#C6D0B4"),
            new Color("#B4BC9F"),
            new Color("#3B82A8"),
            new Color("#64A8C7"),
            new Color("#A5D8EC"),
            new Color("#7A756E"),
            new Color("#EBE9E2"),
            new Color("#C6C0B1"),
            new Color("#6E8B5E"),
            new Color("#7D766B"),
            new Color("#4E3C2C"),
            new Color("#CBD5E1"),
            new Color("#FFFFFF"),
            new Color("#334155"),
            new Color("#57534E"),
            new Color("#94A3B8"),
            new Color(0.24f, 0.30f, 0.22f, 0.12f))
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
        var theme = new Theme
        {
            DefaultFontSize = BaseFontSize
        };

        Color hoverText = p.IsDark ? p.BgWindow : new Color("#FFFFFF");

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        // Buttons
        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", hoverText);
        theme.SetColor("font_pressed_color", "Button", hoverText);
        theme.SetColor("font_hover_pressed_color", "Button", hoverText);
        theme.SetColor("font_focus_color", "Button", p.TextPrimary);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Lerp(p.BgPanel, 0.45f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.BgCard, p.Border, 1, 5, 6));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.Accent, 1, 5, 6));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Darkened(0.12f), p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("focus", "Button", MakePanelStyle(p.BgCard, p.Accent, 2, 5, 6));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.BgPanel, p.Border.Lerp(p.BgPanel, 0.55f), 1, 5, 6));

        // PanelContainer
        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.BgPanel, p.Border, 2, 6, 8));

        // CheckBox (all states so text is never invisible)
        theme.SetColor("font_color", "CheckBox", p.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", p.Accent);
        theme.SetColor("font_pressed_color", "CheckBox", p.TextPrimary);
        theme.SetColor("font_hover_pressed_color", "CheckBox", p.Accent);
        theme.SetColor("font_focus_color", "CheckBox", p.TextPrimary);
        theme.SetFontSize("font_size", "CheckBox", BaseFontSize - 1);
        var transparentBox = new StyleBoxEmpty();
        theme.SetStylebox("normal", "CheckBox", transparentBox);
        theme.SetStylebox("hover", "CheckBox", transparentBox);
        theme.SetStylebox("pressed", "CheckBox", transparentBox);
        theme.SetStylebox("hover_pressed", "CheckBox", transparentBox);
        theme.SetStylebox("focus", "CheckBox", transparentBox);

        // OptionButton (all states)
        theme.SetColor("font_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_hover_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_pressed_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_hover_pressed_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_focus_color", "OptionButton", p.TextPrimary);
        theme.SetStylebox("normal", "OptionButton", MakePanelStyle(p.BgCard, p.Border, 1, 5, 6));
        theme.SetStylebox("hover", "OptionButton", MakePanelStyle(p.BgHeader, p.Accent, 2, 5, 6));
        theme.SetStylebox("pressed", "OptionButton", MakePanelStyle(p.BgHeader, p.Accent, 2, 5, 6));
        theme.SetStylebox("focus", "OptionButton", MakePanelStyle(p.BgCard, p.Accent, 2, 5, 6));

        // PopupMenu (dropdowns match theme)
        theme.SetStylebox("panel", "PopupMenu", MakePanelStyle(p.BgPanel, p.Border, 2, 8, 6));
        theme.SetStylebox("hover", "PopupMenu", MakePanelStyle(p.Accent, p.Accent, 0, 5, 4));
        theme.SetColor("font_color", "PopupMenu", p.TextPrimary);
        theme.SetColor("font_hover_color", "PopupMenu", hoverText);
        theme.SetColor("font_disabled_color", "PopupMenu", p.TextMuted);
        theme.SetFontSize("font_size", "PopupMenu", SmallFontSize + 1);

        // ProgressBar
        theme.SetStylebox("background", "ProgressBar", MakePanelStyle(p.BgCard, p.Border, 1, 3, 1));
        theme.SetStylebox("fill", "ProgressBar", MakePanelStyle(p.Accent, p.Accent, 0, 2, 0));

        return theme;
    }
}
