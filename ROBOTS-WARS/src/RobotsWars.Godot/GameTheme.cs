using Godot;

namespace RobotsWars.GodotUi;

public enum GamePaletteId
{
    CyberCyan,
    PhosphorP31,
    HighContrast
}

public sealed record GamePalette(
    GamePaletteId Id,
    string Name,
    Color Background,
    Color FloorA,
    Color FloorB,
    Color GridLine,
    Color Surface,
    Color SurfaceElevated,
    Color Border,
    Color PrimaryAccent,
    Color SecondaryAccent,
    Color TextPrimary,
    Color TextMuted,
    Color WallFill,
    Color WallBorder,
    Color BarrierFill,
    Color BarrierEdge,
    Color ElectricGlow,
    Color GateLocked,
    Color GateOpen,
    Color PlayerHull,
    Color PlayerTrim,
    Color ShieldColor,
    Color EnemyScout,
    Color EnemyTrooper,
    Color EnemyHeavy,
    Color EnemySniper,
    Color EnemyEmp,
    Color EnemyBoss,
    Color Danger,
    Color Warning,
    Color BulletPlayer,
    Color BulletEnemy);

public static class GameTheme
{
    public static readonly GamePalette CyberCyan = new(
        Id: GamePaletteId.CyberCyan,
        Name: "Ciber Cian",
        Background: new Color("#050B14"),
        FloorA: new Color("#0A1524"),
        FloorB: new Color("#0D1B2E"),
        GridLine: new Color(0.14f, 0.36f, 0.52f, 0.25f),
        Surface: new Color("#081320"),
        SurfaceElevated: new Color("#0F2236"),
        Border: new Color("#1F4B6E"),
        PrimaryAccent: new Color("#22D3EE"),
        SecondaryAccent: new Color("#38BDF8"),
        TextPrimary: new Color("#E6F7FF"),
        TextMuted: new Color("#7FB3CE"),
        WallFill: new Color("#16314A"),
        WallBorder: new Color("#38BDF8"),
        BarrierFill: new Color("#1E4E68"),
        BarrierEdge: new Color("#22D3EE"),
        ElectricGlow: new Color("#60A5FA"),
        GateLocked: new Color("#EF4444"),
        GateOpen: new Color("#22C55E"),
        PlayerHull: new Color("#FACC15"),
        PlayerTrim: new Color("#FEF08A"),
        ShieldColor: new Color("#38BDF8"),
        EnemyScout: new Color("#FB7185"),
        EnemyTrooper: new Color("#EF4444"),
        EnemyHeavy: new Color("#F97316"),
        EnemySniper: new Color("#C084FC"),
        EnemyEmp: new Color("#2DD4BF"),
        EnemyBoss: new Color("#DC2626"),
        Danger: new Color("#EF4444"),
        Warning: new Color("#FACC15"),
        BulletPlayer: new Color("#FEF08A"),
        BulletEnemy: new Color("#FB7185"));

    public static readonly GamePalette PhosphorP31 = new(
        Id: GamePaletteId.PhosphorP31,
        Name: "Fósforo P31 (Verde)",
        Background: new Color("#040D07"),
        FloorA: new Color("#07150C"),
        FloorB: new Color("#091C10"),
        GridLine: new Color(0.18f, 0.52f, 0.28f, 0.26f),
        Surface: new Color("#07140C"),
        SurfaceElevated: new Color("#0C2014"),
        Border: new Color("#1B432A"),
        PrimaryAccent: new Color("#4ADE80"),
        SecondaryAccent: new Color("#22C55E"),
        TextPrimary: new Color("#DDFCE7"),
        TextMuted: new Color("#7AB890"),
        WallFill: new Color("#112D1B"),
        WallBorder: new Color("#4ADE80"),
        BarrierFill: new Color("#1A4329"),
        BarrierEdge: new Color("#86EFAC"),
        ElectricGlow: new Color("#34D399"),
        GateLocked: new Color("#EF4444"),
        GateOpen: new Color("#4ADE80"),
        PlayerHull: new Color("#FDE047"),
        PlayerTrim: new Color("#FEF9C3"),
        ShieldColor: new Color("#4ADE80"),
        EnemyScout: new Color("#FB923C"),
        EnemyTrooper: new Color("#EF4444"),
        EnemyHeavy: new Color("#F59E0B"),
        EnemySniper: new Color("#E879F9"),
        EnemyEmp: new Color("#22D3EE"),
        EnemyBoss: new Color("#DC2626"),
        Danger: new Color("#EF4444"),
        Warning: new Color("#FACC15"),
        BulletPlayer: new Color("#FEF08A"),
        BulletEnemy: new Color("#FB923C"));

    public static readonly GamePalette HighContrast = new(
        Id: GamePaletteId.HighContrast,
        Name: "Alto Contraste (Baja Visión)",
        Background: new Color("#000000"),
        FloorA: new Color("#080808"),
        FloorB: new Color("#121212"),
        GridLine: new Color(1.0f, 1.0f, 1.0f, 0.20f),
        Surface: new Color("#000000"),
        SurfaceElevated: new Color("#171717"),
        Border: new Color("#FFFFFF"),
        PrimaryAccent: new Color("#FFFF00"),
        SecondaryAccent: new Color("#00FFFF"),
        TextPrimary: new Color("#FFFFFF"),
        TextMuted: new Color("#E5E5E5"),
        WallFill: new Color("#333333"),
        WallBorder: new Color("#FFFFFF"),
        BarrierFill: new Color("#0055AA"),
        BarrierEdge: new Color("#00FFFF"),
        ElectricGlow: new Color("#00FFFF"),
        GateLocked: new Color("#FF3333"),
        GateOpen: new Color("#00FF66"),
        PlayerHull: new Color("#FFFF00"),
        PlayerTrim: new Color("#FFFFFF"),
        ShieldColor: new Color("#00FFFF"),
        EnemyScout: new Color("#FF88FF"),
        EnemyTrooper: new Color("#FF3333"),
        EnemyHeavy: new Color("#FF8800"),
        EnemySniper: new Color("#CC66FF"),
        EnemyEmp: new Color("#00FFFF"),
        EnemyBoss: new Color("#FF0055"),
        Danger: new Color("#FF3333"),
        Warning: new Color("#FFFF00"),
        BulletPlayer: new Color("#FFFFFF"),
        BulletEnemy: new Color("#FF5555"));

    public static GamePalette Get(GamePaletteId id) => id switch
    {
        GamePaletteId.CyberCyan => CyberCyan,
        GamePaletteId.PhosphorP31 => PhosphorP31,
        GamePaletteId.HighContrast => HighContrast,
        _ => CyberCyan
    };

    public static Theme BuildGodotTheme(GamePalette palette)
    {
        var theme = new Theme { DefaultFontSize = 14 };

        var panelStyle = MakeBox(palette.Surface, palette.Border, 1, 4, 8);
        var elevatedStyle = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8);
        var buttonNormal = MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 6);
        var buttonHover = MakeBox(palette.SurfaceElevated.Lightened(0.08f), palette.PrimaryAccent, 1, 4, 6);
        var buttonFocus = MakeBox(palette.SurfaceElevated.Lightened(0.10f), palette.SecondaryAccent, 2, 4, 6);
        var buttonPressed = MakeBox(palette.SecondaryAccent.Darkened(0.55f), palette.SecondaryAccent, 2, 4, 6);

        theme.SetStylebox("panel", "Panel", panelStyle);
        theme.SetStylebox("panel", "PanelContainer", elevatedStyle);
        theme.SetStylebox("normal", "Button", buttonNormal);
        theme.SetStylebox("hover", "Button", buttonHover);
        theme.SetStylebox("focus", "Button", buttonFocus);
        theme.SetStylebox("pressed", "Button", buttonPressed);
        theme.SetStylebox("disabled", "Button", MakeBox(palette.Surface, palette.Border.Darkened(0.3f), 1, 4, 6));

        theme.SetColor("font_color", "Label", palette.TextPrimary);
        theme.SetColor("font_color", "Button", palette.TextPrimary);
        theme.SetColor("font_hover_color", "Button", palette.PrimaryAccent);
        theme.SetColor("font_focus_color", "Button", palette.SecondaryAccent);
        theme.SetColor("font_disabled_color", "Button", palette.TextMuted.Darkened(0.3f));

        theme.SetColor("font_color", "CheckBox", palette.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", palette.PrimaryAccent);

        var lineBg = MakeBox(palette.Background, palette.Border, 1, 3, 6);
        var lineFocus = MakeBox(palette.Background, palette.PrimaryAccent, 2, 3, 6);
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
