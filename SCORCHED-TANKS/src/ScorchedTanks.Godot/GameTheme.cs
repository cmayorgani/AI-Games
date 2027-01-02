using Godot;
using ScorchedTanks.Simulation;

namespace ScorchedTanks.GodotUi;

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
    bool HighContrastMode);

public static class GameTheme
{
    public const int BaseFontSize = 17;
    public const int SmallFontSize = 14;
    public const int HeaderFontSize = 21;
    public const int TitleFontSize = 34;

    public static readonly GamePalette[] Palettes =
    {
        new(
            "artillery",
            "Artillería Clásica",
            new Color("#0E131D"),
            new Color("#171F2E"),
            new Color("#212C40"),
            new Color("#1C2738"),
            new Color("#475569"),
            new Color("#F59E0B"),
            new Color("#F8FAFC"),
            new Color("#CBD5E1"),
            new Color("#22C55E"),
            new Color("#F59E0B"),
            new Color("#EF4444"),
            HighContrastMode: false),
        new(
            "radar",
            "Radar Nocturno",
            new Color("#071018"),
            new Color("#0D1B26"),
            new Color("#132838"),
            new Color("#102230"),
            new Color("#0EA5E9"),
            new Color("#38BDF8"),
            new Color("#E0F2FE"),
            new Color("#94A3B8"),
            new Color("#34D399"),
            new Color("#FBBF24"),
            new Color("#FB7185"),
            HighContrastMode: false),
        new(
            "high_contrast",
            "Alto Contraste",
            new Color("#000000"),
            new Color("#0A0A0A"),
            new Color("#161616"),
            new Color("#1F1F1F"),
            new Color("#FFFFFF"),
            new Color("#FACC15"),
            new Color("#FFFFFF"),
            new Color("#E5E5E5"),
            new Color("#4ADE80"),
            new Color("#FACC15"),
            new Color("#FF4D4D"),
            HighContrastMode: true)
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static string GetEmblemGlyph(PlayerEmblem emblem) => emblem switch
    {
        PlayerEmblem.Circle => "●",
        PlayerEmblem.Diamond => "◆",
        PlayerEmblem.Triangle => "▲",
        PlayerEmblem.Square => "■",
        _ => "●"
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

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", p.BgWindow);
        theme.SetColor("font_pressed_color", "Button", p.BgWindow);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Darkened(0.35f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.BgCard, p.Border, p.HighContrastMode ? 2 : 1, 5, 6));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.TextPrimary, p.HighContrastMode ? 2 : 1, 5, 6));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Lightened(0.15f), p.TextPrimary, 1, 5, 6));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.BgPanel.Darkened(0.15f), p.Border.Darkened(0.45f), 1, 5, 6));

        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.BgPanel, p.Border, 2, 6, 8));
        theme.SetColor("font_color", "CheckBox", p.TextPrimary);
        theme.SetFontSize("font_size", "CheckBox", BaseFontSize - 1);

        theme.SetColor("font_color", "OptionButton", p.TextPrimary);
        theme.SetStylebox("normal", "OptionButton", MakePanelStyle(p.BgCard, p.Border, p.HighContrastMode ? 2 : 1, 5, 6));
        theme.SetStylebox("hover", "OptionButton", MakePanelStyle(p.BgHeader, p.Accent, 1, 5, 6));

        theme.SetStylebox("background", "ProgressBar", MakePanelStyle(p.BgWindow, p.Border.Darkened(0.25f), 1, 3, 1));
        theme.SetStylebox("fill", "ProgressBar", MakePanelStyle(p.Accent, p.Accent, 0, 2, 0));

        return theme;
    }
}
