using Godot;

namespace Centipede.GodotUi;

public enum GardenPaletteId
{
    NeonArcade1981 = 0,
    PhosphorGardenP31 = 1,
    HighContrastLowVision = 2
}

public sealed record GardenPalette(
    GardenPaletteId Id,
    string Name,
    Color Background,
    Color FieldBackground,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color GridLine,
    Color ZoneDivider,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color Selected,
    Color MushroomCap,
    Color MushroomStem,
    Color MushroomBorder,
    Color PoisonCap,
    Color PoisonAccent,
    Color CentipedeHead,
    Color CentipedeBody,
    Color CentipedeEye,
    Color SpiderColor,
    Color FleaColor,
    Color ScorpionColor,
    Color PlayerColor,
    Color ProjectileColor,
    Color ScorePopup,
    Color ScoreSpecial,
    Color Warning,
    Color Critical);

public static class GameTheme
{
    public static readonly GardenPalette NeonArcade1981 = new(
        Id: GardenPaletteId.NeonArcade1981,
        Name: "Neón Arcade 1981",
        Background: new Color("#05030C"),
        FieldBackground: new Color("#090616"),
        Surface: new Color("#110B26"),
        SurfaceElevated: new Color("#1A1238"),
        Border: new Color("#3B2C72"),
        GridLine: new Color(0.24f, 0.16f, 0.48f, 0.24f),
        ZoneDivider: new Color(0.22f, 0.96f, 0.85f, 0.36f),
        Accent: new Color("#34D399"),
        TextPrimary: new Color("#F1F5FF"),
        TextMuted: new Color("#A5B4D4"),
        Selected: new Color("#22D3EE"),
        MushroomCap: new Color("#FB7185"),
        MushroomStem: new Color("#FDE68A"),
        MushroomBorder: new Color("#4ADE80"),
        PoisonCap: new Color("#C084FC"),
        PoisonAccent: new Color("#E879F9"),
        CentipedeHead: new Color("#FACC15"),
        CentipedeBody: new Color("#22C55E"),
        CentipedeEye: new Color("#DC2626"),
        SpiderColor: new Color("#F43F5E"),
        FleaColor: new Color("#38BDF8"),
        ScorpionColor: new Color("#F97316"),
        PlayerColor: new Color("#F8FAFC"),
        ProjectileColor: new Color("#FEF08A"),
        ScorePopup: new Color("#E2E8F0"),
        ScoreSpecial: new Color("#FDE047"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"));

    public static readonly GardenPalette PhosphorGardenP31 = new(
        Id: GardenPaletteId.PhosphorGardenP31,
        Name: "Jardín Fósforo P31",
        Background: new Color("#030A06"),
        FieldBackground: new Color("#05120A"),
        Surface: new Color("#081B10"),
        SurfaceElevated: new Color("#0E2918"),
        Border: new Color("#1E5232"),
        GridLine: new Color(0.18f, 0.56f, 0.30f, 0.24f),
        ZoneDivider: new Color(0.30f, 0.88f, 0.50f, 0.42f),
        Accent: new Color("#4ADE80"),
        TextPrimary: new Color("#DCFCE7"),
        TextMuted: new Color("#7AB890"),
        Selected: new Color("#86EFAC"),
        MushroomCap: new Color("#22C55E"),
        MushroomStem: new Color("#BBF7D0"),
        MushroomBorder: new Color("#86EFAC"),
        PoisonCap: new Color("#D946EF"),
        PoisonAccent: new Color("#F0ABFC"),
        CentipedeHead: new Color("#FDE047"),
        CentipedeBody: new Color("#4ADE80"),
        CentipedeEye: new Color("#052E16"),
        SpiderColor: new Color("#F59E0B"),
        FleaColor: new Color("#2DD4BF"),
        ScorpionColor: new Color("#FB7185"),
        PlayerColor: new Color("#ECFDF5"),
        ProjectileColor: new Color("#BEF264"),
        ScorePopup: new Color("#BBF7D0"),
        ScoreSpecial: new Color("#FDE047"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#F87171"));

    public static readonly GardenPalette HighContrastLowVision = new(
        Id: GardenPaletteId.HighContrastLowVision,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        FieldBackground: new Color("#000000"),
        Surface: new Color("#0A0A0A"),
        SurfaceElevated: new Color("#161616"),
        Border: new Color("#FFFFFF"),
        GridLine: new Color(1.0f, 1.0f, 1.0f, 0.16f),
        ZoneDivider: new Color("#FFFF00"),
        Accent: new Color("#00FFFF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        Selected: new Color("#FFFF00"),
        MushroomCap: new Color("#00FF88"),
        MushroomStem: new Color("#FFFFFF"),
        MushroomBorder: new Color("#FFFFFF"),
        PoisonCap: new Color("#FF00FF"),
        PoisonAccent: new Color("#FFFFFF"),
        CentipedeHead: new Color("#FFFF00"),
        CentipedeBody: new Color("#00E5FF"),
        CentipedeEye: new Color("#FF0000"),
        SpiderColor: new Color("#FF5555"),
        FleaColor: new Color("#66CCFF"),
        ScorpionColor: new Color("#FF9900"),
        PlayerColor: new Color("#FFFFFF"),
        ProjectileColor: new Color("#FFFF00"),
        ScorePopup: new Color("#FFFFFF"),
        ScoreSpecial: new Color("#FFFF00"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3333"));

    public static GardenPalette Get(GardenPaletteId id) => id switch
    {
        GardenPaletteId.NeonArcade1981 => NeonArcade1981,
        GardenPaletteId.PhosphorGardenP31 => PhosphorGardenP31,
        GardenPaletteId.HighContrastLowVision => HighContrastLowVision,
        _ => NeonArcade1981
    };

    public static Theme BuildGodotTheme(GardenPalette palette)
    {
        var theme = new Theme
        {
            DefaultFontSize = 14
        };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.Accent, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Selected, 2, 4, 6);
        var buttonPressed = MakeBox(palette.Selected.Darkened(0.55f), palette.Selected, 2, 4, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.35f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.Accent);
        theme.SetColor("font_focus_color", "Button", palette.Selected);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", palette.Accent);
        theme.SetColor("font_focus_color", "CheckBox", palette.Selected);

        var lineBg = MakeBox(palette.FieldBackground, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.FieldBackground, palette.Selected, 2, 3, 6);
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
