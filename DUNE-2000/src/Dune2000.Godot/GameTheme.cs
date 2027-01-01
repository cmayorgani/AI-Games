using Godot;
using Dune2000.Simulation;

namespace Dune2000.GodotUi;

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
    Color SandLight,
    Color SandDark,
    Color DuneShade,
    Color RockBase,
    Color RockEdge,
    Color ConcreteBase,
    Color CliffBase,
    Color CliffTop,
    Color SpiceLight,
    Color SpiceRich,
    Color FogUnexplored,
    Color FogExplored);

public static class GameTheme
{
    public const int BaseFontSize = 18;
    public const int SmallFontSize = 15;
    public const int HeaderFontSize = 22;
    public const int TitleFontSize = 36;

    public static readonly GamePalette[] Palettes =
    {
        new(
            "arrakis",
            "Dunas de Arrakis",
            new Color("#1C1009"),
            new Color("#28170D"),
            new Color("#362013"),
            new Color("#452716"),
            new Color("#B45309"),
            new Color("#F59E0B"),
            new Color("#FEF3C7"),
            new Color("#D6B892"),
            new Color("#22C55E"),
            new Color("#F59E0B"),
            new Color("#EF4444"),
            new Color("#C89254"),
            new Color("#B87E43"),
            new Color("#9E6630"),
            new Color("#6D5B4E"),
            new Color("#4D3E34"),
            new Color("#8C877F"),
            new Color("#3F2A1E"),
            new Color("#5A3E2D"),
            new Color("#D96A1E"),
            new Color("#F97316"),
            new Color("#0F0804"),
            new Color(0.08f, 0.04f, 0.02f, 0.48f)),
        new(
            "night",
            "Táctico Nocturno",
            new Color("#0B111C"),
            new Color("#111A29"),
            new Color("#192538"),
            new Color("#1E2E46"),
            new Color("#3B82F6"),
            new Color("#38BDF8"),
            new Color("#F1F5F9"),
            new Color("#94A3B8"),
            new Color("#34D399"),
            new Color("#FBBF24"),
            new Color("#F87171"),
            new Color("#4B4740"),
            new Color("#3E3A34"),
            new Color("#302C26"),
            new Color("#3B4554"),
            new Color("#252D38"),
            new Color("#566170"),
            new Color("#1E242E"),
            new Color("#2F3947"),
            new Color("#B45309"),
            new Color("#EA580C"),
            new Color("#05080E"),
            new Color(0.03f, 0.05f, 0.09f, 0.56f)),
        new(
            "high_contrast",
            "Alto Contraste",
            new Color("#000000"),
            new Color("#0D0D0D"),
            new Color("#1A1A1A"),
            new Color("#262626"),
            new Color("#FFFFFF"),
            new Color("#FACC15"),
            new Color("#FFFFFF"),
            new Color("#E5E5E5"),
            new Color("#4ADE80"),
            new Color("#FACC15"),
            new Color("#FF4D4D"),
            new Color("#B58952"),
            new Color("#9B6E3A"),
            new Color("#7B5326"),
            new Color("#666666"),
            new Color("#333333"),
            new Color("#A3A3A3"),
            new Color("#262626"),
            new Color("#4A4A4A"),
            new Color("#FF8C00"),
            new Color("#FF4500"),
            new Color("#000000"),
            new Color(0f, 0f, 0f, 0.55f))
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static Color GetHouseColor(HouseId house) => house switch
    {
        HouseId.Atreides => new Color("#2563EB"),
        HouseId.Harkonnen => new Color("#DC2626"),
        HouseId.Ordos => new Color("#16A34A"),
        _ => new Color("#9CA3AF")
    };

    public static Color GetHouseAccent(HouseId house) => house switch
    {
        HouseId.Atreides => new Color("#38BDF8"),
        HouseId.Harkonnen => new Color("#F97316"),
        HouseId.Ordos => new Color("#4ADE80"),
        _ => new Color("#E5E7EB")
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
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Darkened(0.25f));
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
