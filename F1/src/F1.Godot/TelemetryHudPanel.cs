using System;
using System.Collections.Generic;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Panel derecho de telemetría: velocidad km/h, marcha, LEDs RPM lineales,
/// barra ERS + selector de mapa, badge DRS, diagrama 4 ruedas (FL/FR/RL/RR),
/// barra delta, botón BOX (B) + compuestos 1-5 y radio del ingeniero en español.
/// </summary>
public partial class TelemetryHudPanel : PanelContainer
{
    private F1Session? _session;
    private F1Palette _palette = GameTheme.BroadcastTv;

    private Label _speedLabel = null!;
    private Label _gearLabel = null!;
    private Label _rpmLabel = null!;
    private ColorRect[] _rpmLeds = Array.Empty<ColorRect>();
    private ProgressBar _ersBar = null!;
    private Label _ersLabel = null!;
    private Button _ersModeBtn = null!;
    private Label _drsBadge = null!;
    private Label _deltaLabel = null!;
    private ProgressBar _deltaBar = null!;
    private Label _fuelLapLabel = null!;
    private Label _weatherStatusLabel = null!;
    private Label _pitStatusLabel = null!;
    private Label _tireSummaryLabel = null!;
    private Label _damageLabel = null!;
    private ProgressBar _damageBar = null!;
    private Label _wheelFL = null!;
    private Label _wheelFR = null!;
    private Label _wheelRL = null!;
    private Label _wheelRR = null!;
    private Button _boxBtn = null!;
    private readonly Button[] _compoundBtns = new Button[5];
    private RichTextLabel _radioLog = null!;
    private int _lastRadioCount = -1;

    public event Action? BoxRequested;
    public event Action<TireCompound>? PitCompoundSelected;
    public event Action? ErsModeCycleRequested;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(276, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(scroll);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(root);

        // Velocidad y marcha
        var topRow = new HBoxContainer();
        topRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(topRow);

        var speedBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _speedLabel = new Label { Text = "000 km/h" };
        _speedLabel.AddThemeFontSizeOverride("font_size", 24);
        _rpmLabel = new Label { Text = "4200 RPM" };
        _rpmLabel.AddThemeFontSizeOverride("font_size", 11);
        speedBox.AddChild(_speedLabel);
        speedBox.AddChild(_rpmLabel);
        topRow.AddChild(speedBox);

        _gearLabel = new Label
        {
            Text = "M1",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new GodotVec2(52, 48)
        };
        _gearLabel.AddThemeFontSizeOverride("font_size", 22);
        topRow.AddChild(_gearLabel);

        // Tira lineal de LEDs RPM (12 LEDs)
        var ledRow = new HBoxContainer();
        ledRow.AddThemeConstantOverride("separation", 3);
        _rpmLeds = new ColorRect[12];
        for (int i = 0; i < _rpmLeds.Length; i++)
        {
            var led = new ColorRect
            {
                CustomMinimumSize = new GodotVec2(0, 8),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Color = new Color("#1F2937")
            };
            _rpmLeds[i] = led;
            ledRow.AddChild(led);
        }
        root.AddChild(ledRow);

        // DRS & Delta
        var statusRow = new HBoxContainer();
        statusRow.AddThemeConstantOverride("separation", 6);
        root.AddChild(statusRow);

        _drsBadge = new Label
        {
            Text = "DRS OFF",
            HorizontalAlignment = HorizontalAlignment.Center,
            CustomMinimumSize = new GodotVec2(88, 26)
        };
        _drsBadge.AddThemeFontSizeOverride("font_size", 12);
        statusRow.AddChild(_drsBadge);

        _deltaLabel = new Label
        {
            Text = "Δ --.---s",
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _deltaLabel.AddThemeFontSizeOverride("font_size", 12);
        statusRow.AddChild(_deltaLabel);

        _deltaBar = new ProgressBar
        {
            MinValue = -2.0,
            MaxValue = 2.0,
            Value = 0.0,
            ShowPercentage = false,
            CustomMinimumSize = new GodotVec2(0, 7)
        };
        root.AddChild(_deltaBar);

        root.AddChild(new HSeparator());

        // ERS
        var ersHeader = new HBoxContainer();
        _ersLabel = new Label { Text = "ERS: 85%", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _ersLabel.AddThemeFontSizeOverride("font_size", 12);
        _ersModeBtn = new Button { Text = "BALANCED (Q)", FocusMode = FocusModeEnum.None };
        _ersModeBtn.AddThemeFontSizeOverride("font_size", 11);
        _ersModeBtn.Pressed += () => ErsModeCycleRequested?.Invoke();
        ersHeader.AddChild(_ersLabel);
        ersHeader.AddChild(_ersModeBtn);
        root.AddChild(ersHeader);

        _ersBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 85,
            ShowPercentage = false,
            CustomMinimumSize = new GodotVec2(0, 11)
        };
        root.AddChild(_ersBar);

        _fuelLapLabel = new Label
        {
            Text = "V1/5 · Comb: 30.0 kg · V. Act: --:--.---",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _fuelLapLabel.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_fuelLapLabel);

        var envRow = new HBoxContainer();
        envRow.AddThemeConstantOverride("separation", 6);
        _weatherStatusLabel = new Label
        {
            Text = "Clima: Seco",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _weatherStatusLabel.AddThemeFontSizeOverride("font_size", 11);
        _pitStatusLabel = new Label
        {
            Text = "EN PISTA",
            HorizontalAlignment = HorizontalAlignment.Right,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _pitStatusLabel.AddThemeFontSizeOverride("font_size", 11);
        envRow.AddChild(_weatherStatusLabel);
        envRow.AddChild(_pitStatusLabel);
        root.AddChild(envRow);

        _damageLabel = new Label
        {
            Text = "Integridad: 100% (Alerón 100% · Chasis 100%)",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _damageLabel.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_damageLabel);

        _damageBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 100,
            ShowPercentage = false,
            CustomMinimumSize = new GodotVec2(0, 8)
        };
        root.AddChild(_damageBar);

        root.AddChild(new HSeparator());

        // Diagrama 4 neumáticos
        var tireTitle = new Label
        {
            Text = "NEUMÁTICOS (FL / FR / RL / RR)",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        tireTitle.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(tireTitle);

        _tireSummaryLabel = new Label
        {
            Text = "Compuesto: Blando (S) · Desgaste: 0%",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _tireSummaryLabel.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_tireSummaryLabel);

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 6);
        grid.AddThemeConstantOverride("v_separation", 4);
        _wheelFL = MakeWheelLabel("FL 100% 82°C");
        _wheelFR = MakeWheelLabel("FR 100% 82°C");
        _wheelRL = MakeWheelLabel("RL 100% 82°C");
        _wheelRR = MakeWheelLabel("RR 100% 82°C");
        grid.AddChild(_wheelFL);
        grid.AddChild(_wheelFR);
        grid.AddChild(_wheelRL);
        grid.AddChild(_wheelRR);
        root.AddChild(grid);

        root.AddChild(new HSeparator());

        // Estrategia de parada BOX y compuestos 1-5
        _boxBtn = new Button { Text = "BOX (B) — Pedir parada", FocusMode = FocusModeEnum.None };
        _boxBtn.Pressed += () => BoxRequested?.Invoke();
        root.AddChild(_boxBtn);

        var compRow = new HBoxContainer();
        compRow.AddThemeConstantOverride("separation", 3);
        var specs = TireCatalog.All;
        for (int i = 0; i < specs.Count; i++)
        {
            var spec = specs[i];
            var btn = new Button
            {
                Text = $"{i + 1}:{spec.Code}",
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                TooltipText = $"Siguiente compuesto: {spec.DisplayName}",
                FocusMode = FocusModeEnum.None
            };
            btn.AddThemeFontSizeOverride("font_size", 11);
            var captured = spec.Compound;
            btn.Pressed += () => PitCompoundSelected?.Invoke(captured);
            _compoundBtns[i] = btn;
            compRow.AddChild(btn);
        }
        root.AddChild(compRow);

        root.AddChild(new HSeparator());

        // Radio del ingeniero
        var radioTitle = new Label { Text = "RADIO DEL INGENIERO" };
        radioTitle.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(radioTitle);

        _radioLog = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            CustomMinimumSize = new GodotVec2(0, 150),
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        _radioLog.AddThemeFontSizeOverride("normal_font_size", 11);
        root.AddChild(_radioLog);

        ApplyPalette(_palette);
    }

    private static Label MakeWheelLabel(string text)
    {
        var l = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(0, 26)
        };
        l.AddThemeFontSizeOverride("font_size", 11);
        return l;
    }

    public void AttachSession(F1Session? session)
    {
        _session = session;
        _lastRadioCount = -1;
        Refresh();
    }

    public void ApplyPalette(F1Palette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        _rpmLabel?.AddThemeColorOverride("font_color", palette.TextMuted);
        _fuelLapLabel?.AddThemeColorOverride("font_color", palette.TextMuted);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;
        Refresh();
    }

    public void Refresh()
    {
        if (_session == null) return;
        var car = _session.PlayerCar;

        _speedLabel.Text = $"{car.SpeedKmh:000} km/h";
        _gearLabel.Text = $"M{car.Gear}";
        _rpmLabel.Text = $"{car.Rpm:0} RPM · Deriva {car.SlipAngleDeg:0.0}°";

        // Actualizar LEDs RPM (4000..12500)
        float rpmNorm = Mathf.Clamp((float)((car.Rpm - 7500.0) / 5000.0), 0f, 1f);
        int litCount = (int)MathF.Round(rpmNorm * _rpmLeds.Length);
        for (int i = 0; i < _rpmLeds.Length; i++)
        {
            if (i < litCount)
            {
                _rpmLeds[i].Color = i < 4 ? _palette.DrsGreen : (i < 8 ? _palette.Warning : _palette.Critical);
            }
            else
            {
                _rpmLeds[i].Color = _palette.Background.Lightened(0.08f);
            }
        }

        // DRS badge + rebufo
        if (car.DrsActive)
        {
            _drsBadge.Text = car.SlipstreamActive ? "DRS + REBUFO" : "DRS ACTIVO";
            _drsBadge.AddThemeColorOverride("font_color", _palette.DrsGreen);
        }
        else if (car.SlipstreamActive)
        {
            _drsBadge.Text = "REBUFO ACTIVO";
            _drsBadge.AddThemeColorOverride("font_color", _palette.SecondaryAccent);
        }
        else if (car.DrsAvailable)
        {
            _drsBadge.Text = "DRS LISTO (F)";
            _drsBadge.AddThemeColorOverride("font_color", _palette.Warning);
        }
        else
        {
            _drsBadge.Text = "DRS OFF";
            _drsBadge.AddThemeColorOverride("font_color", _palette.TextMuted);
        }

        // Delta vs mejor vuelta propia
        if (car.BestLapTime > 0.0 && car.CurrentLapTime > 1.0)
        {
            double expected = car.BestLapTime * Math.Clamp(car.NormalizedT, 0.0, 1.0);
            double delta = car.CurrentLapTime - expected;
            _deltaLabel.Text = $"Δ {delta:+0.000;-0.000;0.000}s";
            _deltaLabel.AddThemeColorOverride("font_color", delta <= 0 ? _palette.DrsGreen : _palette.Critical);
            _deltaBar.Value = Math.Clamp(-delta, -2.0, 2.0);
        }
        else
        {
            _deltaLabel.Text = "Δ --.---s";
            _deltaLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
            _deltaBar.Value = 0.0;
        }

        // ERS
        _ersBar.Value = car.ErsCharge;
        _ersLabel.Text = $"ERS: {car.ErsCharge:0}%";
        _ersModeBtn.Text = $"{car.ErsMode.ToString().ToUpperInvariant()} (Q)";

        _fuelLapLabel.Text = $"V{car.Lap}/{_session.TotalLaps} · Comb: {car.FuelKg:0.0} kg · {F1Session.FormatLapTime(car.CurrentLapTime)}";

        bool isRain = _session.WeatherCondition == WeatherCondition.Rain;
        _weatherStatusLabel.Text = isRain ? "Clima: Lluvia" : "Clima: Seco";
        _weatherStatusLabel.AddThemeColorOverride("font_color", isRain ? _palette.SecondaryAccent : _palette.TextMuted);

        if (car.PitStopTimer > 0.0)
        {
            _pitStatusLabel.Text = $"BOXES ({car.PitStopTimer:0.0}s)";
            _pitStatusLabel.AddThemeColorOverride("font_color", _palette.Critical);
        }
        else if (car.InPitLane)
        {
            _pitStatusLabel.Text = "BOXES (80 km/h)";
            _pitStatusLabel.AddThemeColorOverride("font_color", _palette.Warning);
        }
        else if (car.PitRequested)
        {
            _pitStatusLabel.Text = "BOXES PEDIDO";
            _pitStatusLabel.AddThemeColorOverride("font_color", _palette.Warning);
        }
        else
        {
            _pitStatusLabel.Text = car.PitStopsCompleted > 0 ? $"EN PISTA ({car.PitStopsCompleted}P)" : "EN PISTA";
            _pitStatusLabel.AddThemeColorOverride("font_color", _palette.DrsGreen);
        }

        var activeSpec = TireCatalog.Get(car.TireCompound);
        int wearPct = (int)Math.Round(car.TireWear * 100.0);
        int wingPct = (int)Math.Round(car.FrontWingHealth * 100.0);
        int bodyPct = (int)Math.Round((1.0 - Math.Clamp(car.BodyDamage, 0.0, 1.0)) * 100.0);
        int integrityPct = Math.Min(wingPct, bodyPct);
        _damageLabel.Text = $"Integridad: {integrityPct}% (Alerón {wingPct}% · Chasis {bodyPct}%)";
        _damageLabel.AddThemeColorOverride("font_color", integrityPct < 60 ? _palette.Critical : (integrityPct < 88 ? _palette.Warning : _palette.DrsGreen));
        _damageBar.Value = integrityPct;
        string wingTag = wingPct < 100 ? $" · Alerón {wingPct}%" : "";
        _tireSummaryLabel.Text = $"{activeSpec.DisplayName} · Desg: {wearPct}%{wingTag}";
        _tireSummaryLabel.AddThemeColorOverride("font_color", wingPct < 70 ? _palette.Critical : GameTheme.CompoundColor(car.TireCompound));

        // 4 ruedas
        UpdateWheel(_wheelFL, "FL", car.FL);
        UpdateWheel(_wheelFR, "FR", car.FR);
        UpdateWheel(_wheelRL, "RL", car.RL);
        UpdateWheel(_wheelRR, "RR", car.RR);

        // Botón BOX y compuestos
        _boxBtn.Text = car.PitStopTimer > 0.0
            ? $"BOXES — Cambiando ({car.PitStopTimer:0.0}s)"
            : (car.InPitLane
                ? "BOXES — Pit Lane (80 km/h)"
                : (car.PitRequested ? "BOXES ACTIVO (B) — Cancelar" : "BOXES (B) — Pedir parada"));

        var specs = TireCatalog.All;
        for (int i = 0; i < specs.Count; i++)
        {
            bool selected = car.PitCompound == specs[i].Compound;
            var col = GameTheme.CompoundColor(specs[i].Compound);
            _compoundBtns[i].AddThemeStyleboxOverride(
                "normal",
                GameTheme.MakeBox(selected ? col.Darkened(0.55f) : _palette.Background, selected ? col : _palette.Border, selected ? 2 : 1, 3, 3));
        }

        // Radio log incremental
        if (_session.RadioLog.Count != _lastRadioCount)
        {
            _lastRadioCount = _session.RadioLog.Count;
            _radioLog.Clear();
            foreach (var msg in _session.RadioLog)
            {
                string color = msg.Severity == "WARN" ? "#FACC15" : "#94A3B8";
                string time = F1Session.FormatLapTime(msg.TimestampSec);
                _radioLog.AppendText($"[color={color}][{time}] {msg.Sender}:[/color] {msg.Text}\n");
            }
        }
    }

    private void UpdateWheel(Label label, string corner, WheelState wheel)
    {
        double life = wheel.LifePercent;
        label.Text = $"{corner} {life:0}% · {wheel.TempC:0}°C";
        var col = life > 55 ? _palette.DrsGreen : (life > 28 ? _palette.Warning : _palette.Critical);
        label.AddThemeColorOverride("font_color", col);
    }
}
