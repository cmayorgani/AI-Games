using Godot;

namespace Sokoban.GodotUi;

public enum SokobanPaletteId
{
    WarehouseIndustrial,
    LogisticsP31,
    HighContrast
}

public sealed record SokobanPalette(
    SokobanPaletteId Id,
    string Name,
    Color Background,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color Primary,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color FloorA,
    Color FloorB,
    Color WallFill,
    Color WallTop,
    Color WallBorder,
    Color GoalFill,
    Color GoalBorder,
    Color BoxFill,
    Color BoxBorder,
    Color BoxOnGoalFill,
    Color BoxOnGoalBorder,
    Color PlayerBody,
    Color PlayerAccent,
    Color Warning,
    Color Critical,
    Color GridLine);

public static class GameTheme
{
    public static readonly SokobanPalette WarehouseIndustrial = new(
        Id: SokobanPaletteId.WarehouseIndustrial,
        Name: "Almacén Industrial",
        Background: new Color("#0E141B"),
        Surface: new Color("#151E28"),
        SurfaceElevated: new Color("#1E2A38"),
        Border: new Color("#33465B"),
        Primary: new Color("#38BDF8"),
        Accent: new Color("#10B981"),
        TextPrimary: new Color("#F1F5F9"),
        TextMuted: new Color("#94A3B8"),
        FloorA: new Color("#1F2A36"),
        FloorB: new Color("#243140"),
        WallFill: new Color("#3A4654"),
        WallTop: new Color("#4F5F73"),
        WallBorder: new Color("#64748B"),
        GoalFill: new Color(0.06f, 0.73f, 0.51f, 0.22f),
        GoalBorder: new Color("#34D399"),
        BoxFill: new Color("#B45309"),
        BoxBorder: new Color("#F59E0B"),
        BoxOnGoalFill: new Color("#059669"),
        BoxOnGoalBorder: new Color("#6EE7B7"),
        PlayerBody: new Color("#38BDF8"),
        PlayerAccent: new Color("#E0F2FE"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        GridLine: new Color(0.45f, 0.58f, 0.72f, 0.16f));

    public static readonly SokobanPalette LogisticsP31 = new(
        Id: SokobanPaletteId.LogisticsP31,
        Name: "Logística Espacial P31 (Verde)",
        Background: new Color("#040D07"),
        Surface: new Color("#07140C"),
        SurfaceElevated: new Color("#0C2014"),
        Border: new Color("#1B432A"),
        Primary: new Color("#4ADE80"),
        Accent: new Color("#22D3EE"),
        TextPrimary: new Color("#DDFCE7"),
        TextMuted: new Color("#7AB890"),
        FloorA: new Color("#08190E"),
        FloorB: new Color("#0B2012"),
        WallFill: new Color("#153520"),
        WallTop: new Color("#1E4D2F"),
        WallBorder: new Color("#4ADE80"),
        GoalFill: new Color(0.13f, 0.83f, 0.93f, 0.18f),
        GoalBorder: new Color("#22D3EE"),
        BoxFill: new Color("#1A472A"),
        BoxBorder: new Color("#86EFAC"),
        BoxOnGoalFill: new Color("#0E7490"),
        BoxOnGoalBorder: new Color("#67E8F9"),
        PlayerBody: new Color("#FACC15"),
        PlayerAccent: new Color("#FEF08A"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#EF4444"),
        GridLine: new Color(0.22f, 0.62f, 0.34f, 0.22f));

    public static readonly SokobanPalette HighContrast = new(
        Id: SokobanPaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        Surface: new Color("#09090B"),
        SurfaceElevated: new Color("#18181B"),
        Border: new Color("#FFFFFF"),
        Primary: new Color("#FDE047"),
        Accent: new Color("#22D3EE"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E4E4E7"),
        FloorA: new Color("#121214"),
        FloorB: new Color("#18181C"),
        WallFill: new Color("#27272A"),
        WallTop: new Color("#52525B"),
        WallBorder: new Color("#FFFFFF"),
        GoalFill: new Color(0.13f, 0.83f, 0.93f, 0.28f),
        GoalBorder: new Color("#22D3EE"),
        BoxFill: new Color("#CA8A04"),
        BoxBorder: new Color("#FEF08A"),
        BoxOnGoalFill: new Color("#0891B2"),
        BoxOnGoalBorder: new Color("#FFFFFF"),
        PlayerBody: new Color("#FFFFFF"),
        PlayerAccent: new Color("#FDE047"),
        Warning: new Color("#FDE047"),
        Critical: new Color("#FF4D4F"),
        GridLine: new Color(1.0f, 1.0f, 1.0f, 0.24f));

    public static SokobanPalette Get(SokobanPaletteId id) => id switch
    {
        SokobanPaletteId.WarehouseIndustrial => WarehouseIndustrial,
        SokobanPaletteId.LogisticsP31 => LogisticsP31,
        SokobanPaletteId.HighContrast => HighContrast,
        _ => WarehouseIndustrial
    };

    public static Theme BuildGodotTheme(SokobanPalette palette)
    {
        var theme = new Theme();
        theme.DefaultFontSize = 14;

        theme.SetStylebox("panel", "Panel", MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        theme.SetStylebox("panel", "PanelContainer", MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8));
        theme.SetStylebox("normal", "Button", MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6));
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceElevated.Lightened(0.08f), palette.Primary, 1, 4, 6));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.Accent, 2, 4, 6));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Primary.Darkened(0.55f), palette.Primary, 2, 4, 6));
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.3f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.Primary);
        theme.SetColor("font_focus_color", "Button", palette.Accent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        theme.SetStylebox("normal", "LineEdit", MakeBox(palette.Background, palette.Border, 1, 3, 6));
        theme.SetStylebox("focus", "LineEdit", MakeBox(palette.Background, palette.Primary, 2, 3, 6));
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
