using Godot;

namespace Asteroides.GodotUi;

public enum SpacePaletteId
{
    NeonCyan,
    PhosphorP31,
    HighContrast
}

public sealed record SpacePalette(
    SpacePaletteId Id,
    string Name,
    Color Background,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color StarDim,
    Color StarBright,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color ShipFill,
    Color ShipStroke,
    Color ThrustFlame,
    Color ShieldRing,
    Color DriftVector,
    Color LaserNormal,
    Color LaserPiercing,
    Color RockFill,
    Color RockStroke,
    Color MetalFill,
    Color MetalStroke,
    Color MetalCrack,
    Color IceFill,
    Color IceStroke,
    Color VolatileFill,
    Color VolatileStroke,
    Color VolatileCore,
    Color Warning,
    Color Critical,
    Color PowerDouble,
    Color PowerLaser,
    Color PowerShield,
    Color PowerPulse);

public static class GameTheme
{
    public static readonly SpacePalette NeonCyan = new(
        Id: SpacePaletteId.NeonCyan,
        Name: "Espacio Neón Cian",
        Background: new Color("#050914"),
        Surface: new Color("#0A1224"),
        SurfaceElevated: new Color("#111D38"),
        Border: new Color("#1E3A5F"),
        StarDim: new Color(0.55f, 0.72f, 0.95f, 0.35f),
        StarBright: new Color(0.88f, 0.96f, 1.0f, 0.90f),
        Accent: new Color("#22D3EE"),
        TextPrimary: new Color("#E6F7FF"),
        TextMuted: new Color("#7EA3C4"),
        ShipFill: new Color("#0F2744"),
        ShipStroke: new Color("#38BDF8"),
        ThrustFlame: new Color("#FB923C"),
        ShieldRing: new Color("#22D3EE"),
        DriftVector: new Color(0.22f, 0.83f, 0.93f, 0.65f),
        LaserNormal: new Color("#67E8F9"),
        LaserPiercing: new Color("#F472B6"),
        RockFill: new Color("#1F2937"),
        RockStroke: new Color("#94A3B8"),
        MetalFill: new Color("#334155"),
        MetalStroke: new Color("#CBD5E1"),
        MetalCrack: new Color("#FACC15"),
        IceFill: new Color("#164E63"),
        IceStroke: new Color("#67E8F9"),
        VolatileFill: new Color("#451A03"),
        VolatileStroke: new Color("#FB923C"),
        VolatileCore: new Color("#EF4444"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        PowerDouble: new Color("#38BDF8"),
        PowerLaser: new Color("#F472B6"),
        PowerShield: new Color("#34D399"),
        PowerPulse: new Color("#FBBF24"));

    public static readonly SpacePalette PhosphorP31 = new(
        Id: SpacePaletteId.PhosphorP31,
        Name: "Radar Fósforo P31",
        Background: new Color("#040D07"),
        Surface: new Color("#07140C"),
        SurfaceElevated: new Color("#0C2014"),
        Border: new Color("#1B432A"),
        StarDim: new Color(0.25f, 0.72f, 0.40f, 0.30f),
        StarBright: new Color(0.65f, 0.98f, 0.75f, 0.85f),
        Accent: new Color("#4ADE80"),
        TextPrimary: new Color("#DDFCE7"),
        TextMuted: new Color("#7AB890"),
        ShipFill: new Color("#0B2A16"),
        ShipStroke: new Color("#4ADE80"),
        ThrustFlame: new Color("#FACC15"),
        ShieldRing: new Color("#86EFAC"),
        DriftVector: new Color(0.29f, 0.87f, 0.50f, 0.65f),
        LaserNormal: new Color("#BBF7D0"),
        LaserPiercing: new Color("#FDE047"),
        RockFill: new Color("#0F2417"),
        RockStroke: new Color("#4ADE80"),
        MetalFill: new Color("#163522"),
        MetalStroke: new Color("#A7F3D0"),
        MetalCrack: new Color("#FACC15"),
        IceFill: new Color("#0B2E26"),
        IceStroke: new Color("#5EEAD4"),
        VolatileFill: new Color("#2D1D06"),
        VolatileStroke: new Color("#FBBF24"),
        VolatileCore: new Color("#F97316"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        PowerDouble: new Color("#4ADE80"),
        PowerLaser: new Color("#FDE047"),
        PowerShield: new Color("#5EEAD4"),
        PowerPulse: new Color("#FB923C"));

    public static readonly SpacePalette HighContrast = new(
        Id: SpacePaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        Surface: new Color("#0A0A0A"),
        SurfaceElevated: new Color("#1A1A1A"),
        Border: new Color("#FFFFFF"),
        StarDim: new Color(1f, 1f, 1f, 0.30f),
        StarBright: new Color(1f, 1f, 1f, 0.95f),
        Accent: new Color("#FFFF00"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        ShipFill: new Color("#000000"),
        ShipStroke: new Color("#FFFF00"),
        ThrustFlame: new Color("#FF6600"),
        ShieldRing: new Color("#00FFFF"),
        DriftVector: new Color(1f, 1f, 0f, 0.95f),
        LaserNormal: new Color("#FFFFFF"),
        LaserPiercing: new Color("#FF00FF"),
        RockFill: new Color("#111111"),
        RockStroke: new Color("#FFFFFF"),
        MetalFill: new Color("#222222"),
        MetalStroke: new Color("#00FFFF"),
        MetalCrack: new Color("#FFFF00"),
        IceFill: new Color("#002244"),
        IceStroke: new Color("#00FFFF"),
        VolatileFill: new Color("#440000"),
        VolatileStroke: new Color("#FF6600"),
        VolatileCore: new Color("#FFFF00"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3333"),
        PowerDouble: new Color("#00FFFF"),
        PowerLaser: new Color("#FF00FF"),
        PowerShield: new Color("#00FF00"),
        PowerPulse: new Color("#FFFF00"));

    public static SpacePalette Get(SpacePaletteId id) => id switch
    {
        SpacePaletteId.NeonCyan => NeonCyan,
        SpacePaletteId.PhosphorP31 => PhosphorP31,
        SpacePaletteId.HighContrast => HighContrast,
        _ => NeonCyan
    };

    public static Theme BuildGodotTheme(SpacePalette palette)
    {
        var theme = new Theme
        {
            DefaultFontSize = 14
        };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.Accent, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Accent, 2, 4, 6);
        var buttonPressed = MakeBox(palette.Accent.Darkened(0.55f), palette.Accent, 2, 4, 6);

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
        theme.SetColor("font_focus_color", "Button", palette.Accent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        var lineBg = MakeBox(palette.Background, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.Background, palette.Accent, 2, 3, 6);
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
