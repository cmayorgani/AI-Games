using Godot;

namespace Pinball.GodotUi;

public enum PinballPaletteId
{
    NeonArcade1985,
    SpaceP31,
    HighContrast
}

public sealed record PinballPalette(
    PinballPaletteId Id,
    string Name,
    Color Background,
    Color CabinetOuter,
    Color PlayfieldBg,
    Color PlayfieldGrid,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color PrimaryAccent,
    Color SecondaryAccent,
    Color BumperLit,
    Color SlingshotLit,
    Color TargetColor,
    Color RolloverLit,
    Color FlipperColor,
    Color FlipperTip,
    Color BallBase,
    Color BallHighlight,
    Color Warning,
    Color Critical,
    Color TextPrimary,
    Color TextMuted,
    Color DmdBg,
    Color DmdGlow);

public static class GameTheme
{
    public static readonly PinballPalette NeonArcade1985 = new(
        Id: PinballPaletteId.NeonArcade1985,
        Name: "Neón Arcade 1985",
        Background: new Color("#090615"),
        CabinetOuter: new Color("#1A1033"),
        PlayfieldBg: new Color("#0E0B22"),
        PlayfieldGrid: new Color(0.24f, 0.16f, 0.48f, 0.35f),
        Surface: new Color("#110D28"),
        SurfaceElevated: new Color("#1C1540"),
        Border: new Color("#4F3596"),
        PrimaryAccent: new Color("#00F5D4"),
        SecondaryAccent: new Color("#FF2A85"),
        BumperLit: new Color("#FFDE59"),
        SlingshotLit: new Color("#FF4D9E"),
        TargetColor: new Color("#F97316"),
        RolloverLit: new Color("#00F5D4"),
        FlipperColor: new Color("#E2E8F0"),
        FlipperTip: new Color("#FF2A85"),
        BallBase: new Color("#CBD5E1"),
        BallHighlight: new Color("#FFFFFF"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        TextPrimary: new Color("#F1F5F9"),
        TextMuted: new Color("#A5B4FC"),
        DmdBg: new Color("#05030C"),
        DmdGlow: new Color("#FF9E00"));

    public static readonly PinballPalette SpaceP31 = new(
        Id: PinballPaletteId.SpaceP31,
        Name: "Estación P31 (Verde)",
        Background: new Color("#040C07"),
        CabinetOuter: new Color("#0B1E12"),
        PlayfieldBg: new Color("#051109"),
        PlayfieldGrid: new Color(0.16f, 0.52f, 0.28f, 0.35f),
        Surface: new Color("#07150C"),
        SurfaceElevated: new Color("#0D2415"),
        Border: new Color("#1E4F30"),
        PrimaryAccent: new Color("#4ADE80"),
        SecondaryAccent: new Color("#22D3EE"),
        BumperLit: new Color("#BEF264"),
        SlingshotLit: new Color("#38BDF8"),
        TargetColor: new Color("#FBBF24"),
        RolloverLit: new Color("#4ADE80"),
        FlipperColor: new Color("#DCFCE7"),
        FlipperTip: new Color("#22D3EE"),
        BallBase: new Color("#C8E6D2"),
        BallHighlight: new Color("#FFFFFF"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        TextPrimary: new Color("#ECFDF5"),
        TextMuted: new Color("#6EE7B7"),
        DmdBg: new Color("#020804"),
        DmdGlow: new Color("#4ADE80"));

    public static readonly PinballPalette HighContrast = new(
        Id: PinballPaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        CabinetOuter: new Color("#111111"),
        PlayfieldBg: new Color("#050505"),
        PlayfieldGrid: new Color(0.50f, 0.50f, 0.50f, 0.35f),
        Surface: new Color("#0B0B0B"),
        SurfaceElevated: new Color("#1B1B1B"),
        Border: new Color("#FFFFFF"),
        PrimaryAccent: new Color("#FFFF00"),
        SecondaryAccent: new Color("#00FFFF"),
        BumperLit: new Color("#FFFFFF"),
        SlingshotLit: new Color("#00FFFF"),
        TargetColor: new Color("#FF8800"),
        RolloverLit: new Color("#FFFF00"),
        FlipperColor: new Color("#FFFFFF"),
        FlipperTip: new Color("#FFFF00"),
        BallBase: new Color("#FFFFFF"),
        BallHighlight: new Color("#FFFFAA"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3333"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        DmdBg: new Color("#000000"),
        DmdGlow: new Color("#FFFF00"));

    public static PinballPalette Get(PinballPaletteId id) => id switch
    {
        PinballPaletteId.NeonArcade1985 => NeonArcade1985,
        PinballPaletteId.SpaceP31 => SpaceP31,
        PinballPaletteId.HighContrast => HighContrast,
        _ => NeonArcade1985
    };

    public static PinballPaletteId FromTableHint(string hint) => hint switch
    {
        "p31" => PinballPaletteId.SpaceP31,
        "contrast" => PinballPaletteId.HighContrast,
        _ => PinballPaletteId.NeonArcade1985
    };

    public static Theme BuildGodotTheme(PinballPalette palette)
    {
        var theme = new Theme
        {
            DefaultFontSize = 14
        };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 5, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 5, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 5, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.PrimaryAccent, 1, 5, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.SecondaryAccent, 2, 5, 6);
        var buttonPressed = MakeBox(palette.PrimaryAccent.Darkened(0.55f), palette.PrimaryAccent, 2, 5, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.35f), 1, 5, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.PrimaryAccent);
        theme.SetColor("font_focus_color", "Button", palette.SecondaryAccent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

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
