using Godot;
using Tetris.Simulation;

namespace Tetris.GodotUi;

public enum TetrisPaletteId
{
    NeonArcade = 0,
    GameBoyClasico = 1,
    AltoContraste = 2
}

public sealed record TetrisPalette(
    TetrisPaletteId Id,
    string Name,
    Color Bg,
    Color Surface,
    Color SurfaceAlt,
    Color Border,
    Color GridLine,
    Color GhostColor,
    Color Text,
    Color TextMuted,
    Color Accent,
    Color Danger,
    Color Success,
    Color PieceI,
    Color PieceO,
    Color PieceT,
    Color PieceS,
    Color PieceZ,
    Color PieceJ,
    Color PieceL)
{
    public Color GetPieceColor(TetrominoType type) => type switch
    {
        TetrominoType.I => PieceI,
        TetrominoType.O => PieceO,
        TetrominoType.T => PieceT,
        TetrominoType.S => PieceS,
        TetrominoType.Z => PieceZ,
        TetrominoType.J => PieceJ,
        TetrominoType.L => PieceL,
        _ => Accent
    };
}

public static class GameTheme
{
    public static readonly TetrisPalette NeonArcade = new(
        Id: TetrisPaletteId.NeonArcade,
        Name: "Neón Arcade",
        Bg: new Color("#0B1120"),
        Surface: new Color("#111827"),
        SurfaceAlt: new Color("#1E293B"),
        Border: new Color("#38BDF8"),
        GridLine: new Color("#1E293B"),
        GhostColor: new Color("#94A3B8"),
        Text: new Color("#F8FAFC"),
        TextMuted: new Color("#94A3B8"),
        Accent: new Color("#38BDF8"),
        Danger: new Color("#F43F5E"),
        Success: new Color("#10B981"),
        PieceI: new Color("#22D3EE"),
        PieceO: new Color("#FACC15"),
        PieceT: new Color("#C084FC"),
        PieceS: new Color("#4ADE80"),
        PieceZ: new Color("#FB7185"),
        PieceJ: new Color("#60A5FA"),
        PieceL: new Color("#FB923C"));

    public static readonly TetrisPalette GameBoyClasico = new(
        Id: TetrisPaletteId.GameBoyClasico,
        Name: "Game Boy Clásico",
        Bg: new Color("#0F380F"),
        Surface: new Color("#1B4D1B"),
        SurfaceAlt: new Color("#306230"),
        Border: new Color("#8BAC0F"),
        GridLine: new Color("#255325"),
        GhostColor: new Color("#8BAC0F"),
        Text: new Color("#E6F2B8"),
        TextMuted: new Color("#9BBC0F"),
        Accent: new Color("#CADC9F"),
        Danger: new Color("#FDE047"),
        Success: new Color("#9BBC0F"),
        PieceI: new Color("#9BBC0F"),
        PieceO: new Color("#CADC9F"),
        PieceT: new Color("#8BAC0F"),
        PieceS: new Color("#A8C820"),
        PieceZ: new Color("#6B8E23"),
        PieceJ: new Color("#B5D630"),
        PieceL: new Color("#D4E88A"));

    public static readonly TetrisPalette AltoContraste = new(
        Id: TetrisPaletteId.AltoContraste,
        Name: "Alto Contraste (Baja Visión)",
        Bg: new Color("#000000"),
        Surface: new Color("#111111"),
        SurfaceAlt: new Color("#222222"),
        Border: new Color("#FFFFFF"),
        GridLine: new Color("#333333"),
        GhostColor: new Color("#FFFFFF"),
        Text: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E7EB"),
        Accent: new Color("#FFFF00"),
        Danger: new Color("#FF3B30"),
        Success: new Color("#00FF88"),
        PieceI: new Color("#00FFFF"),
        PieceO: new Color("#FFFF00"),
        PieceT: new Color("#FF00FF"),
        PieceS: new Color("#00FF00"),
        PieceZ: new Color("#FF3333"),
        PieceJ: new Color("#4DA6FF"),
        PieceL: new Color("#FF9900"));

    public static TetrisPalette Get(TetrisPaletteId id) => id switch
    {
        TetrisPaletteId.GameBoyClasico => GameBoyClasico,
        TetrisPaletteId.AltoContraste => AltoContraste,
        _ => NeonArcade
    };

    public static StyleBoxFlat MakeBox(Color bg, Color border, int borderWidth = 1, int radius = 6, int pad = 8)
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
            ContentMarginLeft = pad,
            ContentMarginRight = pad,
            ContentMarginTop = pad,
            ContentMarginBottom = pad
        };
    }

    public static Theme BuildGodotTheme(TetrisPalette palette)
    {
        var theme = new Theme();
        theme.SetStylebox("panel", "PanelContainer", MakeBox(palette.Surface, palette.Border, 1, 6, 8));
        theme.SetStylebox("normal", "Button", MakeBox(palette.SurfaceAlt, palette.Border, 1, 5, 8));
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceAlt.Lightened(0.12f), palette.Accent, 2, 5, 8));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Accent.Darkened(0.25f), palette.Accent, 2, 5, 8));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceAlt, palette.Accent, 2, 5, 8));

        theme.SetColor("font_color", "Label", palette.Text);
        theme.SetColor("font_color", "Button", palette.Text);
        theme.SetColor("font_hover_color", "Button", palette.Text);
        theme.SetColor("font_focus_color", "Button", palette.Text);
        theme.SetColor("font_pressed_color", "Button", palette.Text);
        theme.SetColor("font_color", "CheckBox", palette.Text);
        theme.SetColor("font_color", "OptionButton", palette.Text);
        return theme;
    }
}
