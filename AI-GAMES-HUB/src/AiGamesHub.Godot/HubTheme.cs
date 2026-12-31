using Godot;

namespace AiGamesHub.GodotUi;

public enum HubPaletteId
{
    AzulEspacial = 0,
    VerdeTactico = 1,
    AltoContraste = 2
}

public sealed record HubPalette(
    HubPaletteId Id,
    string Name,
    Color Bg,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Accent,
    Color Text,
    Color TextMuted,
    Color Success,
    Color Danger);

public static class HubTheme
{
    public static readonly HubPalette AzulEspacial = new(
        HubPaletteId.AzulEspacial, "Azul Espacial",
        new Color("#0B1120"), new Color("#111C33"), new Color("#1E293B"),
        new Color("#38BDF8"), new Color("#38BDF8"), new Color("#F8FAFC"),
        new Color("#94A3B8"), new Color("#4ADE80"), new Color("#F43F5E"));

    public static readonly HubPalette VerdeTactico = new(
        HubPaletteId.VerdeTactico, "Verde Táctico",
        new Color("#041008"), new Color("#0A1F12"), new Color("#143320"),
        new Color("#22C55E"), new Color("#4ADE80"), new Color("#DCFCE7"),
        new Color("#86EFAC"), new Color("#4ADE80"), new Color("#FB7185"));

    public static readonly HubPalette AltoContraste = new(
        HubPaletteId.AltoContraste, "Alto Contraste (Baja Visión)",
        new Color("#000000"), new Color("#111111"), new Color("#222222"),
        new Color("#FFFFFF"), new Color("#FFFF00"), new Color("#FFFFFF"),
        new Color("#E5E7EB"), new Color("#00FF88"), new Color("#FF3333"));

    public static HubPalette Get(HubPaletteId id) => id switch
    {
        HubPaletteId.VerdeTactico => VerdeTactico,
        HubPaletteId.AltoContraste => AltoContraste,
        _ => AzulEspacial
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 1, int radius = 8, int pad = 10) => new()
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
        ContentMarginLeft = pad,
        ContentMarginRight = pad,
        ContentMarginTop = pad,
        ContentMarginBottom = pad
    };

    public static Theme BuildTheme(HubPalette p)
    {
        var t = new Theme
        {
            DefaultFontSize = 22
        };
        t.SetStylebox("panel", "PanelContainer", MakeBox(p.Surface, p.Border, 1, 10, 12));
        t.SetStylebox("normal", "Button", MakeBox(p.SurfaceAlt, p.Border, 1, 8, 10));
        t.SetStylebox("hover", "Button", MakeBox(p.SurfaceAlt.Lightened(0.14f), p.Accent, 2, 8, 10));
        t.SetStylebox("pressed", "Button", MakeBox(p.Accent.Darkened(0.30f), p.Accent, 2, 8, 10));
        t.SetStylebox("focus", "Button", MakeBox(p.SurfaceAlt, p.Accent, 2, 8, 10));
        t.SetStylebox("normal", "LineEdit", MakeBox(p.Bg, p.Border, 1, 8, 10));
        t.SetStylebox("focus", "LineEdit", MakeBox(p.Bg, p.Accent, 2, 8, 10));
        t.SetStylebox("panel", "PopupMenu", MakeBox(p.Surface, p.Border, 2, 8, 8));
        t.SetStylebox("hover", "PopupMenu", MakeBox(p.SurfaceAlt.Lightened(0.16f), p.Accent, 1, 6, 8));
        t.SetColor("font_color", "Label", p.Text);
        t.SetColor("font_color", "Button", p.Text);
        t.SetColor("font_hover_color", "Button", p.Text);
        t.SetColor("font_focus_color", "Button", p.Text);
        t.SetColor("font_pressed_color", "Button", p.Text);
        t.SetColor("font_color", "OptionButton", p.Text);
        t.SetColor("font_hover_color", "OptionButton", p.Text);
        t.SetColor("font_focus_color", "OptionButton", p.Text);
        t.SetColor("font_pressed_color", "OptionButton", p.Text);
        t.SetColor("font_color", "PopupMenu", p.Text);
        t.SetColor("font_hover_color", "PopupMenu", p.Text);
        t.SetColor("font_color", "LineEdit", p.Text);
        t.SetColor("font_placeholder_color", "LineEdit", p.TextMuted);
        return t;
    }
}
