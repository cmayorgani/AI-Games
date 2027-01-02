using Godot;

namespace FlightSim.GodotUi;

public sealed record GamePalette(
    string Id,
    string DisplayName,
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
    Color HudGreen,
    Color HudAmber,
    Color HudCyan,
    Color PfdSky,
    Color PfdGround);

public static class GameTheme
{
    public const int BaseFontSize = 16;
    public const int SmallFontSize = 13;
    public const int HeaderFontSize = 20;
    public const int TitleFontSize = 34;

    public static readonly GamePalette[] Palettes =
    {
        new(
            "night_cockpit",
            "Cabina Nocturna",
            new Color("#060B14"),
            new Color(0.043f, 0.075f, 0.133f, 0.90f),
            new Color("#111E33"),
            new Color("#162844"),
            new Color("#2563EB"),
            new Color("#38BDF8"),
            new Color("#F1F5F9"),
            new Color("#94A3B8"),
            new Color("#22C55E"),
            new Color("#F59E0B"),
            new Color("#EF4444"),
            new Color("#4ADE80"),
            new Color("#FBBF24"),
            new Color("#38BDF8"),
            new Color("#0C4A6E"),
            new Color("#5C3A21")),

        new(
            "day_horizon",
            "Horizonte Día",
            new Color("#0F1C2E"),
            new Color(0.086f, 0.145f, 0.224f, 0.88f),
            new Color("#1B2D45"),
            new Color("#233A59"),
            new Color("#60A5FA"),
            new Color("#7DD3FC"),
            new Color("#F8FAFC"),
            new Color("#CBD5E1"),
            new Color("#4ADE80"),
            new Color("#FCD34D"),
            new Color("#F87171"),
            new Color("#22C55E"),
            new Color("#F59E0B"),
            new Color("#38BDF8"),
            new Color("#0284C7"),
            new Color("#78350F")),

        new(
            "high_contrast",
            "Alto Contraste",
            new Color("#000000"),
            new Color(0.02f, 0.02f, 0.02f, 0.96f),
            new Color("#141414"),
            new Color("#262626"),
            new Color("#FFFFFF"),
            new Color("#FACC15"),
            new Color("#FFFFFF"),
            new Color("#E5E5E5"),
            new Color("#4ADE80"),
            new Color("#FACC15"),
            new Color("#FF4D4D"),
            new Color("#00FF66"),
            new Color("#FFEE00"),
            new Color("#00FFFF"),
            new Color("#0033AA"),
            new Color("#4A2500"))
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static StyleBoxFlat MakePanelStyle(Color bg, Color border, int borderWidth = 1, int radius = 6, int pad = 8)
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

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", p.BgWindow);
        theme.SetColor("font_pressed_color", "Button", p.BgWindow);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Darkened(0.25f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.BgCard, p.Border, 1, 5, 6));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Lightened(0.15f), p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.BgPanel.Darkened(0.15f), p.Border.Darkened(0.45f), 1, 5, 6));

        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.BgPanel, p.Border, 1, 6, 8));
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
