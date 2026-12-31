using System;
using EagleLander.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace EagleLander.GodotUi;

/// <summary>
/// Consola lateral de telemetría inspirada en el DSKY del Apollo Guidance Computer.
/// Incluye insignias de seguridad con forma + color (✓ / ▲ / ✕), alarma 1201/1202 y botón PRO.
/// </summary>
public partial class DskyPanel : PanelContainer
{
    private GamePalette _palette = GameTheme.ApolloP31;
    private Label _headerLabel = null!;
    private Label _missionLabel = null!;
    private Label _altValue = null!;
    private Label _vspdValue = null!;
    private Label _vspdBadge = null!;
    private Label _hspdValue = null!;
    private Label _hspdBadge = null!;
    private Label _angValue = null!;
    private Label _angBadge = null!;
    private Label _thrValue = null!;
    private ProgressBar _thrBar = null!;
    private Label _fuelValue = null!;
    private ProgressBar _fuelBar = null!;
    private Label _dvValue = null!;
    private Label _windValue = null!;
    private PanelContainer _alarmBox = null!;
    private Label _alarmLabel = null!;
    private Button _proButton = null!;
    private CheckBox _infiniteFuelCheck = null!;
    private Label _controlsHint = null!;

    public Action? OnAcknowledgeAlarm { get; set; }
    public Action<bool>? OnInfiniteFuelToggled { get; set; }

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(300, 0);
        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        AddChild(scroll);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(root);

        _headerLabel = new Label
        {
            Text = "DSKY · TELEMETRÍA AGC",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _headerLabel.AddThemeFontSizeOverride("font_size", 15);
        root.AddChild(_headerLabel);

        _missionLabel = new Label
        {
            Text = "Luna · Mar de la Tranquilidad\nModo: Clásico Asistido",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _missionLabel.AddThemeFontSizeOverride("font_size", 12);
        root.AddChild(_missionLabel);

        root.AddChild(new HSeparator());

        _altValue = AddMetricRow(root, "ALT (AGL)", "000.0 m", null);
        (_vspdValue, _vspdBadge) = AddBadgedMetricRow(root, "VSPD", "+0.0 m/s");
        (_hspdValue, _hspdBadge) = AddBadgedMetricRow(root, "HSPD", "+0.0 m/s");
        (_angValue, _angBadge) = AddBadgedMetricRow(root, "ANG (≤6°)", "0.0°");

        var thrBox = new VBoxContainer();
        thrBox.AddThemeConstantOverride("separation", 3);
        var thrRow = new HBoxContainer();
        thrRow.AddChild(new Label { Text = "THR (EMPUJE)", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _thrValue = new Label { Text = "0%" };
        thrRow.AddChild(_thrValue);
        thrBox.AddChild(thrRow);
        _thrBar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new GodotVec2(0, 12) };
        thrBox.AddChild(_thrBar);
        root.AddChild(thrBox);

        var fuelBox = new VBoxContainer();
        fuelBox.AddThemeConstantOverride("separation", 3);
        var fuelRow = new HBoxContainer();
        fuelRow.AddChild(new Label { Text = "FUEL", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _fuelValue = new Label { Text = "100.0%" };
        fuelRow.AddChild(_fuelValue);
        fuelBox.AddChild(fuelRow);
        _fuelBar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new GodotVec2(0, 12) };
        fuelBox.AddChild(_fuelBar);
        _dvValue = new Label { Text = "Δv restante: 1775 m/s" };
        _dvValue.AddThemeFontSizeOverride("font_size", 12);
        fuelBox.AddChild(_dvValue);
        root.AddChild(fuelBox);

        _windValue = new Label { Text = "VIENTO: 0.0 m/s (CALMA)" };
        _windValue.AddThemeFontSizeOverride("font_size", 12);
        root.AddChild(_windValue);

        root.AddChild(new HSeparator());

        // Bloque de alarmas Apollo 1201 / 1202 + PRO
        _alarmBox = new PanelContainer();
        var alarmVbox = new VBoxContainer();
        alarmVbox.AddThemeConstantOverride("separation", 5);
        _alarmBox.AddChild(alarmVbox);

        _alarmLabel = new Label
        {
            Text = "PROG ALM: NOMINAL",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _alarmLabel.AddThemeFontSizeOverride("font_size", 13);
        alarmVbox.AddChild(_alarmLabel);

        _proButton = new Button
        {
            Text = "PRO (Enter) — Limpiar alarma",
            Disabled = true,
            CustomMinimumSize = new GodotVec2(0, 34)
        };
        _proButton.Pressed += () => OnAcknowledgeAlarm?.Invoke();
        alarmVbox.AddChild(_proButton);
        root.AddChild(_alarmBox);

        _infiniteFuelCheck = new CheckBox
        {
            Text = "Combustible infinito",
            TooltipText = "Mantiene el tanque al 100% durante el descenso"
        };
        _infiniteFuelCheck.Toggled += pressed => OnInfiniteFuelToggled?.Invoke(pressed);
        root.AddChild(_infiniteFuelCheck);

        root.AddChild(new HSeparator());

        _controlsHint = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text = "CLÁSICO:\n← Empuja → · ↑ Motor · → Empuja ←\n\nAPOLLO:\nQ/E o ←/→ Rotación RCS\nW/S o ↑/↓ Empuje 0–100%"
        };
        _controlsHint.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_controlsHint);

        ApplyPalette(_palette);
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 6, 10));
        _headerLabel.Modulate = palette.PrimaryPhosphor;
        _missionLabel.Modulate = palette.TextMuted;
        _dvValue.Modulate = palette.Accent;
        _controlsHint.Modulate = palette.TextMuted;
        _alarmBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.SurfaceElevated, palette.Border, 1, 4, 8));
        StyleBar(_thrBar, palette.FlameOuter, palette.SpaceBackground);
        StyleBar(_fuelBar, palette.PrimaryPhosphor, palette.SpaceBackground);
    }

    public void SetInfiniteFuelChecked(bool enabled)
    {
        _infiniteFuelCheck.SetPressedNoSignal(enabled);
    }

    public void UpdateTelemetry(LanderSession? session)
    {
        if (session == null)
        {
            return;
        }

        string modeText = session.ControlMode == FlightControlMode.ClasicoAsistido
            ? "Clásico Asistido"
            : "Simulación Apollo";
        _missionLabel.Text = $"{session.Body.Name} · {session.Body.SiteName}\nModo: {modeText} · g={session.Body.GravityMps2:0.00} m/s²";

        _altValue.Text = $"{session.AltitudeMeters:000.0} m";

        double absV = Math.Abs(session.VyMps);
        _vspdValue.Text = $"{session.VyMps:+0.0;-0.0;0.0} m/s";
        ApplySafetyBadge(_vspdBadge, absV, session.Body.MaxSafeVerticalSpeedMps * 0.78, session.Body.MaxSafeVerticalSpeedMps);

        double absH = Math.Abs(session.VxMps);
        _hspdValue.Text = $"{session.VxMps:+0.0;-0.0;0.0} m/s";
        ApplySafetyBadge(_hspdBadge, absH, session.Body.MaxSafeHorizontalSpeedMps * 0.78, session.Body.MaxSafeHorizontalSpeedMps);

        double absA = Math.Abs(session.AngleDeg);
        _angValue.Text = $"{session.AngleDeg:+0.0;-0.0;0.0}°";
        ApplySafetyBadge(_angBadge, absA, LanderSession.MaxSafeTiltDeg * 0.72, LanderSession.MaxSafeTiltDeg);

        int thrPct = (int)Math.Round(session.Throttle * 100.0);
        _thrValue.Text = $"{thrPct}%";
        _thrBar.Value = thrPct;

        if (session.InfiniteFuel)
        {
            _fuelValue.Text = "∞ ILIMITADO";
            _fuelBar.Value = 100.0;
            StyleBar(_fuelBar, _palette.Accent, _palette.SpaceBackground);
        }
        else
        {
            _fuelValue.Text = $"{session.FuelPercent:00.0}%";
            _fuelBar.Value = session.FuelPercent;
            Color fuelColor = session.FuelPercent > 35.0
                ? _palette.PrimaryPhosphor
                : (session.FuelPercent > 15.0 ? _palette.Warning : _palette.Critical);
            StyleBar(_fuelBar, fuelColor, _palette.SpaceBackground);
        }
        _dvValue.Text = $"Δv restante: {session.DeltaVRemaining:0} m/s · Masa: {session.CurrentMassKg:0} kg";

        if (Math.Abs(session.CurrentWindMps) < 0.02)
        {
            _windValue.Text = "VIENTO: 0.0 m/s (CALMA)";
            _windValue.Modulate = _palette.TextMuted;
        }
        else
        {
            string dir = session.CurrentWindMps >= 0 ? "→" : "←";
            _windValue.Text = $"VIENTO: {Math.Abs(session.CurrentWindMps):0.00} m/s {dir}";
            _windValue.Modulate = _palette.Warning;
        }

        if (session.ActiveAlarm != ProgramAlarm.None)
        {
            _alarmLabel.Text = $"▲ ALARMA {session.ActiveAlarmMessage}";
            _alarmLabel.Modulate = _palette.Warning;
            _alarmBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Critical.Darkened(0.68f), _palette.Warning, 2, 4, 8));
            _proButton.Disabled = false;
        }
        else
        {
            _alarmLabel.Text = "✓ PROG ALM: NOMINAL";
            _alarmLabel.Modulate = _palette.Safe;
            _alarmBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.SurfaceElevated, _palette.Border, 1, 4, 8));
            _proButton.Disabled = true;
        }

        _controlsHint.Text = session.ControlMode == FlightControlMode.ClasicoAsistido
            ? "CLÁSICO ASISTIDO:\n• ↑ Motor principal\n• ← Propulsor izq. (empuja →)\n• → Propulsor der. (empuja ←)\n• P/Esc Pausa · R Reiniciar · F1 Guía"
            : "SIMULACIÓN APOLLO:\n• W/S o ↑/↓ Empuje 0–100%\n• Q/E o ←/→ Rotación RCS\n• Contacto seguro: inclinación ≤ 6°\n• Enter (PRO) limpia alarma 1201/1202";
    }

    private void ApplySafetyBadge(Label badge, double value, double warnLimit, double critLimit)
    {
        if (value <= warnLimit)
        {
            badge.Text = "✓";
            badge.Modulate = _palette.Safe;
        }
        else if (value <= critLimit)
        {
            badge.Text = "▲";
            badge.Modulate = _palette.Warning;
        }
        else
        {
            badge.Text = "✕";
            badge.Modulate = _palette.Critical;
        }
    }

    private static Label AddMetricRow(VBoxContainer parent, string labelText, string valueText, string? badgeText)
    {
        var row = new HBoxContainer();
        var title = new Label { Text = labelText, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(title);

        var value = new Label { Text = valueText };
        value.AddThemeFontSizeOverride("font_size", 17);
        row.AddChild(value);

        if (badgeText != null)
        {
            var badge = new Label { Text = badgeText };
            row.AddChild(badge);
        }

        parent.AddChild(row);
        return value;
    }

    private static (Label Value, Label Badge) AddBadgedMetricRow(VBoxContainer parent, string labelText, string valueText)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        var title = new Label { Text = labelText, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        title.AddThemeFontSizeOverride("font_size", 12);
        row.AddChild(title);

        var value = new Label { Text = valueText };
        value.AddThemeFontSizeOverride("font_size", 16);
        row.AddChild(value);

        var badge = new Label { Text = "✓", CustomMinimumSize = new GodotVec2(20, 0), HorizontalAlignment = HorizontalAlignment.Center };
        badge.AddThemeFontSizeOverride("font_size", 16);
        row.AddChild(badge);

        parent.AddChild(row);
        return (value, badge);
    }

    private static void StyleBar(ProgressBar bar, Color fill, Color background)
    {
        bar.AddThemeStyleboxOverride("background", new StyleBoxFlat
        {
            BgColor = background,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        });
        bar.AddThemeStyleboxOverride("fill", new StyleBoxFlat
        {
            BgColor = fill,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3
        });
    }
}
