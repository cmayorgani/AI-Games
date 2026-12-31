using F1.Simulation;
using Godot;

namespace F1.GodotUi;

public enum F1PaletteId
{
    BroadcastTv = 0,
    PitWallP31 = 1,
    HighContrast = 2
}

public sealed record F1Palette(
    F1PaletteId Id,
    string Name,
    Color Background,
    Color Asphalt,
    Color AsphaltEdge,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color PrimaryAccent,
    Color SecondaryAccent,
    Color TextPrimary,
    Color TextMuted,
    Color DrsGreen,
    Color PurpleFastest,
    Color Warning,
    Color Critical,
    Color KerbRed,
    Color KerbWhite,
    Color Grass,
    Color PitRibbon,
    Color MinimapBg);

public static class GameTheme
{
    public static readonly F1Palette BroadcastTv = new(
        Id: F1PaletteId.BroadcastTv,
        Name: "Transmisión TV F1",
        Background: new Color("#0D1318"),
        Asphalt: new Color("#262A33"),
        AsphaltEdge: new Color("#3E4552"),
        Surface: new Color("#11161E"),
        SurfaceElevated: new Color("#19212C"),
        Border: new Color("#2E3847"),
        PrimaryAccent: new Color("#E10600"),
        SecondaryAccent: new Color("#38BDF8"),
        TextPrimary: new Color("#F8FAFC"),
        TextMuted: new Color("#94A3B8"),
        DrsGreen: new Color("#00D26A"),
        PurpleFastest: new Color("#C084FC"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        KerbRed: new Color("#DC2626"),
        KerbWhite: new Color("#F8FAFC"),
        Grass: new Color("#162B1E"),
        PitRibbon: new Color("#1E242D"),
        MinimapBg: new Color(0.05f, 0.07f, 0.10f, 0.84f));

    public static readonly F1Palette PitWallP31 = new(
        Id: F1PaletteId.PitWallP31,
        Name: "Muro de Boxes P31",
        Background: new Color("#040D07"),
        Asphalt: new Color("#122319"),
        AsphaltEdge: new Color("#225235"),
        Surface: new Color("#07140C"),
        SurfaceElevated: new Color("#0C2014"),
        Border: new Color("#1B432A"),
        PrimaryAccent: new Color("#4ADE80"),
        SecondaryAccent: new Color("#22D3EE"),
        TextPrimary: new Color("#DDFCE7"),
        TextMuted: new Color("#7AB890"),
        DrsGreen: new Color("#4ADE80"),
        PurpleFastest: new Color("#D8B4FE"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        KerbRed: new Color("#22C55E"),
        KerbWhite: new Color("#DDFCE7"),
        Grass: new Color("#06170C"),
        PitRibbon: new Color("#0A1B11"),
        MinimapBg: new Color(0.02f, 0.06f, 0.03f, 0.88f));

    public static readonly F1Palette HighContrast = new(
        Id: F1PaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        Asphalt: new Color("#202020"),
        AsphaltEdge: new Color("#FFFFFF"),
        Surface: new Color("#0A0A0A"),
        SurfaceElevated: new Color("#181818"),
        Border: new Color("#FACC15"),
        PrimaryAccent: new Color("#FACC15"),
        SecondaryAccent: new Color("#00FFFF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E7EB"),
        DrsGreen: new Color("#00FF66"),
        PurpleFastest: new Color("#FF66FF"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3333"),
        KerbRed: new Color("#FF2222"),
        KerbWhite: new Color("#FFFFFF"),
        Grass: new Color("#000000"),
        PitRibbon: new Color("#333333"),
        MinimapBg: new Color(0.0f, 0.0f, 0.0f, 0.94f));

    public static F1Palette Get(F1PaletteId id) => id switch
    {
        F1PaletteId.BroadcastTv => BroadcastTv,
        F1PaletteId.PitWallP31 => PitWallP31,
        F1PaletteId.HighContrast => HighContrast,
        _ => BroadcastTv
    };

    public static Color CompoundColor(TireCompound compound) => new Color(TireCatalog.Get(compound).HexColor);

    public static Color ParseHex(string hex, Color fallback)
    {
        try
        {
            return new Color(hex);
        }
        catch
        {
            return fallback;
        }
    }

    public static Theme BuildGodotTheme(F1Palette palette)
    {
        var theme = new Theme { DefaultFontSize = 14 };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.09f), palette.PrimaryAccent, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.11f), palette.SecondaryAccent, 2, 4, 6);
        var buttonPressed = MakeBox(palette.PrimaryAccent.Darkened(0.55f), palette.PrimaryAccent, 2, 4, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.3f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.PrimaryAccent);
        theme.SetColor("font_focus_color", "Button", palette.SecondaryAccent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        var lineBg = MakeBox(palette.Background, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.Background, palette.SecondaryAccent, 2, 3, 6);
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
            ContentMarginTop = margin * 0.65f,
            ContentMarginBottom = margin * 0.65f
        };
    }
}
