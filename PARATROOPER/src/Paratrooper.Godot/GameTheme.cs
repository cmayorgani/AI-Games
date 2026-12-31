using Godot;
using Paratrooper.Simulation;

namespace Paratrooper.GodotUi;

public enum ParatrooperPaletteId
{
    CgaClasico1982,
    RadarNocturnoP31,
    AltoContraste
}

public sealed record ParatrooperPalette(
    ParatrooperPaletteId Id,
    string DisplayName,
    Color Bg,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Text,
    Color TextMuted,
    Color Accent,
    Color AccentAlt,
    Color Danger,
    Color SkyDayTop,
    Color SkyDayBottom,
    Color SkySunsetTop,
    Color SkySunsetBottom,
    Color SkyNightTop,
    Color SkyNightBottom,
    Color Ground,
    Color GroundLine,
    Color Turret,
    Color TurretAccent,
    Color HelicopterColor,
    Color ParachuteColor,
    Color SoldierColor,
    Color JetColor,
    Color BombColor,
    Color BulletColor,
    Color FlakColor,
    Color ShieldColor)
{
    public (Color Top, Color Bottom) GetSkyColors(SkyCycle cycle) => cycle switch
    {
        SkyCycle.Atardecer => (SkySunsetTop, SkySunsetBottom),
        SkyCycle.NocheRadar => (SkyNightTop, SkyNightBottom),
        _ => (SkyDayTop, SkyDayBottom)
    };
}

public static class GameTheme
{
    public static readonly ParatrooperPalette CgaClasico1982 = new(
        Id: ParatrooperPaletteId.CgaClasico1982,
        DisplayName: "CGA Clásico 1982",
        Bg: new Color("#060812"),
        Surface: new Color("#0e1526"),
        SurfaceAlt: new Color("#17233f"),
        Border: new Color("#55ffff"),
        Text: new Color("#f8fafc"),
        TextMuted: new Color("#a5f3fc"),
        Accent: new Color("#55ffff"),
        AccentAlt: new Color("#ff55ff"),
        Danger: new Color("#ff5555"),
        SkyDayTop: new Color("#0b1936"),
        SkyDayBottom: new Color("#1e3a5f"),
        SkySunsetTop: new Color("#1f1135"),
        SkySunsetBottom: new Color("#6e2c52"),
        SkyNightTop: new Color("#02040a"),
        SkyNightBottom: new Color("#091529"),
        Ground: new Color("#0a3b2e"),
        GroundLine: new Color("#55ff55"),
        Turret: new Color("#55ffff"),
        TurretAccent: new Color("#ffffff"),
        HelicopterColor: new Color("#ff55ff"),
        ParachuteColor: new Color("#ffffff"),
        SoldierColor: new Color("#55ffff"),
        JetColor: new Color("#ffff55"),
        BombColor: new Color("#ff5555"),
        BulletColor: new Color("#ffffff"),
        FlakColor: new Color("#ffaa00"),
        ShieldColor: new Color("#55ff55"));

    public static readonly ParatrooperPalette RadarNocturnoP31 = new(
        Id: ParatrooperPaletteId.RadarNocturnoP31,
        DisplayName: "Radar Nocturno P31",
        Bg: new Color("#020a05"),
        Surface: new Color("#06170d"),
        SurfaceAlt: new Color("#0d2a18"),
        Border: new Color("#22c55e"),
        Text: new Color("#dcfce7"),
        TextMuted: new Color("#86efac"),
        Accent: new Color("#4ade80"),
        AccentAlt: new Color("#facc15"),
        Danger: new Color("#f87171"),
        SkyDayTop: new Color("#04190e"),
        SkyDayBottom: new Color("#0a331d"),
        SkySunsetTop: new Color("#0e1c0a"),
        SkySunsetBottom: new Color("#223812"),
        SkyNightTop: new Color("#010804"),
        SkyNightBottom: new Color("#041a0d"),
        Ground: new Color("#082b15"),
        GroundLine: new Color("#4ade80"),
        Turret: new Color("#86efac"),
        TurretAccent: new Color("#4ade80"),
        HelicopterColor: new Color("#4ade80"),
        ParachuteColor: new Color("#bbf7d0"),
        SoldierColor: new Color("#86efac"),
        JetColor: new Color("#facc15"),
        BombColor: new Color("#fb7185"),
        BulletColor: new Color("#f0fdf4"),
        FlakColor: new Color("#fde047"),
        ShieldColor: new Color("#2dd4bf"));

    public static readonly ParatrooperPalette AltoContraste = new(
        Id: ParatrooperPaletteId.AltoContraste,
        DisplayName: "Alto Contraste (Baja Visión)",
        Bg: new Color("#000000"),
        Surface: new Color("#0f0f0f"),
        SurfaceAlt: new Color("#1f1f1f"),
        Border: new Color("#ffffff"),
        Text: new Color("#ffffff"),
        TextMuted: new Color("#f3f4f6"),
        Accent: new Color("#ffff00"),
        AccentAlt: new Color("#00ffff"),
        Danger: new Color("#ff4040"),
        SkyDayTop: new Color("#050505"),
        SkyDayBottom: new Color("#141414"),
        SkySunsetTop: new Color("#120606"),
        SkySunsetBottom: new Color("#261010"),
        SkyNightTop: new Color("#000000"),
        SkyNightBottom: new Color("#0a0a0a"),
        Ground: new Color("#141414"),
        GroundLine: new Color("#ffffff"),
        Turret: new Color("#ffff00"),
        TurretAccent: new Color("#00ffff"),
        HelicopterColor: new Color("#ff8800"),
        ParachuteColor: new Color("#ffffff"),
        SoldierColor: new Color("#00ffff"),
        JetColor: new Color("#ffea00"),
        BombColor: new Color("#ff2222"),
        BulletColor: new Color("#ffff00"),
        FlakColor: new Color("#ff00ff"),
        ShieldColor: new Color("#00ff66"));

    public static ParatrooperPalette Get(ParatrooperPaletteId id) => id switch
    {
        ParatrooperPaletteId.RadarNocturnoP31 => RadarNocturnoP31,
        ParatrooperPaletteId.AltoContraste => AltoContraste,
        _ => CgaClasico1982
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

    public static Theme BuildGodotTheme(ParatrooperPalette palette)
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
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceAlt.Lightened(0.14f), palette.Accent, 2, 6, 8));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Accent, palette.Accent, 2, 6, 8));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceAlt, palette.AccentAlt, 2, 6, 8));

        return theme;
    }
}
