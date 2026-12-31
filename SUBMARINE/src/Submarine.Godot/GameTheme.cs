using Godot;

namespace Submarine.GodotUi;

public enum SubPaletteId
{
    SonarP31 = 0,
    CicAmbar = 1,
    AltoContraste = 2
}

public sealed record SubPalette(
    SubPaletteId Id,
    string Name,
    Color Bg,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color Primary,
    Color Secondary,
    Color Text,
    Color TextMuted,
    Color Warning,
    Color Danger,
    Color Neutral,
    Color ThermoclineTint);

public static class GameTheme
{
    public static readonly SubPalette SonarP31 = new(
        Id: SubPaletteId.SonarP31,
        Name: "Sonar Verde P31",
        Bg: new Color("#030A06"),
        Surface: new Color("#08160E"),
        SurfaceAlt: new Color("#10291B"),
        Border: new Color("#22C55E"),
        Primary: new Color("#4ADE80"),
        Secondary: new Color("#22D3EE"),
        Text: new Color("#DCFCE7"),
        TextMuted: new Color("#86EFAC"),
        Warning: new Color("#FACC15"),
        Danger: new Color("#F43F5E"),
        Neutral: new Color("#38BDF8"),
        ThermoclineTint: new Color(0.13f, 0.83f, 0.93f, 0.16f));

    public static readonly SubPalette CicAmbar = new(
        Id: SubPaletteId.CicAmbar,
        Name: "CIC Ámbar Nocturno",
        Bg: new Color("#0D0802"),
        Surface: new Color("#1B1206"),
        SurfaceAlt: new Color("#2E1F0A"),
        Border: new Color("#F59E0B"),
        Primary: new Color("#FBBF24"),
        Secondary: new Color("#FB923C"),
        Text: new Color("#FEF3C7"),
        TextMuted: new Color("#D97706"),
        Warning: new Color("#FDE047"),
        Danger: new Color("#EF4444"),
        Neutral: new Color("#38BDF8"),
        ThermoclineTint: new Color(0.98f, 0.57f, 0.24f, 0.16f));

    public static readonly SubPalette AltoContraste = new(
        Id: SubPaletteId.AltoContraste,
        Name: "Alto Contraste (Baja Visión)",
        Bg: new Color("#000000"),
        Surface: new Color("#0F0F0F"),
        SurfaceAlt: new Color("#222222"),
        Border: new Color("#FFFFFF"),
        Primary: new Color("#00FF88"),
        Secondary: new Color("#00FFFF"),
        Text: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E7EB"),
        Warning: new Color("#FFFF00"),
        Danger: new Color("#FF3333"),
        Neutral: new Color("#66CCFF"),
        ThermoclineTint: new Color(0.0f, 1.0f, 1.0f, 0.20f));

    public static SubPalette Get(SubPaletteId id) => id switch
    {
        SubPaletteId.CicAmbar => CicAmbar,
        SubPaletteId.AltoContraste => AltoContraste,
        _ => SonarP31
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 1, int radius = 5, int pad = 6) => new()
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

    public static Theme BuildGodotTheme(SubPalette palette)
    {
        var theme = new Theme();
        theme.SetStylebox("panel", "PanelContainer", MakeBox(palette.Surface, palette.Border, 1, 5, 6));
        theme.SetStylebox("normal", "Button", MakeBox(palette.SurfaceAlt, palette.Border, 1, 4, 6));
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceAlt.Lightened(0.14f), palette.Primary, 2, 4, 6));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Primary.Darkened(0.35f), palette.Primary, 2, 4, 6));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceAlt, palette.Primary, 2, 4, 6));
        theme.SetStylebox("normal", "LineEdit", MakeBox(palette.Bg, palette.Border, 1, 4, 6));
        theme.SetStylebox("focus", "LineEdit", MakeBox(palette.Bg, palette.Primary, 2, 4, 6));

        theme.SetColor("font_color", "Label", palette.Text);
        theme.SetColor("font_color", "Button", palette.Text);
        theme.SetColor("font_hover_color", "Button", palette.Text);
        theme.SetColor("font_focus_color", "Button", palette.Text);
        theme.SetColor("font_pressed_color", "Button", palette.Text);
        theme.SetColor("font_color", "CheckBox", palette.Text);
        theme.SetColor("font_color", "OptionButton", palette.Text);
        theme.SetColor("font_color", "LineEdit", palette.Primary);
        theme.SetColor("font_placeholder_color", "LineEdit", palette.TextMuted);
        return theme;
    }
}
