using System;
using Godot;

namespace MiniMetro.GodotUi;

public sealed record GamePalette(
    string Id,
    string DisplayName,
    bool IsDark,
    Color MapBg,
    Color WaterFill,
    Color WaterDeep,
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

    // 8 high-contrast, colorblind-friendly transit line colors tailored per theme
    public static readonly Color[] LineColorsDark =
    {
        new("#FF5263"), // L1 Coral Red
        new("#38BDF8"), // L2 Sky Blue
        new("#FBBF24"), // L3 Amber Gold
        new("#34D399"), // L4 Mint Emerald
        new("#C084FC"), // L5 Soft Violet
        new("#22D3EE"), // L6 Bright Cyan
        new("#F472B6"), // L7 Rose Pink
        new("#FB923C")  // L8 Warm Orange
    };

    public static readonly Color[] LineColorsLight =
    {
        new("#DC2626"), // L1 Crimson Red
        new("#1D4ED8"), // L2 Royal Blue
        new("#EA580C"), // L3 Deep Orange
        new("#15803D"), // L4 Forest Green
        new("#9333EA"), // L5 Transit Purple
        new("#0E7490"), // L6 Deep Teal
        new("#BE185D"), // L7 Magenta Rose
        new("#78350F")  // L8 Umber Brown
    };

    public static readonly GamePalette[] Palettes =
    {
        // 0. Modo Oscuro (Default)
        new(
            Id: "dark",
            DisplayName: "Modo Oscuro",
            IsDark: true,
            MapBg: new Color("#0F172A"),
            WaterFill: new Color("#1B365D"),
            WaterDeep: new Color("#142847"),
            WaterShore: new Color("#2A528A"),
            GridLine: new Color(0.58f, 0.72f, 0.92f, 0.08f),
            Ink: new Color("#F8FAFC"),
            StationFill: new Color("#0B1220"),
            UiWindow: new Color("#090E1A"),
            UiPanel: new Color("#131C2E"),
            UiCard: new Color("#1E293B"),
            UiBorder: new Color("#3B4D6B"),
            Accent: new Color("#38BDF8"),
            TextPrimary: new Color("#F8FAFC"),
            TextMuted: new Color("#94A3B8"),
            Success: new Color("#34D399"),
            Warning: new Color("#FBBF24"),
            Danger: new Color("#F87171"),
            ShinkansenGold: new Color("#FACC15")),

        // 1. Modo Claro
        new(
            Id: "light",
            DisplayName: "Modo Claro",
            IsDark: false,
            MapBg: new Color("#F8F6F0"),
            WaterFill: new Color("#C5E4F7"),
            WaterDeep: new Color("#B2D8F2"),
            WaterShore: new Color("#7EB8DC"),
            GridLine: new Color(0.10f, 0.14f, 0.20f, 0.06f),
            Ink: new Color("#18202C"),
            StationFill: new Color("#FFFFFF"),
            UiWindow: new Color("#ECE8DF"),
            UiPanel: new Color("#FFFFFF"),
            UiCard: new Color("#F2EFE7"),
            UiBorder: new Color("#BCB6A8"),
            Accent: new Color("#1971C2"),
            TextPrimary: new Color("#18202C"),
            TextMuted: new Color("#4B5563"),
            Success: new Color("#2B8A3E"),
            Warning: new Color("#D97706"),
            Danger: new Color("#DC2626"),
            ShinkansenGold: new Color("#D4A017"))
    };

    public static GamePalette GetPalette(int index)
    {
        if (index < 0 || index >= Palettes.Length) return Palettes[0];
        return Palettes[index];
    }

    public static Color GetLineColor(int lineId, GamePalette palette)
    {
        var arr = palette.IsDark ? LineColorsDark : LineColorsLight;
        return arr[Math.Clamp(lineId, 0, arr.Length - 1)];
    }

    public static string GetLineLabel(int lineId) => $"L{lineId + 1}";

    public static Color GetContrastTextColor(Color bg)
    {
        float lum = (0.299f * bg.R) + (0.587f * bg.G) + (0.114f * bg.B);
        return lum > 0.56f ? new Color("#0F172A") : new Color("#FFFFFF");
    }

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

        Color hoverText = p.IsDark ? p.UiWindow : new Color("#FFFFFF");

        theme.SetColor("font_color", "Label", p.TextPrimary);
        theme.SetFontSize("font_size", "Label", BaseFontSize);

        // Buttons
        theme.SetColor("font_color", "Button", p.TextPrimary);
        theme.SetColor("font_hover_color", "Button", hoverText);
        theme.SetColor("font_pressed_color", "Button", hoverText);
        theme.SetColor("font_hover_pressed_color", "Button", hoverText);
        theme.SetColor("font_focus_color", "Button", p.TextPrimary);
        theme.SetColor("font_disabled_color", "Button", p.TextMuted.Lerp(p.UiPanel, 0.45f));
        theme.SetFontSize("font_size", "Button", SmallFontSize + 1);
        theme.SetStylebox("normal", "Button", MakePanelStyle(p.UiCard, p.UiBorder, 1, 6, 7));
        theme.SetStylebox("hover", "Button", MakePanelStyle(p.Accent, p.Accent, 1, 6, 7));
        theme.SetStylebox("pressed", "Button", MakePanelStyle(p.Accent.Darkened(0.12f), p.Ink, 1, 6, 7));
        theme.SetStylebox("focus", "Button", MakePanelStyle(p.UiCard, p.Accent, 2, 6, 7));
        theme.SetStylebox("disabled", "Button", MakePanelStyle(p.UiPanel, p.UiBorder.Lerp(p.UiPanel, 0.55f), 1, 6, 7));

        // PanelContainer
        theme.SetStylebox("panel", "PanelContainer", MakePanelStyle(p.UiPanel, p.UiBorder, 2, 8, 8));

        // CheckBox (all states so text is never invisible)
        theme.SetColor("font_color", "CheckBox", p.TextPrimary);
        theme.SetColor("font_hover_color", "CheckBox", p.Accent);
        theme.SetColor("font_pressed_color", "CheckBox", p.TextPrimary);
        theme.SetColor("font_hover_pressed_color", "CheckBox", p.Accent);
        theme.SetColor("font_focus_color", "CheckBox", p.TextPrimary);
        theme.SetFontSize("font_size", "CheckBox", BaseFontSize - 1);
        var transparentBox = new StyleBoxEmpty();
        theme.SetStylebox("normal", "CheckBox", transparentBox);
        theme.SetStylebox("hover", "CheckBox", transparentBox);
        theme.SetStylebox("pressed", "CheckBox", transparentBox);
        theme.SetStylebox("hover_pressed", "CheckBox", transparentBox);
        theme.SetStylebox("focus", "CheckBox", transparentBox);

        // OptionButton (all states)
        theme.SetColor("font_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_hover_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_pressed_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_hover_pressed_color", "OptionButton", p.TextPrimary);
        theme.SetColor("font_focus_color", "OptionButton", p.TextPrimary);
        theme.SetStylebox("normal", "OptionButton", MakePanelStyle(p.UiCard, p.UiBorder, 1, 6, 7));
        theme.SetStylebox("hover", "OptionButton", MakePanelStyle(p.UiCard, p.Accent, 2, 6, 7));
        theme.SetStylebox("pressed", "OptionButton", MakePanelStyle(p.UiCard.Lightened(p.IsDark ? 0.08f : 0f), p.Accent, 2, 6, 7));
        theme.SetStylebox("focus", "OptionButton", MakePanelStyle(p.UiCard, p.Accent, 2, 6, 7));

        // PopupMenu (dropdown list for OptionButton so popups match the theme)
        theme.SetStylebox("panel", "PopupMenu", MakePanelStyle(p.UiPanel, p.UiBorder, 2, 8, 6));
        theme.SetStylebox("hover", "PopupMenu", MakePanelStyle(p.Accent, p.Accent, 0, 5, 4));
        theme.SetColor("font_color", "PopupMenu", p.TextPrimary);
        theme.SetColor("font_hover_color", "PopupMenu", hoverText);
        theme.SetColor("font_disabled_color", "PopupMenu", p.TextMuted);
        theme.SetFontSize("font_size", "PopupMenu", SmallFontSize + 1);

        // ProgressBar
        theme.SetStylebox("background", "ProgressBar", MakePanelStyle(p.UiCard, p.UiBorder, 1, 4, 1));
        theme.SetStylebox("fill", "ProgressBar", MakePanelStyle(p.Accent, p.Accent, 0, 3, 0));

        return theme;
    }
}
