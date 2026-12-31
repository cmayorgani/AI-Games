using Godot;

namespace BrickBreaker.GodotUi;

public enum ArenaPaletteId
{
    NeonArcade = 0,
    PhosphorP31 = 1,
    HighContrast = 2
}

public sealed record ArenaPalette(
    ArenaPaletteId Id,
    string Name,
    Color Background,
    Color ArenaBackground,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color GridLine,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color Selected,
    Color PaddleBody,
    Color PaddleEdge,
    Color PaddleLaser,
    Color PaddleCatch,
    Color BallCore,
    Color BallGlow,
    Color FireballCore,
    Color FireballOuter,
    Color ArmoredFill,
    Color ArmoredBorder,
    Color IndestructibleFill,
    Color IndestructibleRivet,
    Color ExplosiveFill,
    Color ExplosiveIcon,
    Color PowerBrickFill,
    Color PowerBrickStar,
    Color LaserColor,
    Color Warning,
    Color Critical,
    Color[] RowColors);

public static class GameTheme
{
    public static readonly ArenaPalette NeonArcade = new(
        Id: ArenaPaletteId.NeonArcade,
        Name: "Neón Arcade",
        Background: new Color("#05030D"),
        ArenaBackground: new Color("#0B081C"),
        Surface: new Color("#120E2A"),
        SurfaceElevated: new Color("#1C1540"),
        Border: new Color("#3D2E78"),
        GridLine: new Color(0.28f, 0.20f, 0.56f, 0.16f),
        Accent: new Color("#22D3EE"),
        TextPrimary: new Color("#F1F5FF"),
        TextMuted: new Color("#A5B4D4"),
        Selected: new Color("#FDE047"),
        PaddleBody: new Color("#E2E8F0"),
        PaddleEdge: new Color("#06B6D4"),
        PaddleLaser: new Color("#F43F5E"),
        PaddleCatch: new Color("#4ADE80"),
        BallCore: new Color("#FFFFFF"),
        BallGlow: new Color("#38BDF8"),
        FireballCore: new Color("#FEF08A"),
        FireballOuter: new Color("#F97316"),
        ArmoredFill: new Color("#64748B"),
        ArmoredBorder: new Color("#CBD5E1"),
        IndestructibleFill: new Color("#334155"),
        IndestructibleRivet: new Color("#E2E8F0"),
        ExplosiveFill: new Color("#DC2626"),
        ExplosiveIcon: new Color("#FEF08A"),
        PowerBrickFill: new Color("#0891B2"),
        PowerBrickStar: new Color("#FDE047"),
        LaserColor: new Color("#FB7185"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        RowColors: new[]
        {
            new Color("#F43F5E"),
            new Color("#FB7185"),
            new Color("#FB923C"),
            new Color("#FACC15"),
            new Color("#4ADE80"),
            new Color("#2DD4BF"),
            new Color("#38BDF8"),
            new Color("#818CF8"),
            new Color("#C084FC"),
            new Color("#E879F9")
        });

    public static readonly ArenaPalette PhosphorP31 = new(
        Id: ArenaPaletteId.PhosphorP31,
        Name: "Fósforo P31",
        Background: new Color("#020A05"),
        ArenaBackground: new Color("#041209"),
        Surface: new Color("#071C0F"),
        SurfaceElevated: new Color("#0D2B18"),
        Border: new Color("#1F5C36"),
        GridLine: new Color(0.20f, 0.62f, 0.34f, 0.16f),
        Accent: new Color("#4ADE80"),
        TextPrimary: new Color("#DCFCE7"),
        TextMuted: new Color("#7AB890"),
        Selected: new Color("#BEF264"),
        PaddleBody: new Color("#ECFDF5"),
        PaddleEdge: new Color("#22C55E"),
        PaddleLaser: new Color("#F59E0B"),
        PaddleCatch: new Color("#86EFAC"),
        BallCore: new Color("#ECFDF5"),
        BallGlow: new Color("#4ADE80"),
        FireballCore: new Color("#FEF08A"),
        FireballOuter: new Color("#F59E0B"),
        ArmoredFill: new Color("#166534"),
        ArmoredBorder: new Color("#86EFAC"),
        IndestructibleFill: new Color("#0B2E1A"),
        IndestructibleRivet: new Color("#4ADE80"),
        ExplosiveFill: new Color("#D97706"),
        ExplosiveIcon: new Color("#FEF9C3"),
        PowerBrickFill: new Color("#0D9488"),
        PowerBrickStar: new Color("#BEF264"),
        LaserColor: new Color("#FBBF24"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#F87171"),
        RowColors: new[]
        {
            new Color("#86EFAC"),
            new Color("#4ADE80"),
            new Color("#22C55E"),
            new Color("#16A34A"),
            new Color("#34D399"),
            new Color("#10B981"),
            new Color("#2DD4BF"),
            new Color("#A3E635"),
            new Color("#BEF264"),
            new Color("#D9F99D")
        });

    public static readonly ArenaPalette HighContrast = new(
        Id: ArenaPaletteId.HighContrast,
        Name: "Alto Contraste",
        Background: new Color("#000000"),
        ArenaBackground: new Color("#000000"),
        Surface: new Color("#0B0B0B"),
        SurfaceElevated: new Color("#181818"),
        Border: new Color("#FFFFFF"),
        GridLine: new Color(1.0f, 1.0f, 1.0f, 0.14f),
        Accent: new Color("#00FFFF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        Selected: new Color("#FFFF00"),
        PaddleBody: new Color("#FFFFFF"),
        PaddleEdge: new Color("#00FFFF"),
        PaddleLaser: new Color("#FF3333"),
        PaddleCatch: new Color("#00FF66"),
        BallCore: new Color("#FFFFFF"),
        BallGlow: new Color("#FFFF00"),
        FireballCore: new Color("#FFFFFF"),
        FireballOuter: new Color("#FF6600"),
        ArmoredFill: new Color("#666666"),
        ArmoredBorder: new Color("#FFFFFF"),
        IndestructibleFill: new Color("#222222"),
        IndestructibleRivet: new Color("#FFFFFF"),
        ExplosiveFill: new Color("#FF0000"),
        ExplosiveIcon: new Color("#FFFF00"),
        PowerBrickFill: new Color("#00AAFF"),
        PowerBrickStar: new Color("#FFFF00"),
        LaserColor: new Color("#FFFF00"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3333"),
        RowColors: new[]
        {
            new Color("#FF4444"),
            new Color("#FF8800"),
            new Color("#FFFF00"),
            new Color("#00FF66"),
            new Color("#00FFFF"),
            new Color("#33AAFF"),
            new Color("#CC66FF"),
            new Color("#FF66CC"),
            new Color("#FFFFFF"),
            new Color("#FFDD55")
        });

    public static ArenaPalette Get(ArenaPaletteId id) => id switch
    {
        ArenaPaletteId.NeonArcade => NeonArcade,
        ArenaPaletteId.PhosphorP31 => PhosphorP31,
        ArenaPaletteId.HighContrast => HighContrast,
        _ => NeonArcade
    };

    public static Color GetRowColor(ArenaPalette palette, int row)
    {
        int idx = ((row % palette.RowColors.Length) + palette.RowColors.Length) % palette.RowColors.Length;
        return palette.RowColors[idx];
    }

    public static Theme BuildGodotTheme(ArenaPalette palette)
    {
        var theme = new Theme { DefaultFontSize = 14 };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.12f), palette.Accent, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.14f), palette.Selected, 2, 4, 6);
        var buttonPressed = MakeBox(palette.Selected.Darkened(0.55f), palette.Selected, 2, 4, 6);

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
        theme.SetColor("font_focus_color", "Button", palette.Selected);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", palette.Accent);
        theme.SetColor("font_focus_color", "CheckBox", palette.Selected);

        var lineBg = MakeBox(palette.ArenaBackground, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.ArenaBackground, palette.Selected, 2, 3, 6);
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
