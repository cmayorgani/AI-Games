using Godot;

namespace Atc.GodotUi;

public enum RadarPaletteId
{
    MilitaryP31,
    TacticalAmber,
    TraconGraphite
}

public sealed record RadarPalette(
    RadarPaletteId Id,
    string Name,
    Color RadarBackground,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color GridRing,
    Color GridAxis,
    Color PrimaryPhosphor,
    Color TextPrimary,
    Color TextMuted,
    Color Selected,
    Color Warning,
    Color Critical,
    Color ExclusionProhibited,
    Color ExclusionRestricted,
    Color ExclusionDanger,
    Color MapCoast,
    Color MapTerrain,
    Color ChartPaperBg,
    Color ChartPaperInk);

public static class RadarTheme
{
    public static readonly RadarPalette MilitaryP31 = new(
        Id: RadarPaletteId.MilitaryP31,
        Name: "Militar P31 (Verde)",
        RadarBackground: new Color("#040D07"),
        Surface: new Color("#07140C"),
        SurfaceElevated: new Color("#0C2014"),
        Border: new Color("#1B432A"),
        GridRing: new Color(0.18f, 0.52f, 0.28f, 0.42f),
        GridAxis: new Color(0.22f, 0.62f, 0.34f, 0.32f),
        PrimaryPhosphor: new Color("#4ADE80"),
        TextPrimary: new Color("#DDFCE7"),
        TextMuted: new Color("#7AB890"),
        Selected: new Color("#22D3EE"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        ExclusionProhibited: new Color(0.94f, 0.27f, 0.27f, 0.26f),
        ExclusionRestricted: new Color(0.98f, 0.80f, 0.08f, 0.20f),
        ExclusionDanger: new Color(0.98f, 0.45f, 0.09f, 0.22f),
        MapCoast: new Color(0.25f, 0.65f, 0.42f, 0.45f),
        MapTerrain: new Color(0.32f, 0.50f, 0.32f, 0.35f),
        ChartPaperBg: new Color("#F4F1E8"),
        ChartPaperInk: new Color("#13201B"));

    public static readonly RadarPalette TacticalAmber = new(
        Id: RadarPaletteId.TacticalAmber,
        Name: "Ámbar Táctico",
        RadarBackground: new Color("#0F0A04"),
        Surface: new Color("#171007"),
        SurfaceElevated: new Color("#24190B"),
        Border: new Color("#4F3515"),
        GridRing: new Color(0.76f, 0.49f, 0.14f, 0.38f),
        GridAxis: new Color(0.84f, 0.56f, 0.18f, 0.28f),
        PrimaryPhosphor: new Color("#FBBF24"),
        TextPrimary: new Color("#FEF3C7"),
        TextMuted: new Color("#C89B58"),
        Selected: new Color("#38BDF8"),
        Warning: new Color("#F97316"),
        Critical: new Color("#EF4444"),
        ExclusionProhibited: new Color(0.94f, 0.27f, 0.27f, 0.26f),
        ExclusionRestricted: new Color(0.98f, 0.75f, 0.14f, 0.20f),
        ExclusionDanger: new Color(0.98f, 0.45f, 0.09f, 0.24f),
        MapCoast: new Color(0.72f, 0.52f, 0.22f, 0.45f),
        MapTerrain: new Color(0.58f, 0.42f, 0.20f, 0.35f),
        ChartPaperBg: new Color("#F4F1E8"),
        ChartPaperInk: new Color("#1F1912"));

    public static readonly RadarPalette TraconGraphite = new(
        Id: RadarPaletteId.TraconGraphite,
        Name: "TRACON Azul Grafito",
        RadarBackground: new Color("#0B111A"),
        Surface: new Color("#111827"),
        SurfaceElevated: new Color("#1C273A"),
        Border: new Color("#2C3E58"),
        GridRing: new Color(0.28f, 0.42f, 0.58f, 0.45f),
        GridAxis: new Color(0.35f, 0.50f, 0.68f, 0.34f),
        PrimaryPhosphor: new Color("#9BE7D0"),
        TextPrimary: new Color("#E5E7EB"),
        TextMuted: new Color("#8EA2B8"),
        Selected: new Color("#38BDF8"),
        Warning: new Color("#F59E0B"),
        Critical: new Color("#EF4444"),
        ExclusionProhibited: new Color(0.94f, 0.27f, 0.27f, 0.26f),
        ExclusionRestricted: new Color(0.96f, 0.62f, 0.04f, 0.20f),
        ExclusionDanger: new Color(0.98f, 0.45f, 0.09f, 0.22f),
        MapCoast: new Color(0.40f, 0.58f, 0.72f, 0.48f),
        MapTerrain: new Color(0.44f, 0.52f, 0.60f, 0.34f),
        ChartPaperBg: new Color("#F4F6F8"),
        ChartPaperInk: new Color("#0F172A"));

    public static RadarPalette Get(RadarPaletteId id) => id switch
    {
        RadarPaletteId.MilitaryP31 => MilitaryP31,
        RadarPaletteId.TacticalAmber => TacticalAmber,
        RadarPaletteId.TraconGraphite => TraconGraphite,
        _ => MilitaryP31
    };

    public static Theme BuildGodotTheme(RadarPalette palette)
    {
        var theme = new Theme();
        theme.DefaultFontSize = 14;

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.08f), palette.PrimaryPhosphor, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.Selected, 2, 4, 6);
        var buttonPressed = MakeBox(palette.Selected.Darkened(0.55f), palette.Selected, 2, 4, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.3f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.PrimaryPhosphor);
        theme.SetColor("font_focus_color", "Button", palette.Selected);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        var lineBg = MakeBox(palette.RadarBackground, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.RadarBackground, palette.Selected, 2, 3, 6);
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
