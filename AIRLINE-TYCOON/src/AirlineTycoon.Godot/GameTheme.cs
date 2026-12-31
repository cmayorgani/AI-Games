using Godot;

namespace AirlineTycoon.GodotUi;

public enum AirlinePaletteId
{
    EjecutivoNocturno = 0,
    RadarP31 = 1,
    AltoContraste = 2
}

public sealed record AirlinePalette(
    AirlinePaletteId Id,
    string Name,
    Color Bg,
    Color Ocean,
    Color Land,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Accent,
    Color Text,
    Color TextMuted,
    Color Profit,
    Color Warn,
    Color Loss);

public static class GameTheme
{
    public static readonly AirlinePalette EjecutivoNocturno = new(
        AirlinePaletteId.EjecutivoNocturno, "Ejecutivo Nocturno",
        new Color("#070D19"), new Color("#0A1529"), new Color("#1A2C46"),
        new Color("#111D33"), new Color("#1D2E4D"), new Color("#38BDF8"),
        new Color("#38BDF8"), new Color("#F8FAFC"), new Color("#94A3B8"),
        new Color("#4ADE80"), new Color("#FACC15"), new Color("#F43F5E"));

    public static readonly AirlinePalette RadarP31 = new(
        AirlinePaletteId.RadarP31, "Radar Aviación P31",
        new Color("#030A05"), new Color("#051209"), new Color("#0E2918"),
        new Color("#08170D"), new Color("#13301D"), new Color("#22C55E"),
        new Color("#4ADE80"), new Color("#DCFCE7"), new Color("#86EFAC"),
        new Color("#4ADE80"), new Color("#FDE047"), new Color("#FB7185"));

    public static readonly AirlinePalette AltoContraste = new(
        AirlinePaletteId.AltoContraste, "Alto Contraste (Baja Visión)",
        new Color("#000000"), new Color("#050505"), new Color("#2A2A2A"),
        new Color("#111111"), new Color("#242424"), new Color("#FFFFFF"),
        new Color("#FFFF00"), new Color("#FFFFFF"), new Color("#E5E7EB"),
        new Color("#00FF88"), new Color("#FFFF00"), new Color("#FF3333"));

    public static AirlinePalette Get(AirlinePaletteId id) => id switch
    {
        AirlinePaletteId.RadarP31 => RadarP31,
        AirlinePaletteId.AltoContraste => AltoContraste,
        _ => EjecutivoNocturno
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int bw = 1, int radius = 6, int pad = 7) => new()
    {
        BgColor = bg, BorderColor = border,
        BorderWidthLeft = bw, BorderWidthRight = bw, BorderWidthTop = bw, BorderWidthBottom = bw,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = pad, ContentMarginBottom = pad
    };

    public static Theme BuildTheme(AirlinePalette p)
    {
        var t = new Theme();
        t.SetStylebox("panel", "PanelContainer", MakeBox(p.Surface, p.Border, 1, 6, 7));
        t.SetStylebox("normal", "Button", MakeBox(p.SurfaceAlt, p.Border, 1, 5, 6));
        t.SetStylebox("hover", "Button", MakeBox(p.SurfaceAlt.Lightened(0.14f), p.Accent, 2, 5, 6));
        t.SetStylebox("pressed", "Button", MakeBox(p.Accent.Darkened(0.30f), p.Accent, 2, 5, 6));
        t.SetStylebox("focus", "Button", MakeBox(p.SurfaceAlt, p.Accent, 2, 5, 6));
        t.SetStylebox("normal", "LineEdit", MakeBox(p.Bg, p.Border, 1, 4, 6));
        t.SetColor("font_color", "Label", p.Text);
        t.SetColor("font_color", "Button", p.Text);
        t.SetColor("font_hover_color", "Button", p.Text);
        t.SetColor("font_focus_color", "Button", p.Text);
        t.SetColor("font_pressed_color", "Button", p.Text);
        t.SetColor("font_color", "CheckBox", p.Text);
        t.SetColor("font_color", "OptionButton", p.Text);
        t.SetColor("font_color", "LineEdit", p.Text);
        return t;
    }
}
