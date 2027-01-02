using System;
using Godot;

namespace MiniMetro.GodotUi;

public sealed record GamePalette(
    string Id,
    string DisplayName,
    bool IsDark,
    bool IsHighContrast,
    Color MapBg,
    Color WaterFill,
    Color WaterShore,
    Color GridLine,
    Color Ink,
    Color StationFill,
    Color UiWindow,
    Color UiPanel,
    Color UiCard,
    Color UiBorder,
    Color Accent,
    Color TextPrimary,
    Color TextMuted,
    Color Success,
    Color Warning,
    Color Danger,
    Color ShinkansenGold);

public static class GameTheme
{
    public const int BaseFontSize = 18;
    public const int SmallFontSize = 15;
    public const int HeaderFontSize = 22;
    public const int TitleFontSize = 36;

    // 8 colorblind-friendly transit line colors (distinct hue & luminance) with L1..L8 labels
    public static readonly Color[] LineColors =
    {
        new("#E03131"), // L1 Crimson Red
        new("#1971C2"), // L2 Transit Blue
        new("#F08C00"), // L3 Amber Orange
        new("#2F9E44"), // L4 Emerald Green
        new("#9C36B5"), // L5 Royal Violet
        new("#0C8599"), // L6 Deep Teal
        new("#C2255C"), // L7 Magenta Rose
        new("#6D4C41")  // L8 Umber Brown
    };

    public static readonly Color[] LineColorsHighContrast =
    {
        new("#FF4D4D"), // L1
        new("#4DABF7"), // L2
        new("#FFD43B"), // L3
        new("#69DB7C"), // L4
        new("#DA77F2"), // L5
        new("#3BC9DB"), // L6
        new("#FF87B2"), // L7
        new("#FFA94D")  // L8
    };

    public static readonly GamePalette[] Palettes =
    {
        // 1. Mapa Día Clásico (Harry Beck light paper style)
        new(
            Id: "classic_day",
            DisplayName: "Mapa Día Clásico",
            IsDark: false,
            IsHighContrast: false,
            MapBg: new Color("#F6F4EE"),
            WaterFill: new Color("#CBE4F3"),
            WaterShore: new Color("#9EC8E2"),
            GridLine: new Color(0.12f, 0.14f, 0.18f, 0.065f),
            Ink: new Color("#1F242D"),
            StationFill: new Color("#FFFFFF"),
            UiWindow: new Color("#ECE8DE"),
            UiPanel: new Color("#FFFFFF"),
            UiCard: new Color("#F3F0E8"),
            UiBorder: new Color("#C8C2B4"),
            Accent: new Color("#1971C2"),
            TextPrimary: new Color("#1F242D"),
            TextMuted: new Color("#5B6370"),
            Success: new Color("#2B8A3E"),
            Warning: new Color("#E67700"),
            Danger: new Color("#C92A2A"),
            ShinkansenGold: new Color("#D4A017")),

        // 2. Metro Nocturno (Modern transit ops dark map)
        new(
            Id: "night",
            DisplayName: "Metro Nocturno",
            IsDark: true,
            IsHighContrast: false,
            MapBg: new Color("#121722"),
            WaterFill: new Color("#1B2B44"),
            WaterShore: new Color("#2A446B"),
            GridLine: new Color(0.55f, 0.68f, 0.90f, 0.08f),
            Ink: new Color("#E8EEF8"),
            StationFill: new Color("#182030"),
            UiWindow: new Color("#0D111A"),
            UiPanel: new Color("#171E2C"),
            UiCard: new Color("#1F293B"),
            UiBorder: new Color("#334460"),
            Accent: new Color("#38BDF8"),
            TextPrimary: new Color("#E8EEF8"),
            TextMuted: new Color("#9AA8BE"),
            Success: new Color("#34D399"),
            Warning: new Color("#FBBF24"),
            Danger: new Color("#F87171"),
            ShinkansenGold: new Color("#FACC15")),

        // 3. Alto Contraste (WCAG maximal legibility)
        new(
            Id: "high_contrast",
            DisplayName: "Alto Contraste",
            IsDark: true,
            IsHighContrast: true,
            MapBg: new Color("#080A0F"),
            WaterFill: new Color("#163A63"),
            WaterShore: new Color("#4DABF7"),
            GridLine: new Color(1f, 1f, 1f, 0.12f),
            Ink: new Color("#FFFFFF"),
            StationFill: new Color("#000000"),
            UiWindow: new Color("#000000"),
            UiPanel: new Color("#0E1117"),
            UiCard: new Color("#161B22"),
            UiBorder: new Color("#FFFFFF"),
            Accent: new Color("#FFD43B"),
            TextPrimary: new Color("#FFFFFF"),
            TextMuted: new Color("#E2E8F0"),
            Success: new Color("#4ADE80"),
            Warning: new Color("#FFD43B"),
            Danger: new Color("#FF4D4D"),
            ShinkansenGold: new Color("#FFE066"))
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static Color GetLineColor(int lineId, GamePalette palette)
    {
        var arr = palette.IsHighContrast ? LineColorsHighContrast : LineColors;
        return arr[Math.Clamp(lineId, 0, arr.Length - 1)];
    }

    public static string GetLineLabel(int lineId) => $"L{lineId + 1}";

    public static StyleBoxFlat MakePanelStyle(Color bg, Color border, int borderWidth = 2, int radius = 8, int pad = 8)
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

    public static Theme BuildTheme(GamePalette p)
    {
        var theme = new Theme
        {
            DefaultFontSize = BaseFontSize
        };

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        Color hoverText = p.IsDark ? p.UiWindow : new Color("#FFFFFF");
        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", hoverText);
        theme.SetColor("font_pressed_color", "Button", hoverText);
        theme.SetColor("font_focus_color", "Button", p.TextPrimary);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Lerp(p.UiPanel, 0.45f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.UiCard, p.UiBorder, 1, 6, 7));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.Accent, 1, 6, 7));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Darkened(0.12f), p.Ink, 1, 6, 7));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.UiPanel, p.UiBorder.Lerp(p.UiPanel, 0.55f), 1, 6, 7));

        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.UiPanel, p.UiBorder, 2, 8, 8));
        theme.SetColor("font_color", "CheckBox", p.TextPrimary);
        theme.SetFontSize("font_size", "CheckBox", BaseFontSize - 1);

        theme.SetColor("font_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_hover_color", "OptionButton", p.TextPrimary);
        theme.SetStylebox("normal", "OptionButton", MakePanelStyle(p.UiCard, p.UiBorder, 1, 6, 7));
        theme.SetStylebox("hover", "OptionButton", MakePanelStyle(p.UiCard, p.Accent, 2, 6, 7));

        theme.SetStylebox("background", "ProgressBar", MakePanelStyle(p.UiCard, p.UiBorder, 1, 4, 1));
        theme.SetStylebox("fill", "ProgressBar", MakePanelStyle(p.Accent, p.Accent, 0, 3, 0));

        return theme;
    }
}
