using Godot;

namespace EagleLander.GodotUi;

public enum GamePaletteId
{
    ApolloP31,
    DskyAmber,
    HighContrast
}

public sealed record GamePalette(
    GamePaletteId Id,
    string Name,
    Color SpaceBackground,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color GridLine,
    Color PrimaryPhosphor,
    Color TextPrimary,
    Color TextMuted,
    Color Accent,
    Color Safe,
    Color Warning,
    Color Critical,
    Color FlameCore,
    Color FlameOuter);

public static class GameTheme
{
    public static readonly GamePalette ApolloP31 = new(
        Id: GamePaletteId.ApolloP31,
        Name: "Apollo P31 (Verde)",
        SpaceBackground: new Color("#040B09"),
        Surface: new Color("#081410"),
        SurfaceElevated: new Color("#0F241D"),
        Border: new Color("#1F4E3B"),
        GridLine: new Color(0.24f, 0.70f, 0.48f, 0.14f),
        PrimaryPhosphor: new Color("#4ADE80"),
        TextPrimary: new Color("#E0FBEF"),
        TextMuted: new Color("#84BBA0"),
        Accent: new Color("#22D3EE"),
        Safe: new Color("#4ADE80"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#F87171"),
        FlameCore: new Color("#FFF3B0"),
        FlameOuter: new Color("#FF7A18"));

    public static readonly GamePalette DskyAmber = new(
        Id: GamePaletteId.DskyAmber,
        Name: "Ámbar DSKY",
        SpaceBackground: new Color("#0E0903"),
        Surface: new Color("#181006"),
        SurfaceElevated: new Color("#261A0B"),
        Border: new Color("#593B17"),
        GridLine: new Color(0.84f, 0.56f, 0.18f, 0.14f),
        PrimaryPhosphor: new Color("#FBBF24"),
        TextPrimary: new Color("#FEF3C7"),
        TextMuted: new Color("#CFA15E"),
        Accent: new Color("#38BDF8"),
        Safe: new Color("#A3E635"),
        Warning: new Color("#FB923C"),
        Critical: new Color("#EF4444"),
        FlameCore: new Color("#FEF08A"),
        FlameOuter: new Color("#F97316"));

    public static readonly GamePalette HighContrast = new(
        Id: GamePaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        SpaceBackground: new Color("#000000"),
        Surface: new Color("#0A0A0A"),
        SurfaceElevated: new Color("#1A1A1A"),
        Border: new Color("#FFFFFF"),
        GridLine: new Color(1.0f, 1.0f, 1.0f, 0.16f),
        PrimaryPhosphor: new Color("#00FFCC"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        Accent: new Color("#FFD400"),
        Safe: new Color("#00FF88"),
        Warning: new Color("#FFD400"),
        Critical: new Color("#FF3B30"),
        FlameCore: new Color("#FFFFFF"),
        FlameOuter: new Color("#FF9500"));

    public static GamePalette Get(GamePaletteId id) => id switch
    {
        GamePaletteId.ApolloP31 => ApolloP31,
        GamePaletteId.DskyAmber => DskyAmber,
        GamePaletteId.HighContrast => HighContrast,
        _ => ApolloP31
    };

    public static Theme BuildGodotTheme(GamePalette palette)
    {
        var theme = new Theme
        {
            DefaultFontSize = 14
        };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.PrimaryPhosphor, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Accent, 2, 4, 6);
        var buttonPressed = MakeBox(palette.Accent.Darkened(0.55f), palette.Accent, 2, 4, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.35f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.PrimaryPhosphor);
        theme.SetColor("font_focus_color", "Button", palette.Accent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));
        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", palette.PrimaryPhosphor);

        var lineBg = MakeBox(palette.SpaceBackground, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.SpaceBackground, palette.Accent, 2, 3, 6);
        theme.SetStylebox("normal", "LineEdit", lineBg);
        theme.SetStylebox("focus", "LineEdit", lineFocus);
        theme.SetColor("font_color", "LineEdit", palette.TextPrimary);

        return theme;
    }

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth, int radius, int margin)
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
            ContentMarginLeft = margin,
            ContentMarginRight = margin,
            ContentMarginTop = margin * 0.7f,
            ContentMarginBottom = margin * 0.7f
        };
    }
}
