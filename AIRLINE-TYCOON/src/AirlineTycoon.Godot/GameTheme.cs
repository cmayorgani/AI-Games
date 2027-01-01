using Godot;

namespace AirlineTycoon.GodotUi;

public enum AirlinePaletteId
{
    EjecutivoNocturno = 0,
    DiurnoCarta = 1,
    AltoContraste = 2
}

public sealed record AirlinePalette(
    AirlinePaletteId Id,
    string Name,
    string ShortDesc,
    Color Bg,
    Color OceanTop,
    Color OceanBottom,
    Color Land,
    Color LandHighlight,
    Color Coastline,
    Color GridLine,
    Color NightTint,
    Color Surface,
    Color SurfaceAlt,
    Color CardBg,
    Color Border,
    Color Accent,
    Color HubGold,
    Color Text,
    Color TextMuted,
    Color Profit,
    Color ProfitStrong,
    Color Warn,
    Color Loss,
    Color NeutralRoute,
    Color TooltipBg,
    Color[] RivalColors,
    bool IsLight)
{
    public Color Ocean => OceanBottom;
}

public static class GameTheme
{
    public const int BaseFontSize = 18;

    public static readonly AirlinePalette EjecutivoNocturno = new(
        Id: AirlinePaletteId.EjecutivoNocturno,
        Name: "Ejecutivo Nocturno",
        ShortDesc: "Azul marino profundo · acento cian y dorado",
        Bg: new Color("#060C18"),
        OceanTop: new Color("#0C1E38"),
        OceanBottom: new Color("#071326"),
        Land: new Color("#1B2F4A"),
        LandHighlight: new Color("#243E61"),
        Coastline: new Color("#4D88B8"),
        GridLine: new Color(0.35f, 0.62f, 0.88f, 0.16f),
        NightTint: new Color(0.01f, 0.03f, 0.09f, 0.44f),
        Surface: new Color("#0E1A2E"),
        SurfaceAlt: new Color("#192B47"),
        CardBg: new Color("#13233C"),
        Border: new Color("#2F5A82"),
        Accent: new Color("#38BDF8"),
        HubGold: new Color("#FBBF24"),
        Text: new Color("#F8FAFC"),
        TextMuted: new Color("#A8BDD4"),
        Profit: new Color("#4ADE80"),
        ProfitStrong: new Color("#22C55E"),
        Warn: new Color("#FACC15"),
        Loss: new Color("#F87171"),
        NeutralRoute: new Color("#64748B"),
        TooltipBg: new Color(0.04f, 0.09f, 0.17f, 0.96f),
        RivalColors: new[]
        {
            new Color(0.65f, 0.52f, 0.98f, 0.42f), // GL violeta
            new Color(0.98f, 0.60f, 0.25f, 0.42f), // EU naranja
            new Color(0.20f, 0.83f, 0.82f, 0.42f), // AP turquesa
            new Color(0.96f, 0.45f, 0.71f, 0.42f)  // LA magenta
        },
        IsLight: false);

    public static readonly AirlinePalette DiurnoCarta = new(
        Id: AirlinePaletteId.DiurnoCarta,
        Name: "Carta Diurna",
        ShortDesc: "Estilo atlas aeronáutico claro · alta legibilidad solar",
        Bg: new Color("#E2ECF5"),
        OceanTop: new Color("#BFE0F5"),
        OceanBottom: new Color("#9FCBE8"),
        Land: new Color("#EFE8D8"),
        LandHighlight: new Color("#FAF5E8"),
        Coastline: new Color("#5B7C96"),
        GridLine: new Color(0.18f, 0.34f, 0.50f, 0.18f),
        NightTint: new Color(0.07f, 0.13f, 0.26f, 0.30f),
        Surface: new Color("#F7FAFD"),
        SurfaceAlt: new Color("#E4EEF7"),
        CardBg: new Color("#FFFFFF"),
        Border: new Color("#7D9BB5"),
        Accent: new Color("#0369A1"),
        HubGold: new Color("#B45309"),
        Text: new Color("#0F172A"),
        TextMuted: new Color("#475569"),
        Profit: new Color("#15803D"),
        ProfitStrong: new Color("#166534"),
        Warn: new Color("#A16207"),
        Loss: new Color("#B91C1C"),
        NeutralRoute: new Color("#475569"),
        TooltipBg: new Color(0.98f, 0.99f, 1.0f, 0.97f),
        RivalColors: new[]
        {
            new Color(0.42f, 0.18f, 0.75f, 0.36f),
            new Color(0.76f, 0.32f, 0.04f, 0.36f),
            new Color(0.05f, 0.45f, 0.48f, 0.36f),
            new Color(0.72f, 0.11f, 0.39f, 0.36f)
        },
        IsLight: true);

    public static readonly AirlinePalette AltoContraste = new(
        Id: AirlinePaletteId.AltoContraste,
        Name: "Alto Contraste (Baja Visión)",
        ShortDesc: "Negro puro · bordes blancos · amarillo/verde/rojo intensos",
        Bg: new Color("#000000"),
        OceanTop: new Color("#05050A"),
        OceanBottom: new Color("#000000"),
        Land: new Color("#262626"),
        LandHighlight: new Color("#333333"),
        Coastline: new Color("#FFFFFF"),
        GridLine: new Color(1f, 1f, 1f, 0.24f),
        NightTint: new Color(0.0f, 0.0f, 0.0f, 0.55f),
        Surface: new Color("#0B0B0B"),
        SurfaceAlt: new Color("#1F1F1F"),
        CardBg: new Color("#121212"),
        Border: new Color("#FFFFFF"),
        Accent: new Color("#FFFF00"),
        HubGold: new Color("#FFD700"),
        Text: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E7EB"),
        Profit: new Color("#00FF88"),
        ProfitStrong: new Color("#00FFAA"),
        Warn: new Color("#FFFF00"),
        Loss: new Color("#FF4444"),
        NeutralRoute: new Color("#CCCCCC"),
        TooltipBg: new Color(0.0f, 0.0f, 0.0f, 0.98f),
        RivalColors: new[]
        {
            new Color(0.80f, 0.60f, 1.0f, 0.58f),
            new Color(1.0f, 0.70f, 0.20f, 0.58f),
            new Color(0.20f, 1.0f, 1.0f, 0.58f),
            new Color(1.0f, 0.45f, 0.85f, 0.58f)
        },
        IsLight: false);

    public static AirlinePalette Get(AirlinePaletteId id) => id switch
    {
        AirlinePaletteId.DiurnoCarta => DiurnoCarta,
        AirlinePaletteId.AltoContraste => AltoContraste,
        _ => EjecutivoNocturno
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int bw = 1, int radius = 8, int padH = 10, int padV = 8) => new()
    {
        BgColor = bg,
        BorderColor = border,
        BorderWidthLeft = bw,
        BorderWidthRight = bw,
        BorderWidthTop = bw,
        BorderWidthBottom = bw,
        CornerRadiusTopLeft = radius,
        CornerRadiusTopRight = radius,
        CornerRadiusBottomLeft = radius,
        CornerRadiusBottomRight = radius,
        ContentMarginLeft = padH,
        ContentMarginRight = padH,
        ContentMarginTop = padV,
        ContentMarginBottom = padV
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int bw, int radius, int pad) =>
        MakeBox(bg, border, bw, radius, pad, pad);

    public static Color ContrastTextOn(Color bg, AirlinePalette p)
    {
        float lum = (0.299f * bg.R) + (0.587f * bg.G) + (0.114f * bg.B);
        return lum > 0.52f ? new Color("#05080F") : Colors.White;
    }

    public static Theme BuildTheme(AirlinePalette p)
    {
        int bw = p.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        var t = new Theme { DefaultFontSize = BaseFontSize };

        t.SetStylebox("panel", "PanelContainer", MakeBox(p.Surface, p.Border, bw, 8, 8, 8));
        t.SetStylebox("panel", "TabContainer", MakeBox(p.Surface, p.Border, bw, 8, 8, 8));
        t.SetStylebox("tab_selected", "TabBar", MakeBox(p.Accent, p.Border, bw, 6, 12, 7));
        t.SetStylebox("tab_unselected", "TabBar", MakeBox(p.SurfaceAlt, p.Border, bw, 6, 10, 6));
        t.SetStylebox("tab_hovered", "TabBar", MakeBox(p.SurfaceAlt.Lightened(p.IsLight ? -0.06f : 0.12f), p.Accent, bw + 1, 6, 10, 6));

        t.SetStylebox("tab_selected", "TabContainer", MakeBox(p.Accent, p.Border, bw, 6, 12, 7));
        t.SetStylebox("tab_unselected", "TabContainer", MakeBox(p.SurfaceAlt, p.Border, bw, 6, 10, 6));
        t.SetStylebox("tab_hovered", "TabContainer", MakeBox(p.SurfaceAlt.Lightened(p.IsLight ? -0.06f : 0.12f), p.Accent, bw + 1, 6, 10, 6));

        t.SetStylebox("normal", "Button", MakeBox(p.SurfaceAlt, p.Border, bw, 6, 10, 6));
        t.SetStylebox("hover", "Button", MakeBox(p.SurfaceAlt.Lightened(p.IsLight ? -0.07f : 0.14f), p.Accent, 2, 6, 10, 6));
        t.SetStylebox("pressed", "Button", MakeBox(p.Accent, p.Text, 2, 6, 10, 6));
        t.SetStylebox("focus", "Button", MakeBox(p.SurfaceAlt, p.Accent, 2, 6, 10, 6));
        t.SetStylebox("disabled", "Button", MakeBox(p.Bg, p.Border.Darkened(0.3f), bw, 6, 10, 6));

        t.SetStylebox("normal", "OptionButton", MakeBox(p.SurfaceAlt, p.Border, bw, 6, 10, 6));
        t.SetStylebox("hover", "OptionButton", MakeBox(p.SurfaceAlt.Lightened(p.IsLight ? -0.07f : 0.12f), p.Accent, 2, 6, 10, 6));
        t.SetStylebox("pressed", "OptionButton", MakeBox(p.Accent, p.Border, 2, 6, 10, 6));
        t.SetStylebox("focus", "OptionButton", MakeBox(p.SurfaceAlt, p.Accent, 2, 6, 10, 6));

        t.SetStylebox("normal", "LineEdit", MakeBox(p.CardBg, p.Border, bw, 6, 10, 6));
        t.SetStylebox("focus", "LineEdit", MakeBox(p.CardBg, p.Accent, 2, 6, 10, 6));

        t.SetStylebox("panel", "PopupMenu", MakeBox(p.Surface, p.Border, 2, 6, 6, 6));
        t.SetStylebox("hover", "PopupMenu", MakeBox(p.Accent, p.Accent, 0, 4, 8, 4));
        t.SetStylebox("separator", "HSeparator", new StyleBoxLine { Color = p.Border, Thickness = 1 });

        t.SetColor("font_color", "Label", p.Text);
        t.SetColor("font_color", "Button", p.Text);
        t.SetColor("font_hover_color", "Button", p.Text);
        t.SetColor("font_focus_color", "Button", p.Text);
        t.SetColor("font_pressed_color", "Button", ContrastTextOn(p.Accent, p));
        t.SetColor("font_disabled_color", "Button", p.TextMuted);

        t.SetColor("font_color", "OptionButton", p.Text);
        t.SetColor("font_hover_color", "OptionButton", p.Text);
        t.SetColor("font_pressed_color", "OptionButton", ContrastTextOn(p.Accent, p));
        t.SetColor("font_focus_color", "OptionButton", p.Text);

        t.SetColor("font_color", "PopupMenu", p.Text);
        t.SetColor("font_hover_color", "PopupMenu", ContrastTextOn(p.Accent, p));

        t.SetColor("font_color", "CheckBox", p.Text);
        t.SetColor("font_hover_color", "CheckBox", p.Accent);
        t.SetColor("font_pressed_color", "CheckBox", p.Accent);
        t.SetColor("font_hover_pressed_color", "CheckBox", p.Accent);

        t.SetColor("font_color", "LineEdit", p.Text);
        t.SetColor("font_placeholder_color", "LineEdit", p.TextMuted);
        t.SetColor("caret_color", "LineEdit", p.Accent);

        t.SetColor("font_selected_color", "TabContainer", ContrastTextOn(p.Accent, p));
        t.SetColor("font_unselected_color", "TabContainer", p.Text);
        t.SetColor("font_hovered_color", "TabContainer", p.Accent);

        t.SetFontSize("font_size", "Label", BaseFontSize);
        t.SetFontSize("font_size", "Button", BaseFontSize - 1);
        t.SetFontSize("font_size", "OptionButton", BaseFontSize - 1);
        t.SetFontSize("font_size", "LineEdit", BaseFontSize - 1);
        t.SetFontSize("font_size", "CheckBox", BaseFontSize - 2);
        t.SetFontSize("font_size", "TabContainer", BaseFontSize - 2);
        t.SetFontSize("font_size", "PopupMenu", BaseFontSize - 1);

        return t;
    }
}
