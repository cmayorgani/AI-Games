using Godot;

namespace RunHorse.GodotUi;

public enum GamePaletteId
{
    HipodromoClasico,
    NocturnoTactico,
    AltoContraste
}

public sealed record GamePalette(
    GamePaletteId Id,
    string Name,
    Color Background,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color Accent,
    Color Selected,
    Color TextPrimary,
    Color TextMuted,
    Color Warning,
    Color Critical,
    Color Success,
    Color TurfBase,
    Color TurfStripe,
    Color DirtBase,
    Color DirtStripe,
    Color SynthBase,
    Color SynthStripe,
    Color RailColor);

public static class GameTheme
{
    public static readonly GamePalette HipodromoClasico = new(
        Id: GamePaletteId.HipodromoClasico,
        Name: "Hipódromo Clásico",
        Background: new Color("#0D1F17"),
        Surface: new Color("#122B20"),
        SurfaceElevated: new Color("#193B2C"),
        Border: new Color("#2D6149"),
        Accent: new Color("#F59E0B"),
        Selected: new Color("#38BDF8"),
        TextPrimary: new Color("#F1F5F9"),
        TextMuted: new Color("#9FC4B2"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#F87171"),
        Success: new Color("#34D399"),
        TurfBase: new Color("#1C6E42"),
        TurfStripe: new Color("#217C4C"),
        DirtBase: new Color("#9A6B43"),
        DirtStripe: new Color("#8A5E38"),
        SynthBase: new Color("#3E5466"),
        SynthStripe: new Color("#475F73"),
        RailColor: new Color("#F8FAFC"));

    public static readonly GamePalette NocturnoTactico = new(
        Id: GamePaletteId.NocturnoTactico,
        Name: "Nocturno Táctico",
        Background: new Color("#090E18"),
        Surface: new Color("#101827"),
        SurfaceElevated: new Color("#1A263C"),
        Border: new Color("#334B72"),
        Accent: new Color("#22D3EE"),
        Selected: new Color("#FACC15"),
        TextPrimary: new Color("#E2E8F0"),
        TextMuted: new Color("#94A3B8"),
        Warning: new Color("#FBBF24"),
        Critical: new Color("#FB7185"),
        Success: new Color("#4ADE80"),
        TurfBase: new Color("#12453A"),
        TurfStripe: new Color("#165245"),
        DirtBase: new Color("#5E432C"),
        DirtStripe: new Color("#523925"),
        SynthBase: new Color("#243248"),
        SynthStripe: new Color("#2C3C56"),
        RailColor: new Color("#CBD5E1"));

    public static readonly GamePalette AltoContraste = new(
        Id: GamePaletteId.AltoContraste,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        Surface: new Color("#0A0A0A"),
        SurfaceElevated: new Color("#181818"),
        Border: new Color("#FFFFFF"),
        Accent: new Color("#FFE600"),
        Selected: new Color("#00F0FF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        Warning: new Color("#FFE600"),
        Critical: new Color("#FF3B3B"),
        Success: new Color("#00FF85"),
        TurfBase: new Color("#0A331C"),
        TurfStripe: new Color("#114729"),
        DirtBase: new Color("#4A3010"),
        DirtStripe: new Color("#3B250B"),
        SynthBase: new Color("#1C2733"),
        SynthStripe: new Color("#263445"),
        RailColor: new Color("#FFFFFF"));

    public static GamePalette Get(GamePaletteId id) => id switch
    {
        GamePaletteId.HipodromoClasico => HipodromoClasico,
        GamePaletteId.NocturnoTactico => NocturnoTactico,
        GamePaletteId.AltoContraste => AltoContraste,
        _ => HipodromoClasico
    };

    public static Theme BuildGodotTheme(GamePalette palette)
    {
        var theme = new Theme();
        theme.DefaultFontSize = 14;

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 6, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 6, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 5, 7);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.Accent, 2, 5, 7);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Selected, 2, 5, 7);
        var buttonPressed = MakeBox(palette.Selected.Darkened(0.55f), palette.Selected, 2, 5, 7);
        var buttonDisabled = MakeBox(palette.Surface, palette.Border.Darkened(0.35f), 1, 5, 7);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", buttonDisabled);

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.Accent);
        theme.SetColor("font_focus_color", "Button", palette.Selected);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.30f));

        var lineBg = MakeBox(palette.Background, palette.Border, 1, 4, 6);
        var lineFocus = MakeBox(palette.Background, palette.Selected, 2, 4, 6);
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
