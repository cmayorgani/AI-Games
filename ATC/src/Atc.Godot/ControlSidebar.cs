using System;
using System.Collections.Generic;
using System.Linq;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Atc.GodotUi;

public partial class ControlSidebar : PanelContainer
{
    private VBoxContainer _vbox = null!;
    private Label _flightHeader = null!;
    private Label _flightDetails = null!;
    private Label _commandPromptLabel = null!;
    private LineEdit _commandInput = null!;
    private Button _sendCommandBtn = null!;
    private Label _commandFeedback = null!;
    private Label _commandHintLabel = null!;
    private ScrollContainer _cardsScroll = null!;
    private GridContainer _stripList = null!;
    private Label _amanLabel = null!;
    private Label _periodPill = null!;
    private Button _maydayBtn = null!;
    private Button _maximizeBtn = null!;
    private bool _isMaximized;

    private readonly List<string> _commandHistory = new();
    private int _historyIndex = -1;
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
    public event Action<string>? TextCommandSubmitted;
    public event Action<bool>? MaximizeToggled;
    public event Action<Flight?, Rect2>? CardHovered;
    public event Action<Flight>? MaydayRequested;

    public override void _Ready()
    {
        ClipContents = true;
        CustomMinimumSize = new GodotVec2(260, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        _vbox = new VBoxContainer();
        _vbox.AddThemeConstantOverride("separation", 6);
        AddChild(_vbox);
        var vbox = _vbox;

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(headerRow);

        _flightHeader = new Label { Text = "SIN VUELO SELECCIONADO", SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        _flightHeader.AddThemeFontSizeOverride("font_size", 15);
        headerRow.AddChild(_flightHeader);

        _maximizeBtn = new Button { Text = "⤢ 50%", FocusMode = FocusModeEnum.None, TooltipText = "Maximizar panel al 50% de la pantalla / Minimizar al tamaño por defecto" };
        _maximizeBtn.Pressed += () => SetMaximized(!_isMaximized, notify: true);
        headerRow.AddChild(_maximizeBtn);

        _periodPill = new Label
        {
            Text = " TRÁFICO: NORMAL ",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _periodPill.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_periodPill);

        _flightDetails = new Label
        {
            Text = "Haz clic en un blanco o en una tira EFS.",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _flightDetails.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_flightDetails);

        vbox.AddChild(new HSeparator());

        // Consola de comandos ATC por texto (reemplaza botones y SpinBox manuales de altitud/rumbo/velocidad)
        _commandPromptLabel = new Label
        {
            Text = "CMD [sin selección · escribe indicativo] >",
            ClipText = true
        };
        _commandPromptLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_commandPromptLabel);

        var cmdRow = new HBoxContainer();
        cmdRow.AddThemeConstantOverride("separation", 4);
        _commandInput = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = "Ej: A 6000 | FL080 | H 270 | S 190 | DCT MGA | ILS",
            ClearButtonEnabled = true
        };
        _commandInput.TextSubmitted += _ => SubmitCommandText();
        _commandInput.GuiInput += OnCommandInputGuiInput;
        cmdRow.AddChild(_commandInput);

        _sendCommandBtn = new Button { Text = "Enviar", FocusMode = FocusModeEnum.None, TooltipText = "Enviar comando ATC (Enter)" };
        _sendCommandBtn.Pressed += SubmitCommandText;
        cmdRow.AddChild(_sendCommandBtn);

        _maydayBtn = new Button { Text = "MAYDAY", FocusMode = FocusModeEnum.None, TooltipText = "Declarar emergencia MAYDAY al vuelo seleccionado" };
        _maydayBtn.Pressed += () =>
        {
            if (_selected != null && _selected.IsActive)
            {
                MaydayRequested?.Invoke(_selected);
            }
        };
        cmdRow.AddChild(_maydayBtn);
        vbox.AddChild(cmdRow);

        _commandFeedback = new Label
        {
            Text = "Pulsa / o Enter para escribir comandos. Ayuda completa en F1.",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _commandFeedback.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_commandFeedback);

        _commandHintLabel = new Label
        {
            Text = "Comandos (/): A/FL · H/L/R · S · DCT · HOLD · ILS · DESP · GA · SQ · CON · HO · FIX · CFG · Tab autocompletar · (F1 ayuda)",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _commandHintLabel.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_commandHintLabel);

        vbox.AddChild(new HSeparator());

        _amanLabel = new Label
        {
            Text = "AMAN · Sin llegadas en secuencia",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        _amanLabel.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_amanLabel);

        vbox.AddChild(new HSeparator());

        var stripsTitle = new Label
        {
            Text = "TARJETAS DE VUELO  ·  Azul: Entrante · Blanco: Saliente",
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        stripsTitle.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(stripsTitle);

        _cardsScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            CustomMinimumSize = new GodotVec2(0, 110)
        };
        _cardsScroll.MouseExited += () =>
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
        _cardsScroll.AddChild(_stripList);
        vbox.AddChild(_cardsScroll);
    }

    public void ApplyUiScale(float uiScale)
    {
        bool compact = uiScale >= 1.5f;
        if (_vbox != null)
        {
            _vbox.AddThemeConstantOverride("separation", compact ? 4 : 6);
        }
        if (_commandHintLabel != null)
        {
            _commandHintLabel.Visible = uiScale < 1.25f;
        }
        if (_amanLabel != null)
        {
            _amanLabel.AutowrapMode = compact ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.Word;
            _amanLabel.ClipText = compact;
        }
        if (_commandFeedback != null)
        {
            _commandFeedback.AutowrapMode = compact ? TextServer.AutowrapMode.Off : TextServer.AutowrapMode.Word;
            _commandFeedback.ClipText = compact;
        }
        CallDeferred(nameof(ScrollToSelectedCard));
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

        UpdateCommandPrompt();
        _commandFeedback.Text = "Pulsa / o Enter para escribir comandos. Ayuda completa en F1.";
        _commandFeedback.AddThemeColorOverride("font_color", _palette.TextMuted);
        RebuildStrips();
    }

    public void SetSelected(Flight? flight)
    {
        _selected = flight;
        UpdateDetailsLabel();
        UpdateCommandPrompt();
        RebuildStrips();
        CallDeferred(nameof(ScrollToSelectedCard));
    }

    private void ScrollToSelectedCard()
    {
        if (_cardsScroll == null || _selected == null)
        {
            return;
        }
        foreach (var (flight, btn, _) in _cardButtons)
        {
            if (ReferenceEquals(flight, _selected) && GodotObject.IsInstanceValid(btn))
            {
                _cardsScroll.EnsureControlVisible(btn);
                break;
            }
        }
    }

    public void FocusCommandInput()
    {
        _commandInput.GrabFocus();
        _commandInput.CaretColumn = _commandInput.Text.Length;
    }

    public void ShowCommandFeedback(string message, bool accepted)
    {
        _commandFeedback.Text = message;
        _commandFeedback.AddThemeColorOverride("font_color", accepted ? _palette.PrimaryPhosphor : _palette.Critical);
        if (accepted)
        {
            _commandInput.Text = "";
        }
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        _commandPromptLabel?.AddThemeColorOverride("font_color", palette.PrimaryPhosphor);
        _commandHintLabel?.AddThemeColorOverride("font_color", palette.TextMuted);
        _commandFeedback?.AddThemeColorOverride("font_color", palette.TextMuted);
        RebuildStrips();
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        UpdateDetailsLabel();
        UpdatePeriodPill();
        _stripRefreshTimer += delta;
        if (_stripRefreshTimer >= 0.45)
        {
            _stripRefreshTimer = 0;
            UpdateAmanStrip();
            RebuildStrips();
        }
    }

    private void UpdatePeriodPill()
    {
        if (_session == null || _periodPill == null)
        {
            return;
        }
        var period = _session.CurrentTrafficPeriod;
        string label = period switch
        {
            TrafficPeriod.Pico => $" ● PICO (×{_session.TrafficSpawnMultiplier:0.00}) ",
            TrafficPeriod.Valle => $" ● VALLE (×{_session.TrafficSpawnMultiplier:0.00}) ",
            _ => $" ● NORMAL (×{_session.TrafficSpawnMultiplier:0.00}) "
        };
        Color bg = period switch
        {
            TrafficPeriod.Pico => new Color("#991B1B"),
            TrafficPeriod.Valle => new Color("#065F46"),
            _ => _palette.SurfaceElevated
        };
        Color border = period switch
        {
            TrafficPeriod.Pico => _palette.Critical,
            TrafficPeriod.Valle => _palette.PrimaryPhosphor,
            _ => _palette.Border
        };
        _periodPill.Text = $"{label}  ·  RWY REC: {_session.GetPreferredRunwayHint()}";
        _periodPill.AddThemeStyleboxOverride("normal", RadarTheme.MakeBox(bg, border, 1, 4, 3));
        _periodPill.AddThemeColorOverride("font_color", period == TrafficPeriod.Normal ? _palette.TextPrimary : Colors.White);
    }

    private void UpdateAmanStrip()
    {
        if (_session == null || _amanLabel == null)
        {
            return;
        }
        var seq = _session.GetArrivalSequence().Take(3).ToArray();
        if (seq.Length == 0)
        {
            _amanLabel.Text = "AMAN · Sin llegadas en secuencia";
            return;
        }
        var parts = seq.Select((e, i) =>
            $"#{i + 1} {e.Callsign} ({e.RunwayId}) {e.DistanceNm:0.0}NM" + (e.IsHolding ? " [HLD]" : ""));
        _amanLabel.Text = "AMAN · " + string.Join("  |  ", parts);
    }

    private void UpdateCommandPrompt()
    {
        if (_commandPromptLabel == null)
        {
            return;
        }

        _commandPromptLabel.Text = _selected != null && _selected.IsActive
            ? $"CMD [{_selected.Callsign}] >"
            : "CMD [sin selección · escribe indicativo] >";
    }

    private void SubmitCommandText()
    {
        string raw = _commandInput.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            ShowCommandFeedback("Escribe un comando (ej: A 6000 · FL080 · H 270 · ILS). Ayuda: F1.", accepted: false);
            return;
        }

        if (_commandHistory.Count == 0 || !string.Equals(_commandHistory[^1], raw, StringComparison.Ordinal))
        {
            _commandHistory.Add(raw);
            if (_commandHistory.Count > 30)
            {
                _commandHistory.RemoveAt(0);
            }
        }
        _historyIndex = -1;

        TextCommandSubmitted?.Invoke(raw);
    }

    private void OnCommandInputGuiInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (key.Keycode == Key.Tab && _session != null)
        {
            ApplyCommandAutocomplete();
            _commandInput.AcceptEvent();
            return;
        }

        if (key.Keycode == Key.Up && _commandHistory.Count > 0)
        {
            _historyIndex = _historyIndex < 0
                ? _commandHistory.Count - 1
                : Math.Max(0, _historyIndex - 1);
            _commandInput.Text = _commandHistory[_historyIndex];
            _commandInput.CaretColumn = _commandInput.Text.Length;
            _commandInput.AcceptEvent();
        }
        else if (key.Keycode == Key.Down && _historyIndex >= 0)
        {
            _historyIndex++;
            if (_historyIndex >= _commandHistory.Count)
            {
                _historyIndex = -1;
                _commandInput.Text = "";
            }
            else
            {
                _commandInput.Text = _commandHistory[_historyIndex];
            }
            _commandInput.CaretColumn = _commandInput.Text.Length;
            _commandInput.AcceptEvent();
        }
    }

    private void ApplyCommandAutocomplete()
    {
        if (_session == null)
        {
            return;
        }

        string currentText = _commandInput.Text;
        var suggestions = AtcCommandParser.GetAutocompleteSuggestions(currentText, _session);
        if (suggestions.Count == 0)
        {
            _commandFeedback.Text = "Tab: sin coincidencias para autocompletar.";
            _commandFeedback.AddThemeColorOverride("font_color", _palette.TextMuted);
            return;
        }

        bool endsWithSpace = currentText.Length > 0 && char.IsWhiteSpace(currentText[^1]);
        int replaceStart = currentText.Length;
        if (!endsWithSpace)
        {
            int lastSep = currentText.LastIndexOfAny(new[] { ' ', '\t', ',', ';' });
            replaceStart = lastSep + 1;
        }

        string prefix = currentText[..replaceStart];
        string typedToken = currentText[replaceStart..];

        if (suggestions.Count == 1)
        {
            string completed = prefix + suggestions[0] + " ";
            _commandInput.Text = completed;
            _commandInput.CaretColumn = completed.Length;
            _commandFeedback.Text = $"Autocompletado: {suggestions[0]}";
            _commandFeedback.AddThemeColorOverride("font_color", _palette.PrimaryPhosphor);
            return;
        }

        string common = suggestions[0];
        for (int i = 1; i < suggestions.Count; i++)
        {
            int len = Math.Min(common.Length, suggestions[i].Length);
            int j = 0;
            while (j < len && char.ToUpperInvariant(common[j]) == char.ToUpperInvariant(suggestions[i][j]))
            {
                j++;
            }
            common = common[..j];
            if (common.Length == 0)
            {
                break;
            }
        }

        if (common.Length > typedToken.Length)
        {
            string updated = prefix + common;
            _commandInput.Text = updated;
            _commandInput.CaretColumn = updated.Length;
        }

        const int maxShown = 10;
        string listText = string.Join(" · ", suggestions.Take(maxShown));
        if (suggestions.Count > maxShown)
        {
            listText += $" · (+{suggestions.Count - maxShown})";
        }
        _commandFeedback.Text = $"Sugerencias ({suggestions.Count}): {listText}";
        _commandFeedback.AddThemeColorOverride("font_color", _palette.PrimaryPhosphor);
    }

    private void UpdateDetailsLabel()
    {
        UpdateCommandPrompt();
        if (_selected == null)
        {
            _flightHeader.Text = "SIN VUELO SELECCIONADO";
            _flightDetails.Text = "Haz clic en un blanco o en una tira EFS.";
            return;
        }

        string badge = _selected.IsMayday ? "  [MAYDAY]" : _selected.Transponder.BadgeText is { } b ? $"  [{b}]" : "";
        string sectorTag = (_selected.NeedsContact ? "  [CON]" : "") + (_selected.NeedsHandoff ? "  [HO]" : "");
        _flightHeader.Text = $"{_selected.Callsign} · {_selected.Performance.DisplayModel} ({_selected.Performance.TypeCode}){badge}{sectorTag}";
        string altLine = _selected.Transponder.PsrOnly
            ? "ALT: DESCONOCIDA (SIN MODO C)"
            : $"ALT: {_selected.AltitudeFeet:0} ft → {_selected.TargetAltitudeFeet:0} ft ({_selected.VerticalSpeedFpm:+0;-0;0} fpm)";
        string fuelTxt = _selected.Role == FlightRole.Arrival ? $"  ·  Fuel {_selected.FuelMinutesRemaining:0} min" : "";
        string emgTxt = _selected.EmergencyKind != EmergencyKind.None
            ? $"\nMAYDAY: {_selected.EmergencyKind} ({_selected.EmergencyTimerSec:0}s)"
            : "";
        string pend = _selected.PendingCommand != null ? $"\nPENDIENTE: {_selected.PendingCommand.GetType().Name} ({_selected.PendingCommandDelayRemaining:0.0}s)" : "";

        _flightDetails.Text =
            $"{_selected.State}  ·  {_selected.NavMode}  ·  SQWK {_selected.Transponder.Code}\n" +
            $"HDG: {_selected.HeadingDegrees:000}° → {_selected.TargetHeadingDegrees:000}°  ·  IAS {_selected.SpeedKnots:0} kt (TAS {_selected.CurrentTrueAirspeedKnots:0})\n" +
            $"{altLine}\n" +
            $"RWY: {_selected.AssignedRunwayId ?? "---"}  ·  PROC: {_selected.AssignedProcedureId ?? "---"}{fuelTxt}{emgTxt}{pend}";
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
                    UpdateDetailsLabel();
                    UpdateCommandPrompt();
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
        string badge = flight.IsMayday ? "MAYDAY" : flight.Transponder.BadgeText ?? roleTag;
        string alt = flight.Transponder.PsrOnly ? "???" : $"FL{flight.AltitudeFeet / 100:000}";
        string num = index < 9 ? $"{index + 1}. " : "";
        string rwy = string.IsNullOrEmpty(flight.AssignedRunwayId) ? "" : $" · RWY {flight.AssignedRunwayId}";
        string handoffTags = (flight.NeedsContact ? "  [CON]" : "") + (flight.NeedsHandoff ? "  [HO]" : "");

        // Tarjetas apiladas: BLANCAS para salientes, AZULES para entrantes, ROJO prioritario para MAYDAY
        Color cardBg;
        Color textColor;
        Color borderColor;
        if (flight.IsMayday)
        {
            cardBg = selected ? new Color("#DC2626") : new Color("#991B1B");
            textColor = new Color("#FFFFFF");
            borderColor = selected ? new Color("#FECACA") : _palette.Critical;
        }
        else if (isDeparture)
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

        btn.Text = $"{num}{flight.Callsign} · {flight.Performance.DisplayModel} ({flight.Performance.TypeCode})\n{alt} · {flight.SpeedKnots:000}kt{rwy}  [{badge}]{handoffTags}  SQWK {flight.Transponder.Code}";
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
            overlay.QueueRedraw();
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
}
