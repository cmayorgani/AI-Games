using System;
using System.Collections.Generic;
using System.Linq;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Atc.GodotUi;

public partial class ControlSidebar : PanelContainer
{
    private Label _flightHeader = null!;
    private Label _flightDetails = null!;
    private SpinBox _headingBox = null!;
    private SpinBox _altitudeBox = null!;
    private SpinBox _speedBox = null!;
    private OptionButton _fixSelector = null!;
    private OptionButton _runwaySelector = null!;
    private GridContainer _stripList = null!;
    private Button _maximizeBtn = null!;
    private bool _isMaximized;

    private readonly List<(Flight Flight, Button Button, DashedBorderOverlay Overlay)> _cardButtons = new();
    private Flight? _hoveredFlight;
    private AtcSession? _session;
    private Flight? _selected;
    private RadarPalette _palette = RadarTheme.MilitaryP31;
    private bool _reducedMotion;
    private double _stripRefreshTimer;

    public bool IsMaximized => _isMaximized;
    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            if (_reducedMotion == value)
            {
                return;
            }
            _reducedMotion = value;
            foreach (var (_, _, overlay) in _cardButtons)
            {
                overlay.SetReducedMotion(_reducedMotion);
            }
        }
    }
    public event Action<Flight?>? FlightSelected;
    public event Action<Flight, FlightCommand>? CommandRequested;
    public event Action<bool>? MaximizeToggled;
    public event Action<Flight?, Rect2>? CardHovered;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(260, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(headerRow);

        _flightHeader = new Label { Text = "SIN VUELO SELECCIONADO", SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        _flightHeader.AddThemeFontSizeOverride("font_size", 15);
        headerRow.AddChild(_flightHeader);

        _maximizeBtn = new Button { Text = "⤢ 50%", TooltipText = "Maximizar panel al 50% de la pantalla / Minimizar al tamaño por defecto" };
        _maximizeBtn.Pressed += () => SetMaximized(!_isMaximized, notify: true);
        headerRow.AddChild(_maximizeBtn);

        _flightDetails = new Label
        {
            Text = "Haz clic en un blanco o en una tira EFS.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _flightDetails.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_flightDetails);

        vbox.AddChild(new HSeparator());

        // Controles de rumbo
        var hdgRow = new HBoxContainer();
        hdgRow.AddChild(new Label { Text = "HDG", CustomMinimumSize = new GodotVec2(38, 0) });
        _headingBox = new SpinBox { MinValue = 0, MaxValue = 359, Step = 5, Value = 90, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        hdgRow.AddChild(_headingBox);
        var hdgLeft = new Button { Text = "-15" };
        hdgLeft.Pressed += () => SendHeadingDelta(-15);
        hdgRow.AddChild(hdgLeft);
        var hdgRight = new Button { Text = "+15" };
        hdgRight.Pressed += () => SendHeadingDelta(15);
        hdgRow.AddChild(hdgRight);
        var hdgApply = new Button { Text = "OK" };
        hdgApply.Pressed += () => EmitCommand(new HeadingCommand(_headingBox.Value));
        hdgRow.AddChild(hdgApply);
        vbox.AddChild(hdgRow);

        // Controles de altitud
        var altRow = new HBoxContainer();
        altRow.AddChild(new Label { Text = "ALT", CustomMinimumSize = new GodotVec2(38, 0) });
        _altitudeBox = new SpinBox { MinValue = 1000, MaxValue = 40000, Step = 1000, Value = 10000, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        altRow.AddChild(_altitudeBox);
        var altApply = new Button { Text = "OK" };
        altApply.Pressed += () => EmitCommand(new AltitudeCommand(_altitudeBox.Value));
        altRow.AddChild(altApply);
        vbox.AddChild(altRow);

        // Controles de velocidad
        var spdRow = new HBoxContainer();
        spdRow.AddChild(new Label { Text = "SPD", CustomMinimumSize = new GodotVec2(38, 0) });
        _speedBox = new SpinBox { MinValue = 80, MaxValue = 450, Step = 10, Value = 220, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        spdRow.AddChild(_speedBox);
        var spdApply = new Button { Text = "OK" };
        spdApply.Pressed += () => EmitCommand(new SpeedCommand(_speedBox.Value));
        spdRow.AddChild(spdApply);
        vbox.AddChild(spdRow);

        // Directo a FIX / Espera
        var fixRow = new HBoxContainer();
        _fixSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fixRow.AddChild(_fixSelector);
        var dctBtn = new Button { Text = "DCT" };
        dctBtn.Pressed += SendDirectToFix;
        fixRow.AddChild(dctBtn);
        var holdBtn = new Button { Text = "HOLD" };
        holdBtn.Pressed += SendHoldAtFix;
        fixRow.AddChild(holdBtn);
        vbox.AddChild(fixRow);

        // Pista / APP / DESPEGAR
        var rwyRow = new HBoxContainer();
        _runwaySelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        rwyRow.AddChild(_runwaySelector);
        var appBtn = new Button { Text = "APP" };
        appBtn.Pressed += SendClearApproach;
        rwyRow.AddChild(appBtn);
        var depBtn = new Button { Text = "DESP" };
        depBtn.Pressed += SendTakeoff;
        rwyRow.AddChild(depBtn);
        vbox.AddChild(rwyRow);

        // Acciones tácticas
        var tacticalRow = new HBoxContainer();
        var gaBtn = new Button { Text = "G/A", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        gaBtn.Pressed += SendGoAround;
        tacticalRow.AddChild(gaBtn);
        var identBtn = new Button { Text = "IDENT", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        identBtn.Pressed += () => EmitCommand(new IdentCommand());
        tacticalRow.AddChild(identBtn);
        var cancelBtn = new Button { Text = "CANCEL", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        cancelBtn.Pressed += () => EmitCommand(new CancelPendingCommand());
        tacticalRow.AddChild(cancelBtn);
        vbox.AddChild(tacticalRow);

        vbox.AddChild(new HSeparator());

        var stripsTitle = new Label { Text = "TARJETAS DE VUELO  ·  Azul: Entrante · Blanco: Saliente" };
        stripsTitle.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(stripsTitle);

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        scroll.MouseExited += () =>
        {
            _hoveredFlight = null;
            CardHovered?.Invoke(null, default);
        };
        _stripList = new GridContainer
        {
            Columns = 1,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _stripList.AddThemeConstantOverride("h_separation", 6);
        _stripList.AddThemeConstantOverride("v_separation", 4);
        scroll.AddChild(_stripList);
        vbox.AddChild(scroll);
    }

    public void SetMaximized(bool maximized, bool notify = false)
    {
        _isMaximized = maximized;
        _maximizeBtn.Text = maximized ? "⤡ Normal" : "⤢ 50%";
        _stripList.Columns = maximized ? 2 : 1;
        if (notify)
        {
            MaximizeToggled?.Invoke(maximized);
        }
    }

    public void BindSession(AtcSession session, Flight? selected)
    {
        _session = session;
        _selected = selected;

        _fixSelector.Clear();
        foreach (var fix in session.Airport.Fixes)
        {
            _fixSelector.AddItem(fix.Id);
        }

        _runwaySelector.Clear();
        foreach (var rwy in session.Airport.Runways)
        {
            _runwaySelector.AddItem(rwy.Id);
        }

        RefreshRunwaySelectorLabels();
        SyncControlsFromSelected();
        RebuildStrips();
    }

    public void SetSelected(Flight? flight)
    {
        _selected = flight;
        SyncControlsFromSelected();
        RebuildStrips();
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        RebuildStrips();
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        UpdateDetailsLabel();
        _stripRefreshTimer += delta;
        if (_stripRefreshTimer >= 0.45)
        {
            _stripRefreshTimer = 0;
            RefreshRunwaySelectorLabels();
            RebuildStrips();
        }
    }

    private void SyncControlsFromSelected()
    {
        if (_selected == null)
        {
            return;
        }

        _headingBox.Value = Math.Round(_selected.TargetHeadingDegrees);
        _altitudeBox.Value = Math.Clamp(Math.Round(_selected.TargetAltitudeFeet / 1000.0) * 1000.0, 1000, 40000);
        _speedBox.Value = Math.Clamp(Math.Round(_selected.TargetSpeedKnots / 10.0) * 10.0, 80, 450);

        if (_session != null && !string.IsNullOrEmpty(_selected.AssignedRunwayId))
        {
            for (int i = 0; i < _runwaySelector.ItemCount; i++)
            {
                if (_runwaySelector.GetItemText(i) == _selected.AssignedRunwayId)
                {
                    _runwaySelector.Select(i);
                    break;
                }
            }
        }
    }

    private void UpdateDetailsLabel()
    {
        if (_selected == null)
        {
            _flightHeader.Text = "SIN VUELO SELECCIONADO";
            _flightDetails.Text = "Haz clic en un blanco o en una tira EFS.";
            return;
        }

        string badge = _selected.Transponder.BadgeText is { } b ? $"  [{b}]" : "";
        _flightHeader.Text = $"{_selected.Callsign} · {_selected.Performance.DisplayModel} ({_selected.Performance.TypeCode}){badge}";
        string altLine = _selected.Transponder.PsrOnly
            ? "ALT: DESCONOCIDA (SIN MODO C)"
            : $"ALT: {_selected.AltitudeFeet:0} ft → {_selected.TargetAltitudeFeet:0} ft ({_selected.VerticalSpeedFpm:+0;-0;0} fpm)";
        string fuelTxt = _selected.Role == FlightRole.Arrival ? $"  ·  Fuel {_selected.FuelMinutesRemaining:0} min" : "";
        string pend = _selected.PendingCommand != null ? $"\nPENDIENTE: {_selected.PendingCommand.GetType().Name} ({_selected.PendingCommandDelayRemaining:0.0}s)" : "";

        _flightDetails.Text =
            $"{_selected.State}  ·  {_selected.NavMode}  ·  SQWK {_selected.Transponder.Code}\n" +
            $"HDG: {_selected.HeadingDegrees:000}° → {_selected.TargetHeadingDegrees:000}°  ·  IAS {_selected.SpeedKnots:0} kt (TAS {_selected.CurrentTrueAirspeedKnots:0})\n" +
            $"{altLine}\n" +
            $"RWY: {_selected.AssignedRunwayId ?? "---"}  ·  PROC: {_selected.AssignedProcedureId ?? "---"}{fuelTxt}{pend}";
    }

    private void RefreshRunwaySelectorLabels()
    {
        if (_session == null)
        {
            return;
        }

        for (int i = 0; i < _runwaySelector.ItemCount && i < _session.Airport.Runways.Count; i++)
        {
            var id = _session.Airport.Runways[i].Id;
            bool arrOpen = _session.IsRunwayUnlockedForArrival(id);
            bool depOpen = _session.IsRunwayUnlockedForDeparture(id);
            string tag = (arrOpen, depOpen) switch
            {
                (true, true) => "[ARR/DEP]",
                (true, false) => "[ARR]",
                (false, true) => "[DEP]",
                _ => "[CERRADA]"
            };
            _runwaySelector.SetItemText(i, $"{id} {tag}");
        }
    }

    private string SelectedRunwayId()
    {
        if (_session == null || _runwaySelector.Selected < 0 || _runwaySelector.Selected >= _session.Airport.Runways.Count)
        {
            return "";
        }
        return _session.Airport.Runways[_runwaySelector.Selected].Id;
    }

    private void RebuildStrips()
    {
        if (_session == null)
        {
            ClearCardButtons();
            return;
        }

        var active = _session.Flights
            .Where(f => f.IsActive)
            .OrderByDescending(f => f.InEmergency)
            .ThenBy(f => f.Role == FlightRole.Arrival ? 0 : f.Role == FlightRole.Departure ? 1 : 2)
            .ThenBy(f => f.Callsign, StringComparer.Ordinal)
            .ToArray();

        // Actualizar botones in-place si el orden de vuelos no cambió (evita parpadeo del popup hover)
        bool sameList = _cardButtons.Count == active.Length;
        if (sameList)
        {
            for (int i = 0; i < active.Length; i++)
            {
                if (!ReferenceEquals(_cardButtons[i].Flight, active[i]))
                {
                    sameList = false;
                    break;
                }
            }
        }

        if (!sameList)
        {
            ClearCardButtons();
            for (int i = 0; i < active.Length; i++)
            {
                var flight = active[i];
                var btn = new Button
                {
                    Alignment = HorizontalAlignment.Left,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    CustomMinimumSize = new GodotVec2(0, 50)
                };
                btn.AddThemeFontSizeOverride("font_size", 12);
                btn.Pressed += () =>
                {
                    _selected = flight;
                    SyncControlsFromSelected();
                    FlightSelected?.Invoke(flight);
                    RebuildStrips();
                };
                btn.MouseEntered += () =>
                {
                    _hoveredFlight = flight;
                    CardHovered?.Invoke(flight, btn.GetGlobalRect());
                };
                btn.MouseExited += () =>
                {
                    if (ReferenceEquals(_hoveredFlight, flight))
                    {
                        _hoveredFlight = null;
                        CardHovered?.Invoke(null, default);
                    }
                };
                var overlay = new DashedBorderOverlay();
                btn.AddChild(overlay);
                _stripList.AddChild(btn);
                _cardButtons.Add((flight, btn, overlay));
            }
        }

        for (int i = 0; i < active.Length; i++)
        {
            StyleCardButton(_cardButtons[i].Button, _cardButtons[i].Overlay, active[i], i);
        }
    }

    private void ClearCardButtons()
    {
        foreach (var (_, btn, _) in _cardButtons)
        {
            btn.QueueFree();
        }
        _cardButtons.Clear();
        if (_hoveredFlight != null)
        {
            _hoveredFlight = null;
            CardHovered?.Invoke(null, default);
        }
    }

    private void StyleCardButton(Button btn, DashedBorderOverlay overlay, Flight flight, int index)
    {
        bool selected = ReferenceEquals(flight, _selected);
        bool isArrival = flight.Role == FlightRole.Arrival;
        bool isDeparture = flight.Role == FlightRole.Departure;

        string roleTag = flight.State == FlightState.EnTierraListo
            ? "SALIENTE · LISTO"
            : isArrival
                ? "ENTRANTE"
                : isDeparture
                    ? "SALIENTE"
                    : flight.Role switch
                    {
                        FlightRole.VfrTraffic => "VFR",
                        FlightRole.MilitaryTransit => "MIL",
                        FlightRole.UasIntruder => "UAS",
                        _ => "PSR"
                    };
        string badge = flight.Transponder.BadgeText ?? roleTag;
        string alt = flight.Transponder.PsrOnly ? "???" : $"FL{flight.AltitudeFeet / 100:000}";
        string num = index < 9 ? $"{index + 1}. " : "";
        string rwy = string.IsNullOrEmpty(flight.AssignedRunwayId) ? "" : $" · RWY {flight.AssignedRunwayId}";

        // Tarjetas apiladas: BLANCAS para salientes, AZULES para entrantes
        Color cardBg;
        Color textColor;
        Color borderColor;
        if (isDeparture)
        {
            cardBg = selected ? new Color("#E0F2FE") : new Color("#F8FAFC");
            textColor = new Color("#0F172A");
            borderColor = flight.InEmergency ? _palette.Critical : selected ? new Color("#0284C7") : new Color("#CBD5E1");
        }
        else if (isArrival)
        {
            cardBg = selected ? new Color("#2563EB") : new Color("#1D4ED8");
            textColor = new Color("#FFFFFF");
            borderColor = flight.InEmergency ? _palette.Critical : selected ? new Color("#22D3EE") : new Color("#60A5FA");
        }
        else
        {
            cardBg = selected ? _palette.SurfaceElevated.Lightened(0.10f) : _palette.SurfaceElevated;
            textColor = _palette.TextPrimary;
            borderColor = flight.InEmergency ? _palette.Critical : selected ? _palette.Selected : _palette.Warning;
        }

        btn.Text = $"{num}{flight.Callsign} · {flight.Performance.DisplayModel} ({flight.Performance.TypeCode})\n{alt} · {flight.SpeedKnots:000}kt{rwy}  [{badge}]  SQWK {flight.Transponder.Code}";
        btn.AddThemeColorOverride("font_color", textColor);
        btn.AddThemeColorOverride("font_hover_color", textColor);
        btn.AddThemeColorOverride("font_focus_color", textColor);
        btn.AddThemeColorOverride("font_pressed_color", textColor);

        int bw = flight.InEmergency && !selected ? 3 : 1;
        btn.AddThemeStyleboxOverride("normal", RadarTheme.MakeBox(cardBg, selected ? cardBg : borderColor, bw, 5, 7));
        btn.AddThemeStyleboxOverride("hover", RadarTheme.MakeBox(isDeparture ? new Color("#FFFFFF") : cardBg.Lightened(0.08f), selected ? cardBg : borderColor, selected ? 1 : 2, 5, 7));
        btn.AddThemeStyleboxOverride("focus", RadarTheme.MakeBox(cardBg, selected ? cardBg : _palette.Selected, selected ? 1 : 3, 5, 7));
        btn.AddThemeStyleboxOverride("pressed", RadarTheme.MakeBox(isDeparture ? new Color("#BAE6FD") : cardBg.Darkened(0.10f), selected ? cardBg : borderColor, selected ? 1 : 3, 5, 7));

        overlay.Visible = selected;
        if (selected)
        {
            overlay.Configure(borderColor, _reducedMotion);
        }
    }

    private sealed partial class DashedBorderOverlay : Control
    {
        private const float DashLength = 10f;
        private const float GapLength = 6f;
        private const float StrokeWidth = 3.0f;
        private const float SpeedPxPerSec = 28f;
        private const float Inset = 1.5f;

        private Color _color = new("#22D3EE");
        private bool _reducedMotion;
        private float _phase;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            FocusMode = FocusModeEnum.None;
            SetAnchorsPreset(LayoutPreset.FullRect);
            Visible = false;
        }

        public void Configure(Color color, bool reducedMotion)
        {
            bool changed = _color != color || _reducedMotion != reducedMotion;
            _color = color;
            _reducedMotion = reducedMotion;
            if (changed)
            {
                QueueRedraw();
            }
        }

        public void SetReducedMotion(bool reducedMotion)
        {
            if (_reducedMotion == reducedMotion)
            {
                return;
            }
            _reducedMotion = reducedMotion;
            QueueRedraw();
        }

        public override void _Process(double delta)
        {
            if (!Visible || _reducedMotion || !IsVisibleInTree())
            {
                return;
            }

            float period = DashLength + GapLength;
            _phase = (_phase + (float)delta * SpeedPxPerSec) % period;
            QueueRedraw();
        }

        public override void _Draw()
        {
            float w = Size.X - Inset * 2f;
            float h = Size.Y - Inset * 2f;
            if (w <= 4f || h <= 4f)
            {
                return;
            }

            float perimeter = 2f * (w + h);
            float period = DashLength + GapLength;
            float offset = _reducedMotion ? 0f : _phase;
            float[] corners = { w, w + h, 2f * w + h, perimeter };

            for (float s = offset - period; s < perimeter; s += period)
            {
                float segStart = MathF.Max(0f, s);
                float segEnd = MathF.Min(perimeter, s + DashLength);
                if (segEnd <= segStart)
                {
                    continue;
                }

                float cur = segStart;
                for (int c = 0; c < corners.Length && cur < segEnd; c++)
                {
                    float next = MathF.Min(segEnd, corners[c]);
                    if (next > cur)
                    {
                        DrawLine(
                            PointAtPerimeter(cur, w, h),
                            PointAtPerimeter(next, w, h),
                            _color,
                            StrokeWidth,
                            antialiased: true);
                        cur = next;
                    }
                }
            }
        }

        private static GodotVec2 PointAtPerimeter(float d, float w, float h)
        {
            if (d <= w)
            {
                return new GodotVec2(Inset + d, Inset);
            }
            d -= w;
            if (d <= h)
            {
                return new GodotVec2(Inset + w, Inset + d);
            }
            d -= h;
            if (d <= w)
            {
                return new GodotVec2(Inset + w - d, Inset + h);
            }
            d -= w;
            return new GodotVec2(Inset, Inset + MathF.Max(0f, h - d));
        }
    }

    private void SendHeadingDelta(double delta)
    {
        if (_selected == null)
        {
            return;
        }
        double next = Atc.Simulation.Vector2.NormalizeDegrees(_selected.TargetHeadingDegrees + delta);
        _headingBox.Value = Math.Round(next);
        EmitCommand(new HeadingCommand(next));
    }

    private void SendDirectToFix()
    {
        if (_session == null || _selected == null || _fixSelector.ItemCount == 0)
        {
            return;
        }
        var fix = _session.Airport.FindFix(_fixSelector.GetItemText(_fixSelector.Selected));
        if (fix != null)
        {
            EmitCommand(new DirectToFixCommand(fix.Id, _session.Projection.ToLocalNm(fix.Coordinate)));
        }
    }

    private void SendHoldAtFix()
    {
        if (_session == null || _selected == null || _fixSelector.ItemCount == 0)
        {
            return;
        }
        var fix = _session.Airport.FindFix(_fixSelector.GetItemText(_fixSelector.Selected));
        if (fix != null)
        {
            EmitCommand(new HoldAtFixCommand(fix.Id, _session.Projection.ToLocalNm(fix.Coordinate), _selected.HeadingDegrees));
        }
    }

    private void SendClearApproach()
    {
        if (_session == null || _selected == null || _runwaySelector.ItemCount == 0)
        {
            return;
        }
        var rwy = _session.Airport.FindRunway(SelectedRunwayId());
        if (rwy != null)
        {
            EmitCommand(new ClearApproachCommand(
                rwy.Id,
                _session.Projection.ToLocalNm(rwy.ThresholdCoordinate),
                rwy.HeadingMag,
                rwy.TdzeFeet));
        }
    }

    private void SendTakeoff()
    {
        if (_session == null || _selected == null || _runwaySelector.ItemCount == 0)
        {
            return;
        }
        var rwy = _session.Airport.FindRunway(SelectedRunwayId());
        if (rwy != null)
        {
            var sid = _session.Airport.FindProcedure(_selected.AssignedProcedureId) ?? _session.Airport.Sids.FirstOrDefault();
            EmitCommand(new TakeoffCommand(rwy.Id, rwy.HeadingMag, _session.Airport.ElevationFeet + 7000, sid));
        }
    }

    private void SendGoAround()
    {
        if (_session == null || _selected == null)
        {
            return;
        }
        var rwy = _session.Airport.FindRunway(_selected.AssignedRunwayId);
        double hdg = rwy?.Ils?.MissedHeadingMag ?? _selected.HeadingDegrees;
        double alt = rwy?.Ils?.MissedAltitudeFeet ?? (_session.Airport.ElevationFeet + 4000);
        EmitCommand(new GoAroundCommand(hdg, alt));
    }

    private void EmitCommand(FlightCommand command)
    {
        if (_selected != null)
        {
            CommandRequested?.Invoke(_selected, command);
        }
    }
}
