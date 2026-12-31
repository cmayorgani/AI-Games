using System;
using Godot;
using PacMan.Simulation;

namespace PacMan.GodotUi;

public enum PacManPaletteId
{
    ArcadeClassic1980 = 0,
    LabyrinthP31 = 1,
    HighContrast = 2
}

public sealed record PacManPalette(
    PacManPaletteId Id,
    string Name,
    Color Background,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color Primary,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color MazeBg,
    Color WallStroke,
    Color WallFill,
    Color WallGlow,
    Color GhostDoor,
    Color DotColor,
    Color EnergizerColor,
    Color TunnelTint,
    Color PacManColor,
    Color BlinkyColor,
    Color PinkyColor,
    Color InkyColor,
    Color ClydeColor,
    Color FrightenedBlue,
    Color FrightenedFlash,
    Color FruitColor,
    Color Warning,
    Color Critical);

public static class GameTheme
{
    public static readonly PacManPalette ArcadeClassic1980 = new(
        Id: PacManPaletteId.ArcadeClassic1980,
        Name: "Arcade Clásico 1980",
        Background: new Color("#050714"),
        Surface: new Color("#0B1026"),
        SurfaceElevated: new Color("#131C3E"),
        Border: new Color("#2A3B8F"),
        Primary: new Color("#FACC15"),
        Accent: new Color("#38BDF8"),
        TextPrimary: new Color("#F8FAFC"),
        TextMuted: new Color("#94A3B8"),
        MazeBg: new Color("#02030A"),
        WallStroke: new Color("#2563EB"),
        WallFill: new Color("#0B1540"),
        WallGlow: new Color(0.22f, 0.45f, 1.0f, 0.35f),
        GhostDoor: new Color("#F472B6"),
        DotColor: new Color("#FDE68A"),
        EnergizerColor: new Color("#FEF08A"),
        TunnelTint: new Color(0.15f, 0.25f, 0.65f, 0.14f),
        PacManColor: new Color("#FACC15"),
        BlinkyColor: new Color("#EF4444"),
        PinkyColor: new Color("#F472B6"),
        InkyColor: new Color("#22D3EE"),
        ClydeColor: new Color("#FB923C"),
        FrightenedBlue: new Color("#1D4ED8"),
        FrightenedFlash: new Color("#F8FAFC"),
        FruitColor: new Color("#FB7185"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#F43F5E"));

    public static readonly PacManPalette LabyrinthP31 = new(
        Id: PacManPaletteId.LabyrinthP31,
        Name: "Laberinto P31 (Verde)",
        Background: new Color("#030A06"),
        Surface: new Color("#07150C"),
        SurfaceElevated: new Color("#0E2616"),
        Border: new Color("#1F5431"),
        Primary: new Color("#4ADE80"),
        Accent: new Color("#22D3EE"),
        TextPrimary: new Color("#DCFCE7"),
        TextMuted: new Color("#7BB992"),
        MazeBg: new Color("#020603"),
        WallStroke: new Color("#22C55E"),
        WallFill: new Color("#092112"),
        WallGlow: new Color(0.18f, 0.85f, 0.42f, 0.30f),
        GhostDoor: new Color("#67E8F9"),
        DotColor: new Color("#BBF7D0"),
        EnergizerColor: new Color("#4ADE80"),
        TunnelTint: new Color(0.12f, 0.55f, 0.28f, 0.16f),
        PacManColor: new Color("#FDE047"),
        BlinkyColor: new Color("#F87171"),
        PinkyColor: new Color("#F9A8D4"),
        InkyColor: new Color("#22D3EE"),
        ClydeColor: new Color("#FDBA74"),
        FrightenedBlue: new Color("#0284C7"),
        FrightenedFlash: new Color("#ECFDF5"),
        FruitColor: new Color("#A3E635"),
        Warning: new Color("#FACC15"),
        Critical: new Color("#FB7185"));

    public static readonly PacManPalette HighContrast = new(
        Id: PacManPaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        Surface: new Color("#09090B"),
        SurfaceElevated: new Color("#18181B"),
        Border: new Color("#FFFFFF"),
        Primary: new Color("#FFFF00"),
        Accent: new Color("#00FFFF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E4E4E7"),
        MazeBg: new Color("#000000"),
        WallStroke: new Color("#FFFFFF"),
        WallFill: new Color("#18181B"),
        WallGlow: new Color(1.0f, 1.0f, 1.0f, 0.22f),
        GhostDoor: new Color("#00FFFF"),
        DotColor: new Color("#FFFFFF"),
        EnergizerColor: new Color("#FFFF00"),
        TunnelTint: new Color(1.0f, 1.0f, 1.0f, 0.10f),
        PacManColor: new Color("#FFFF00"),
        BlinkyColor: new Color("#FF3B30"),
        PinkyColor: new Color("#FF70D9"),
        InkyColor: new Color("#00FFFF"),
        ClydeColor: new Color("#FFA500"),
        FrightenedBlue: new Color("#2563EB"),
        FrightenedFlash: new Color("#FFFFFF"),
        FruitColor: new Color("#00FF7F"),
        Warning: new Color("#FFFF00"),
        Critical: new Color("#FF3B30"));

    public static PacManPalette Get(PacManPaletteId id) => id switch
    {
        PacManPaletteId.LabyrinthP31 => LabyrinthP31,
        PacManPaletteId.HighContrast => HighContrast,
        _ => ArcadeClassic1980
    };

    public static Color GetGhostColor(PacManPalette palette, GhostId id) => id switch
    {
        GhostId.Blinky => palette.BlinkyColor,
        GhostId.Pinky => palette.PinkyColor,
        GhostId.Inky => palette.InkyColor,
        GhostId.Clyde => palette.ClydeColor,
        _ => palette.BlinkyColor
    };

    public static StyleBoxFlat MakeBox(
        Color bg,
        Color border,
        int borderWidth = 1,
        int radius = 8,
        int padH = 10,
        int padV = 6)
    {
        var box = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = radius,
            CornerRadiusTopRight = radius,
            CornerRadiusBottomRight = radius,
            CornerRadiusBottomLeft = radius,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV
        };
        return box;
    }

    public static Theme BuildGodotTheme(PacManPalette palette)
    {
        var theme = new Theme();
        theme.DefaultFontSize = 14;

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.Primary);
        theme.SetColor("font_pressed_color", "Button", palette.Background);
        theme.SetColor("font_focus_color", "Button", palette.Primary);
        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);

        theme.SetStylebox("panel", "PanelContainer", MakeBox(palette.Surface, palette.Border, 1, 8, 10, 6));
        theme.SetStylebox("normal", "Button", MakeBox(palette.SurfaceElevated, palette.Border, 1, 6, 10, 6));
        theme.SetStylebox("hover", "Button", MakeBox(palette.SurfaceElevated.Lightened(0.08f), palette.Primary, 2, 6, 10, 6));
        theme.SetStylebox("pressed", "Button", MakeBox(palette.Primary, palette.Primary, 2, 6, 10, 6));
        theme.SetStylebox("focus", "Button", MakeBox(palette.SurfaceElevated, palette.Accent, 2, 6, 10, 6));
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.3f), 1, 6, 10, 6));

        return theme;
    }
}
