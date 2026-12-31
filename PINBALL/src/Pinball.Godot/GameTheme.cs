using Godot;

namespace Pinball.GodotUi;

public enum PinballPaletteId
{
    NeonArcade1985,
    EstacionEspacial,
    FaroRetro,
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

    public static readonly PinballPalette EstacionEspacial = new(
        Id: PinballPaletteId.EstacionEspacial,
        Name: "Estación Espacial (Cyan/Violeta)",
        Background: new Color("#06061A"),
        CabinetOuter: new Color("#141236"),
        PlayfieldBg: new Color("#0B0A26"),
        PlayfieldGrid: new Color(0.28f, 0.22f, 0.62f, 0.34f),
        Surface: new Color("#0E0D2B"),
        SurfaceElevated: new Color("#1A1747"),
        Border: new Color("#6D28D9"),
        PrimaryAccent: new Color("#22D3EE"),
        SecondaryAccent: new Color("#A855F7"),
        BumperLit: new Color("#67E8F9"),
        SlingshotLit: new Color("#C084FC"),
        TargetColor: new Color("#38BDF8"),
        RolloverLit: new Color("#22D3EE"),
        FlipperColor: new Color("#E0F2FE"),
        FlipperTip: new Color("#A855F7"),
        BallBase: new Color("#CBD5E1"),
        BallHighlight: new Color("#FFFFFF"),
        Warning: new Color("#FDE047"),
        Critical: new Color("#FB7185"),
        TextPrimary: new Color("#F5F3FF"),
        TextMuted: new Color("#A5F3FC"),
        DmdBg: new Color("#040312"),
        DmdGlow: new Color("#22D3EE"));

    public static readonly PinballPalette FaroRetro = new(
        Id: PinballPaletteId.FaroRetro,
        Name: "Faro Retro (Ámbar/Azul Marino)",
        Background: new Color("#071121"),
        CabinetOuter: new Color("#0F2340"),
        PlayfieldBg: new Color("#0B1B33"),
        PlayfieldGrid: new Color(0.20f, 0.38f, 0.62f, 0.28f),
        Surface: new Color("#0D1F3A"),
        SurfaceElevated: new Color("#153057"),
        Border: new Color("#2F5A8A"),
        PrimaryAccent: new Color("#F59E0B"),
        SecondaryAccent: new Color("#38BDF8"),
        BumperLit: new Color("#FDE68A"),
        SlingshotLit: new Color("#FBBF24"),
        TargetColor: new Color("#FB923C"),
        RolloverLit: new Color("#F59E0B"),
        FlipperColor: new Color("#FEF3C7"),
        FlipperTip: new Color("#D97706"),
        BallBase: new Color("#E2E8F0"),
        BallHighlight: new Color("#FFFBEB"),
        Warning: new Color("#FCD34D"),
        Critical: new Color("#F87171"),
        TextPrimary: new Color("#FFFBEB"),
        TextMuted: new Color("#93C5FD"),
        DmdBg: new Color("#050D1A"),
        DmdGlow: new Color("#FBBF24"));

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
        PinballPaletteId.EstacionEspacial => EstacionEspacial,
        PinballPaletteId.FaroRetro => FaroRetro,
        PinballPaletteId.HighContrast => HighContrast,
        _ => NeonArcade1985
    };

    public static PinballPaletteId FromTableHint(string hint) => hint switch
    {
        "space-station" or "p31" => PinballPaletteId.EstacionEspacial,
        "faro-retro" => PinballPaletteId.FaroRetro,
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
