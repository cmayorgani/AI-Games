using global::Godot;

namespace Pong.Godot;

public enum PongPaletteId
{
    CrtRetroClasico = 0,
    NeonCianMagenta = 1,
    AltoContraste = 2
}

public sealed record PongPalette(
    PongPaletteId Id,
    string Name,
    Color Background,
    Color CourtBackground,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color CenterLine,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color Selected,
    Color LeftPaddle,
    Color RightPaddle,
    Color Ball,
    Color SpinHaloPositive,
    Color SpinHaloNegative,
    Color BumperFill,
    Color BumperStroke,
    Color PortalWall,
    Color Spark,
    Color Warning,
    Color Success);

public static class GameTheme
{
    public static readonly PongPalette CrtRetroClasico = new(
        Id: PongPaletteId.CrtRetroClasico,
        Name: "CRT Retro Clásico",
        Background: new Color("#050907"),
        CourtBackground: new Color("#07110C"),
        Surface: new Color("#0C1A13"),
        SurfaceElevated: new Color("#12261C"),
        Border: new Color("#2D6A4F"),
        CenterLine: new Color("#1E5631"),
        Accent: new Color("#74FF9F"),
        TextPrimary: new Color("#E6FFE9"),
        TextMuted: new Color("#8AC99C"),
        Selected: new Color("#B7FF6A"),
        LeftPaddle: new Color("#9BFFB0"),
        RightPaddle: new Color("#74FF9F"),
        Ball: new Color("#FFFFFF"),
        SpinHaloPositive: new Color("#FFE66D"),
        SpinHaloNegative: new Color("#5CE1E6"),
        BumperFill: new Color("#133825"),
        BumperStroke: new Color("#74FF9F"),
        PortalWall: new Color("#B7FF6A"),
        Spark: new Color("#D4FF99"),
        Warning: new Color("#FFD166"),
        Success: new Color("#74FF9F"));

    public static readonly PongPalette NeonCianMagenta = new(
        Id: PongPaletteId.NeonCianMagenta,
        Name: "Neón Cian/Magenta",
        Background: new Color("#080614"),
        CourtBackground: new Color("#0E0B22"),
        Surface: new Color("#161132"),
        SurfaceElevated: new Color("#211A47"),
        Border: new Color("#3B3170"),
        CenterLine: new Color("#322962"),
        Accent: new Color("#00F5D4"),
        TextPrimary: new Color("#F8FAFC"),
        TextMuted: new Color("#A5B4FC"),
        Selected: new Color("#FFDE59"),
        LeftPaddle: new Color("#00F5D4"),
        RightPaddle: new Color("#FF2A85"),
        Ball: new Color("#FFFFFF"),
        SpinHaloPositive: new Color("#FFDE59"),
        SpinHaloNegative: new Color("#7B61FF"),
        BumperFill: new Color("#28174A"),
        BumperStroke: new Color("#FF2A85"),
        PortalWall: new Color("#9D4EDD"),
        Spark: new Color("#FFDE59"),
        Warning: new Color("#FF9F1C"),
        Success: new Color("#00F5D4"));

    public static readonly PongPalette AltoContraste = new(
        Id: PongPaletteId.AltoContraste,
        Name: "Alto Contraste",
        Background: new Color("#000000"),
        CourtBackground: new Color("#000000"),
        Surface: new Color("#121212"),
        SurfaceElevated: new Color("#1F1F1F"),
        Border: new Color("#FFFFFF"),
        CenterLine: new Color("#999999"),
        Accent: new Color("#FFFF00"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E0E0E0"),
        Selected: new Color("#00FFFF"),
        LeftPaddle: new Color("#00FFFF"),
        RightPaddle: new Color("#FFFF00"),
        Ball: new Color("#FFFFFF"),
        SpinHaloPositive: new Color("#FF8800"),
        SpinHaloNegative: new Color("#FF00FF"),
        BumperFill: new Color("#222222"),
        BumperStroke: new Color("#FFFFFF"),
        PortalWall: new Color("#00FFFF"),
        Spark: new Color("#FFFF00"),
        Warning: new Color("#FF8800"),
        Success: new Color("#00FF88"));

    public static PongPalette Get(PongPaletteId id) => id switch
    {
        PongPaletteId.CrtRetroClasico => CrtRetroClasico,
        PongPaletteId.NeonCianMagenta => NeonCianMagenta,
        PongPaletteId.AltoContraste => AltoContraste,
        _ => CrtRetroClasico
    };

    public static Theme BuildGodotTheme(PongPalette palette)
    {
        var theme = new Theme
        {
            DefaultFontSize = 15
        };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 6, 10);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 6, 10);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 5, 8);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Accent, 2, 5, 8);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.14f), palette.Selected, 2, 5, 8);
        var buttonPressed = MakeBox(palette.Selected.Darkened(0.55f), palette.Selected, 2, 5, 8);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.35f), 1, 5, 8));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.Accent);
        theme.SetColor("font_focus_color", "Button", palette.Selected);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", palette.Accent);
        theme.SetColor("font_focus_color", "CheckBox", palette.Selected);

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
