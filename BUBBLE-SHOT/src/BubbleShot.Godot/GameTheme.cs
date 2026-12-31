using BubbleShot.Simulation;
using Godot;

namespace BubbleShot.GodotUi;

public enum BubblePaletteId
{
    NeonCristal,
    ArcadeRetro,
    AltoContraste
}

public sealed record BubblePalette(
    BubblePaletteId Id,
    string DisplayName,
    Color Bg,
    Color Surface,
    Color SurfaceAlt,
    Color BoardBg,
    Color BoardWall,
    Color CeilingBg,
    Color CeilingStripe,
    Color DangerLine,
    Color Text,
    Color TextMuted,
    Color Accent,
    Color AccentAlt,
    Color Border,
    Color GuideDirect,
    Color GuideBounce,
    Color BubbleRuby,
    Color BubbleSapphire,
    Color BubbleEmerald,
    Color BubbleAmber,
    Color BubbleAmethyst,
    Color BubbleCyan,
    Color BubbleStone)
{
    public Color GetBubbleColor(BubbleColor color) => color switch
    {
        BubbleColor.Ruby => BubbleRuby,
        BubbleColor.Sapphire => BubbleSapphire,
        BubbleColor.Emerald => BubbleEmerald,
        BubbleColor.Amber => BubbleAmber,
        BubbleColor.Amethyst => BubbleAmethyst,
        BubbleColor.Cyan => BubbleCyan,
        _ => Accent
    };
}

public static class GameTheme
{
    public static readonly BubblePalette NeonCristal = new(
        Id: BubblePaletteId.NeonCristal,
        DisplayName: "Neón Cristal",
        Bg: new Color("#090d1a"),
        Surface: new Color("#111932"),
        SurfaceAlt: new Color("#192547"),
        BoardBg: new Color("#0d152b"),
        BoardWall: new Color("#38bdf8"),
        CeilingBg: new Color("#334155"),
        CeilingStripe: new Color("#f59e0b"),
        DangerLine: new Color("#f43f5e"),
        Text: new Color("#f1f5f9"),
        TextMuted: new Color("#94a3b8"),
        Accent: new Color("#38bdf8"),
        AccentAlt: new Color("#facc15"),
        Border: new Color("#29416f"),
        GuideDirect: new Color("#7dd3fc"),
        GuideBounce: new Color("#fde047"),
        BubbleRuby: new Color("#ef4444"),
        BubbleSapphire: new Color("#2563eb"),
        BubbleEmerald: new Color("#22c55e"),
        BubbleAmber: new Color("#f59e0b"),
        BubbleAmethyst: new Color("#a855f7"),
        BubbleCyan: new Color("#06b6d4"),
        BubbleStone: new Color("#64748b"));

    public static readonly BubblePalette ArcadeRetro = new(
        Id: BubblePaletteId.ArcadeRetro,
        DisplayName: "Arcade Retro",
        Bg: new Color("#130b24"),
        Surface: new Color("#21123a"),
        SurfaceAlt: new Color("#2e1b4f"),
        BoardBg: new Color("#170d2c"),
        BoardWall: new Color("#f472b6"),
        CeilingBg: new Color("#4c1d95"),
        CeilingStripe: new Color("#2dd4bf"),
        DangerLine: new Color("#fb7185"),
        Text: new Color("#fdf4ff"),
        TextMuted: new Color("#c4b5fd"),
        Accent: new Color("#f472b6"),
        AccentAlt: new Color("#2dd4bf"),
        Border: new Color("#5b21b6"),
        GuideDirect: new Color("#f9a8d4"),
        GuideBounce: new Color("#5eead4"),
        BubbleRuby: new Color("#f43f5e"),
        BubbleSapphire: new Color("#3b82f6"),
        BubbleEmerald: new Color("#10b981"),
        BubbleAmber: new Color("#facc15"),
        BubbleAmethyst: new Color("#c084fc"),
        BubbleCyan: new Color("#22d3ee"),
        BubbleStone: new Color("#71717a"));

    // Colorblind-safe & high-contrast palette for low vision
    public static readonly BubblePalette AltoContraste = new(
        Id: BubblePaletteId.AltoContraste,
        DisplayName: "Alto Contraste (Baja Visión)",
        Bg: new Color("#000000"),
        Surface: new Color("#0f0f0f"),
        SurfaceAlt: new Color("#1f1f1f"),
        BoardBg: new Color("#050505"),
        BoardWall: new Color("#ffffff"),
        CeilingBg: new Color("#262626"),
        CeilingStripe: new Color("#ffff00"),
        DangerLine: new Color("#ff5555"),
        Text: new Color("#ffffff"),
        TextMuted: new Color("#e5e5e5"),
        Accent: new Color("#ffff00"),
        AccentAlt: new Color("#00ffff"),
        Border: new Color("#ffffff"),
        GuideDirect: new Color("#00ffff"),
        GuideBounce: new Color("#ffff00"),
        BubbleRuby: new Color("#ff3b30"),
        BubbleSapphire: new Color("#007aff"),
        BubbleEmerald: new Color("#00e676"),
        BubbleAmber: new Color("#ffea00"),
        BubbleAmethyst: new Color("#e040fb"),
        BubbleCyan: new Color("#18ffff"),
        BubbleStone: new Color("#9e9e9e"));

    public static BubblePalette Get(BubblePaletteId id) => id switch
    {
        BubblePaletteId.ArcadeRetro => ArcadeRetro,
        BubblePaletteId.AltoContraste => AltoContraste,
        _ => NeonCristal
    };

    public static string GetSymbol(BubbleColor color) => color switch
    {
        BubbleColor.Ruby => "★",
        BubbleColor.Sapphire => "◆",
        BubbleColor.Emerald => "▲",
        BubbleColor.Amber => "◎",
        BubbleColor.Amethyst => "■",
        BubbleColor.Cyan => "✚",
        _ => "●"
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 2, int radius = 8, int padding = 10)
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
            ContentMarginLeft = padding,
            ContentMarginRight = padding,
            ContentMarginTop = padding,
            ContentMarginBottom = padding
        };
    }

    public static Theme BuildGodotTheme(BubblePalette palette)
    {
        var theme = new Theme();
        theme.DefaultFontSize = 15;

        theme.SetColor("font_color", "Label", palette.Text);
        theme.SetColor("font_color", "Button", palette.Text);
        theme.SetColor("font_hover_color", "Button", palette.Accent);
        theme.SetColor("font_pressed_color", "Button", palette.Bg);
        theme.SetColor("font_color", "CheckBox", palette.Text);

        theme.SetStylebox("panel", "PanelContainer", MakeBox(palette.Surface, palette.Border, 1, 8, 8));
        theme.SetStylebox("normal", "Button", MakeBox(palette.SurfaceAlt, palette.Border, 1, 6, 8));
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceAlt.Lightened(0.12f), palette.Accent, 2, 6, 8));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Accent, palette.Accent, 2, 6, 8));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceAlt, palette.AccentAlt, 2, 6, 8));

        return theme;
    }
}
