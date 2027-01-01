using Godot;

namespace CarrierOps.GodotUi;

public enum CarrierPaletteId
{
    PriFlyNocturno = 0,
    RadarNavalP31 = 1,
    AltoContraste = 2
}

public sealed record CarrierPalette(
    CarrierPaletteId Id,
    string Name,
    Color Bg,
    Color Sea,
    Color Deck,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Accent,
    Color Text,
    Color TextMuted,
    Color Safe,
    Color Warn,
    Color Danger);

public static class GameTheme
{
    public static readonly CarrierPalette PriFlyNocturno = new(
        CarrierPaletteId.PriFlyNocturno, "Pri-Fly Nocturno",
        new Color("#06101C"), new Color("#0A2540"), new Color("#2D3A4B"),
        new Color("#0D1B2E"), new Color("#1A2F4C"), new Color("#38BDF8"),
        new Color("#38BDF8"), new Color("#F8FAFC"), new Color("#A8B9CC"),
        new Color("#4ADE80"), new Color("#FACC15"), new Color("#F43F5E"));

    public static readonly CarrierPalette RadarNavalP31 = new(
        CarrierPaletteId.RadarNavalP31, "Radar Naval P31",
        new Color("#030A05"), new Color("#06190D"), new Color("#1E3829"),
        new Color("#081A0E"), new Color("#13331F"), new Color("#22C55E"),
        new Color("#4ADE80"), new Color("#E6FFE9"), new Color("#86EFAC"),
        new Color("#4ADE80"), new Color("#FDE047"), new Color("#FB7185"));

    public static readonly CarrierPalette AltoContraste = new(
        CarrierPaletteId.AltoContraste, "Alto Contraste (Baja Visión)",
        new Color("#000000"), new Color("#040914"), new Color("#2A2A2A"),
        new Color("#0B0B0B"), new Color("#1F1F1F"), new Color("#FFFFFF"),
        new Color("#FFFF00"), new Color("#FFFFFF"), new Color("#E5E7EB"),
        new Color("#00FF88"), new Color("#FFFF00"), new Color("#FF3B3B"));

    public static CarrierPalette Get(CarrierPaletteId id) => id switch
    {
        CarrierPaletteId.RadarNavalP31 => RadarNavalP31,
        CarrierPaletteId.AltoContraste => AltoContraste,
        _ => PriFlyNocturno
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int bw = 1, int radius = 6, int pad = 7) => new()
    {
        BgColor = bg, BorderColor = border,
        BorderWidthLeft = bw, BorderWidthRight = bw, BorderWidthTop = bw, BorderWidthBottom = bw,
        CornerRadiusTopLeft = radius, CornerRadiusTopRight = radius, CornerRadiusBottomLeft = radius, CornerRadiusBottomRight = radius,
        ContentMarginLeft = pad, ContentMarginRight = pad, ContentMarginTop = pad, ContentMarginBottom = pad
    };

    public static Theme BuildTheme(CarrierPalette p)
    {
        var t = new Theme();
        t.SetStylebox("panel", "PanelContainer", MakeBox(p.Surface, p.Border, 1, 6, 7));
        t.SetStylebox("normal", "Button", MakeBox(p.SurfaceAlt, p.Border, 1, 5, 6));
        t.SetStylebox("hover", "Button", MakeBox(p.SurfaceAlt.Lightened(0.16f), p.Accent, 2, 5, 6));
        t.SetStylebox("pressed", "Button", MakeBox(p.Accent.Darkened(0.32f), p.Accent, 2, 5, 6));
        t.SetStylebox("focus", "Button", MakeBox(p.SurfaceAlt, p.Accent, 2, 5, 6));
        t.SetStylebox("disabled", "Button", MakeBox(p.Bg, p.TextMuted.Darkened(0.5f), 1, 5, 6));

        t.SetStylebox("normal", "OptionButton", MakeBox(p.SurfaceAlt, p.Border, 1, 5, 6));
        t.SetStylebox("hover", "OptionButton", MakeBox(p.SurfaceAlt.Lightened(0.14f), p.Accent, 2, 5, 6));
        t.SetStylebox("pressed", "OptionButton", MakeBox(p.SurfaceAlt, p.Accent, 2, 5, 6));
        t.SetStylebox("focus", "OptionButton", MakeBox(p.SurfaceAlt, p.Accent, 2, 5, 6));

        t.SetStylebox("panel", "PopupMenu", MakeBox(p.Surface, p.Accent, 2, 5, 6));
        t.SetStylebox("hover", "PopupMenu", MakeBox(p.SurfaceAlt.Lightened(0.15f), p.Accent, 1, 4, 4));
        t.SetStylebox("normal", "LineEdit", MakeBox(p.Bg, p.Border, 1, 4, 6));
        t.SetStylebox("focus", "LineEdit", MakeBox(p.Bg, p.Accent, 2, 4, 6));

        t.SetColor("font_color", "Label", p.Text);
        t.SetColor("font_color", "Button", p.Text);
        t.SetColor("font_hover_color", "Button", p.Text);
        t.SetColor("font_focus_color", "Button", p.Text);
        t.SetColor("font_pressed_color", "Button", p.Text);
        t.SetColor("font_disabled_color", "Button", p.TextMuted);
        t.SetColor("font_color", "CheckBox", p.Text);
        t.SetColor("font_hover_color", "CheckBox", p.Accent);
        t.SetColor("font_color", "OptionButton", p.Text);
        t.SetColor("font_hover_color", "OptionButton", p.Accent);
        t.SetColor("font_color", "PopupMenu", p.Text);
        t.SetColor("font_hover_color", "PopupMenu", p.Accent);
        t.SetColor("font_color", "LineEdit", p.Accent);
        t.SetColor("font_placeholder_color", "LineEdit", p.TextMuted);
        return t;
    }
}
