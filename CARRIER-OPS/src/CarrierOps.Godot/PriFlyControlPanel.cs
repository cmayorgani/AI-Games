using System;
using System.Collections.Generic;
using System.Linq;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace CarrierOps.GodotUi;

public partial class PriFlyControlPanel : PanelContainer
{
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private Label _shipLabel = null!;
    private Label _weatherLabel = null!;
    private Label _opsLabel = null!;
    private Label _lsoLabel = null!;
    private VBoxContainer _lsoControlsBox = null!;
    private OptionButton _aircraftOpt = null!;
    private HBoxContainer _loadoutRow = null!;
    private VBoxContainer _cardsBox = null!;
    private Button _pauseBtn = null!;
    private Button _speedBtn = null!;
    private PanelContainer _feedbackBox = null!;
    private Label _feedback = null!;
    private LineEdit _cmdInput = null!;
    private Label _logLabel = null!;

    private readonly Dictionary<string, Button> _tacticalBtns = new();
    private readonly Dictionary<SortieLoadout, Button> _loadoutBtns = new();
    private readonly Dictionary<int, Button> _cardBtns = new();
    private readonly List<string> _history = new();
    private readonly List<int> _aircraftIds = new();
    private int _selectedAircraftId = -1;
    private int _histIdx = -1;
    private bool _lsoViewActive;

    public void SetLsoViewActive(bool active) => _lsoViewActive = active;

    public event Action<string>? CommandSubmitted;
    public event Action<int>? AircraftSelected;
    public event Action? PauseToggled;
    public event Action? SpeedCycled;
    public int? SelectedAircraftId => _selectedAircraftId > 0 ? _selectedAircraftId : null;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(310, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var outerScroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(outerScroll);

        var vbox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vbox.AddThemeConstantOverride("separation", 5);
        outerScroll.AddChild(vbox);

        _shipLabel = MakeWrapLabel("PRI-FLY", 12);
        vbox.AddChild(_shipLabel);

        _weatherLabel = MakeWrapLabel("", 11);
        vbox.AddChild(_weatherLabel);

        // Botones tácticos de 1 clic con resaltado dinámico por prioridad
        var btns = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        btns.AddThemeConstantOverride("h_separation", 4);
        btns.AddThemeConstantOverride("v_separation", 4);
        foreach (var (key, lbl, cmd, tip) in new[]
        {
            ("ALVIENTO", "Al Viento", "ALVIENTO", "Gira proa al viento para alcanzar WOD ≥ 22 kt"),
            ("SUBIR", "Subir Hangar", "SUBIR", "Sube la aeronave seleccionada (o primera) a cubierta"),
            ("CAT", "A Catapulta", "CAT", "Coloca aeronave de cubierta en catapulta/rampa"),
            ("LANZAR", "LANZAR", "LANZAR", "Lanza la aeronave cargada en catapulta"),
            ("RECUPERAR", "RECUPERAR", "RECUPERAR", "Autoriza aproximación final y La Bola LSO"),
            ("WAVEOFF", "WAVE OFF", "WAVEOFF", "Aborta aterrizaje en curso"),
            ("CISTERNA", "Cisterna", "CISTERNA", "Reabastece con MQ-25 en vuelo"),
            ("DEFENSA", "SAM/CIWS", "DEFENSA", "Intercepta amenaza aérea o misil antibuque"),
            ("INTERCEPTAR", "CAP Intercept", "INTERCEPTAR", "Envía caza CAP a interceptar amenaza aérea"),
            ("ASW", "ASW Sub", "ASW", "Ataca submarino con torpedo desde MH-60R"),
            ("BOMBEROS", "BOMBEROS", "BOMBEROS", "Extingue incendio en cubierta"),
            ("CASOI", "Caso I", "CASO I", "Procedimiento diurno visual"),
            ("CASOII", "Caso II", "CASO II", "Procedimiento visibilidad intermedia"),
            ("CASOIII", "Caso III", "CASO III", "Procedimiento nocturno / instrumental")
        })
        {
            string c = cmd;
            var b = new Button { Text = lbl, FocusMode = FocusModeEnum.None, TooltipText = tip };
            b.Pressed += () => CommandSubmitted?.Invoke(c);
            btns.AddChild(b);
            _tacticalBtns[key] = b;
        }
        vbox.AddChild(btns);

        // Panel interactivo LSO ("La Bola") visible en vista LSO o en aproximación final
        _lsoControlsBox = new VBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _lsoControlsBox.AddThemeConstantOverride("separation", 3);
        _lsoControlsBox.AddChild(MakeWrapLabel("LLAMADAS LSO EN VIVO (↑/↓/←/→/Espacio)", 10));
        var lsoRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        lsoRow.AddThemeConstantOverride("h_separation", 4);
        lsoRow.AddThemeConstantOverride("v_separation", 3);
        foreach (var (lbl, cmd, tip) in new[]
        {
            ("¡POWER! (↑)", "POWER", "Ordena subir potencia / senda"),
            ("REDUCIR (↓)", "REDUCIR", "Ordena reducir potencia / bajar senda"),
            ("IZQ (←)", "IZQ", "Corrige alineación a babor"),
            ("DER (→)", "DER", "Corrige alineación a estribor"),
            ("WAVE OFF (Espacio)", "WAVEOFF", "Aborta el aterrizaje en curso")
        })
        {
            string c = cmd;
            var lb = new Button { Text = lbl, FocusMode = FocusModeEnum.None, TooltipText = tip };
            lb.AddThemeFontSizeOverride("font_size", 10);
            lb.Pressed += () => CommandSubmitted?.Invoke(c);
            lsoRow.AddChild(lb);
        }
        _lsoControlsBox.AddChild(lsoRow);
        vbox.AddChild(_lsoControlsBox);

        var simRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        simRow.AddThemeConstantOverride("separation", 4);
        _pauseBtn = new Button { Text = "Pausa (P)", SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        _pauseBtn.Pressed += () => PauseToggled?.Invoke();
        _speedBtn = new Button { Text = "Vel x1", SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
        _speedBtn.Pressed += () => SpeedCycled?.Invoke();
        simRow.AddChild(_pauseBtn);
        simRow.AddChild(_speedBtn);
        vbox.AddChild(simRow);

        _feedbackBox = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _feedback = MakeWrapLabel("Radio lista. Pulsa un botón o escribe en la consola.", 10);
        _feedbackBox.AddChild(_feedback);
        vbox.AddChild(_feedbackBox);

        vbox.AddChild(new HSeparator());

        // Selector y tarjetas de estado de aeronaves en español
        var selRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        selRow.AddChild(new Label { Text = "Aeronave:" });
        _aircraftOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        _aircraftOpt.ItemSelected += idx =>
        {
            int i = (int)idx;
            _selectedAircraftId = i >= 0 && i < _aircraftIds.Count ? _aircraftIds[i] : -1;
            AircraftSelected?.Invoke(_selectedAircraftId);
        };
        selRow.AddChild(_aircraftOpt);
        vbox.AddChild(selRow);

        // Selector compacto de carga / misión (CAP / Ataque / Recon)
        _loadoutRow = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _loadoutRow.AddThemeConstantOverride("separation", 4);
        _loadoutRow.AddChild(new Label { Text = "Carga:" });
        foreach (var (lo, lbl, arg) in new[]
        {
            (SortieLoadout.Cap, "CAP", "CAP"),
            (SortieLoadout.Strike, "Ataque", "ATAQUE"),
            (SortieLoadout.Recon, "Recon", "RECON")
        })
        {
            string loArg = arg;
            var lb = new Button { Text = lbl, SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
            lb.AddThemeFontSizeOverride("font_size", 10);
            lb.Pressed += () =>
            {
                string cmd = _selectedAircraftId > 0 ? $"CARGA {_selectedAircraftId} {loArg}" : $"CARGA {loArg}";
                CommandSubmitted?.Invoke(cmd);
            };
            _loadoutRow.AddChild(lb);
            _loadoutBtns[lo] = lb;
        }
        vbox.AddChild(_loadoutRow);

        var cardsScroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(0, 128),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _cardsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _cardsBox.AddThemeConstantOverride("separation", 3);
        cardsScroll.AddChild(_cardsBox);
        vbox.AddChild(cardsScroll);

        _opsLabel = MakeWrapLabel("", 10);
        vbox.AddChild(_opsLabel);

        _lsoLabel = MakeWrapLabel("LSO: sin registros", 10);
        vbox.AddChild(_lsoLabel);

        vbox.AddChild(new HSeparator());
        vbox.AddChild(MakeWrapLabel("CONSOLA PRI-FLY (/) >", 11));
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _cmdInput = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = "Ej: ALVIENTO SUBIR CAT LANZAR",
            ClearButtonEnabled = true
        };
        _cmdInput.TextSubmitted += _ => Submit();
        _cmdInput.GuiInput += OnGuiInput;
        row.AddChild(_cmdInput);
        var send = new Button { Text = "Enviar", FocusMode = FocusModeEnum.None };
        send.Pressed += Submit;
        row.AddChild(send);
        vbox.AddChild(row);

        vbox.AddChild(new HSeparator());
        var logScroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(0, 100),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        _logLabel = MakeWrapLabel("", 10);
        _logLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        logScroll.AddChild(_logLabel);
        vbox.AddChild(logScroll);
    }

    private static Label MakeWrapLabel(string text, int fontSize)
    {
        var l = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        return l;
    }

    public void ApplyPalette(CarrierPalette p)
    {
        _palette = p;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Surface, p.Border, 1, 6, 7));
        _feedbackBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Bg, p.Border, 1, 5, 5));
    }

    public void FocusCommandInput()
    {
        _cmdInput.GrabFocus();
        _cmdInput.CaretColumn = _cmdInput.Text.Length;
    }

    public void SelectAircraft(int aircraftId)
    {
        _selectedAircraftId = aircraftId;
        int idx = _aircraftIds.IndexOf(aircraftId);
        if (idx >= 0) _aircraftOpt.Selected = idx;
    }

    public void ShowFeedback(string msg, bool ok)
    {
        _feedback.Text = (ok ? "RADIO OK: " : "BLOQUEADO: ") + msg;
        Color col = ok ? _palette.Safe : _palette.Danger;
        _feedback.AddThemeColorOverride("font_color", col);
        _feedbackBox.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Bg, col, 2, 5, 5));
        if (ok) _cmdInput.Text = "";
    }

    public void UpdateFromSnapshot(CarrierSnapshot snap)
    {
        var ex = snap.Extras;
        _shipLabel.Text =
            $"{snap.CarrierSpec.Name}\n" +
            $"HDG {snap.ShipHeadingDeg:000}°→{snap.TargetShipHeadingDeg:000}° · VEL {snap.ShipSpeedKnots:0} kt\n" +
            $"VIENTO {snap.AmbientWindDeg:000}°/{snap.AmbientWindKnots:0}kt · WOD {snap.WindOverDeckKnots:0} kt · {(snap.DeckFireActive ? "¡FUEGO!" : "Cubierta OK")}";

        if (ex != null)
        {
            int hh = (int)Math.Floor(ex.ClockHours % 24.0);
            int mm = (int)Math.Floor(((ex.ClockHours % 24.0) - hh) * 60.0);
            string mismatch = snap.CaseMode < ex.RequiredCase ? $" [¡REQ {ex.RequiredCase}!]" : "";
            string cyc = ex.CurrentCycle == null
                ? "Transición"
                : $"{(ex.CurrentCycle.Type == CycleType.Launch ? "LANZ" : "RECUP")} (Ch {FormatHour(ex.CurrentCycle.CharlieHour)})";
            _weatherLabel.Text =
                $"{hh:00}:{mm:00} {(ex.Weather.Night ? "Noche" : "Día")} · {ex.Difficulty} · {snap.CaseMode}{mismatch}\n" +
                $"Vis {ex.Weather.VisibilityNm:0.#}MN · Techo {ex.Weather.CeilingFeet:0}ft · Mar {ex.Weather.SeaState} · Ciclo: {cyc}";
            _weatherLabel.AddThemeColorOverride("font_color", snap.CaseMode < ex.RequiredCase ? _palette.Danger : _palette.TextMuted);

            string lsoTail = ex.LsoLog.Count > 0 ? $"{ex.LsoLog[^1].Callsign} {ex.LsoLog[^1].Grade}" : "-";
            _lsoLabel.Text = $"LSO: prom {ex.LsoAverage:0.00}/5 ({ex.LsoLog.Count}) · Últ: {lsoTail} · EW {(ex.JammingActive ? "ON" : "OFF")}";
        }

        UpdateTacticalHighlights(snap);
        bool hasFinal = snap.Aircraft.Any(a => a.Status == AircraftStatus.FinalApproach);
        _lsoControlsBox.Visible = _lsoViewActive || hasFinal;

        int hangar = snap.Aircraft.Count(a => a.Status == AircraftStatus.Hangar);
        int deck = snap.Aircraft.Count(a => a.Status is AircraftStatus.DeckParked or AircraftStatus.OnCatapult or AircraftStatus.ArrestedRollout);
        int air = snap.Aircraft.Count(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel);
        int em = snap.Aircraft.Count(a => a.Emergency != EmergencyKind.None && a.Status != AircraftStatus.Lost);
        _opsLabel.Text =
            $"Hangar:{hangar} · Cubierta:{deck} · Vuelo:{air}" + (em > 0 ? $" · Emerg:{em}" : "") + "\n" +
            $"L:{snap.LaunchesCompleted} · R:{snap.RecoveriesCompleted} · 3W:{snap.Perfect3Wires} · Am:{snap.Threats.Count(t => t.Alive)} · Impact:{ex?.ShipHits ?? 0}/3";

        _pauseBtn.Text = snap.Paused ? "Reanudar (P)" : "Pausa (P)";
        _speedBtn.Text = $"Vel x{snap.TimeScale:0.#}";

        RefreshAircraftDropdownAndCards(snap);
        _logLabel.Text = string.Join("\n", snap.Log.TakeLast(10));
    }

    private void UpdateTacticalHighlights(CarrierSnapshot snap)
    {
        var rec = snap.Extras?.RecommendedAction;
        bool hasAirThreat = snap.Threats.Any(t => t.Alive && t.Kind != "Submarino");
        bool hasSub = snap.Threats.Any(t => t.Alive && t.Kind == "Submarino");
        bool hasBingo = snap.Aircraft.Any(a => a.Status == AircraftStatus.BingoFuel && a.Role != AircraftRole.Tanker);
        bool hasOnCat = snap.Aircraft.Any(a => a.Status == AircraftStatus.OnCatapult);
        bool hasFinal = snap.Aircraft.Any(a => a.Status == AircraftStatus.FinalApproach);
        bool lowWod = snap.WindOverDeckKnots < CarrierSession.MinSafeWodKnots;
        bool caseMismatch = snap.Extras != null && snap.CaseMode < snap.Extras.RequiredCase;

        string reqCaseKey = snap.Extras?.RequiredCase == CaseProcedure.CaseIII ? "CASOIII"
            : snap.Extras?.RequiredCase == CaseProcedure.CaseII ? "CASOII" : "CASOI";

        foreach (var (key, btn) in _tacticalBtns)
        {
            bool isCritical =
                (key == "BOMBEROS" && snap.DeckFireActive) ||
                (key == "DEFENSA" && hasAirThreat) ||
                (key == "INTERCEPTAR" && hasAirThreat) ||
                (key == "ASW" && hasSub) ||
                (key == "WAVEOFF" && hasFinal && snap.RecoveryDeckBlocked);

            bool isRecommended =
                rec != null && (rec.ActionKey == key || (rec.ActionKey == "CASO" && key == reqCaseKey));

            bool isRelevant =
                (key == "ALVIENTO" && lowWod) ||
                (key == "LANZAR" && hasOnCat && !lowWod && !snap.DeckFireActive) ||
                (key == "CISTERNA" && hasBingo) ||
                (key == "CASOI" && snap.CaseMode == CaseProcedure.CaseI) ||
                (key == "CASOII" && snap.CaseMode == CaseProcedure.CaseII) ||
                (key == "CASOIII" && snap.CaseMode == CaseProcedure.CaseIII) ||
                (key == reqCaseKey && caseMismatch);

            if (isCritical)
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Danger.Darkened(0.45f), _palette.Danger, 3, 5, 6));
                btn.AddThemeColorOverride("font_color", Colors.White);
            }
            else if (isRecommended)
            {
                Color hl = rec!.Urgency == "ALTA" ? _palette.Warn : _palette.Safe;
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(hl.Darkened(0.55f), hl, 2, 5, 6));
                btn.AddThemeColorOverride("font_color", Colors.White);
            }
            else if (isRelevant && key.StartsWith("CASO"))
            {
                Color hl = caseMismatch && key == reqCaseKey ? _palette.Warn : _palette.Accent;
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.SurfaceAlt, hl, 2, 5, 6));
                btn.AddThemeColorOverride("font_color", hl);
            }
            else if (isRelevant)
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.SurfaceAlt, _palette.Warn, 2, 5, 6));
                btn.AddThemeColorOverride("font_color", _palette.Warn);
            }
            else
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.SurfaceAlt, _palette.Border, 1, 5, 6));
                btn.AddThemeColorOverride("font_color", _palette.Text);
            }
        }
    }

    private void RefreshAircraftDropdownAndCards(CarrierSnapshot snap)
    {
        var active = snap.Aircraft.Where(a => a.Status != AircraftStatus.Lost).ToList();
        bool changed = active.Count != _aircraftIds.Count - 1;
        if (!changed)
        {
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Id != _aircraftIds[i + 1]) { changed = true; break; }
            }
        }

        if (changed)
        {
            int prevSel = _selectedAircraftId;
            _aircraftOpt.Clear();
            _aircraftIds.Clear();
            _aircraftOpt.AddItem("Auto (primera disp.)", -1);
            _aircraftIds.Add(-1);

            foreach (Node child in _cardsBox.GetChildren()) child.QueueFree();
            _cardBtns.Clear();

            foreach (var ac in active)
            {
                _aircraftOpt.AddItem(FormatAircraftItem(ac), ac.Id);
                _aircraftIds.Add(ac.Id);

                int aid = ac.Id;
                var cb = new Button
                {
                    Text = FormatCardText(ac),
                    Alignment = HorizontalAlignment.Left,
                    SizeFlagsHorizontal = SizeFlags.ExpandFill,
                    FocusMode = FocusModeEnum.None,
                    ClipText = true
                };
                cb.AddThemeFontSizeOverride("font_size", 10);
                cb.Pressed += () =>
                {
                    SelectAircraft(aid);
                    AircraftSelected?.Invoke(aid);
                };
                _cardsBox.AddChild(cb);
                _cardBtns[aid] = cb;
            }
            int restoreIdx = _aircraftIds.IndexOf(prevSel);
            _aircraftOpt.Selected = restoreIdx >= 0 ? restoreIdx : 0;
            _selectedAircraftId = restoreIdx >= 0 ? prevSel : -1;
        }
        else
        {
            for (int i = 0; i < active.Count; i++)
            {
                var ac = active[i];
                string txt = FormatAircraftItem(ac);
                if (_aircraftOpt.GetItemText(i + 1) != txt) _aircraftOpt.SetItemText(i + 1, txt);
                if (_cardBtns.TryGetValue(ac.Id, out var cb))
                    cb.Text = FormatCardText(ac);
            }
        }

        // Actualizar resaltado de botones de carga para aeronave seleccionada
        var selAc = active.FirstOrDefault(a => a.Id == _selectedAircraftId);
        foreach (var (lo, lb) in _loadoutBtns)
        {
            bool activeLo = selAc != null && selAc.Loadout == lo;
            lb.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(activeLo ? _palette.Accent.Darkened(0.55f) : _palette.SurfaceAlt, activeLo ? _palette.Accent : _palette.Border, activeLo ? 2 : 1, 3, 4));
            lb.AddThemeColorOverride("font_color", activeLo ? Colors.White : _palette.Text);
        }

        // Actualizar bordes y colores de las tarjetas según estado y selección
        foreach (var ac in active)
        {
            if (!_cardBtns.TryGetValue(ac.Id, out var cb)) continue;
            bool selected = ac.Id == _selectedAircraftId;
            Color badgeCol = ac.Emergency != EmergencyKind.None || ac.Status == AircraftStatus.BingoFuel ? _palette.Danger
                : ac.Status == AircraftStatus.FinalApproach ? _palette.Warn
                : ac.TurnaroundSec > 0.0 ? new Color("#E879F9")
                : ac.Status is AircraftStatus.OnCatapult or AircraftStatus.Airborne or AircraftStatus.MarshalStack ? _palette.Safe
                : _palette.Border;
            Color bgCol = selected ? _palette.SurfaceAlt.Lightened(0.18f) : _palette.Bg;
            cb.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(bgCol, selected ? _palette.Accent : badgeCol, selected ? 3 : 1, 4, 4));
            cb.AddThemeColorOverride("font_color", selected ? Colors.White : badgeCol == _palette.Border ? _palette.Text : badgeCol);
        }
    }

    private static string FormatAircraftItem(CarrierAircraft ac)
    {
        string code = CarrierCatalog.GetAircraftType(ac.Role).Code;
        string st = CarrierSession.StatusLabelEs(ac.Status, ac.Emergency);
        return $"{ac.Callsign} ({code}) · {st}";
    }

    private static string FormatCardText(CarrierAircraft ac)
    {
        string code = CarrierCatalog.GetAircraftType(ac.Role).Code;
        string loTag = CarrierSession.LoadoutShortTag(ac.Loadout);
        string st = ac.TurnaroundSec > 0.0 && ac.Status == AircraftStatus.DeckParked
            ? $"SERV {ac.TurnaroundSec:0}s"
            : CarrierSession.StatusLabelEs(ac.Status, ac.Emergency);
        string extra = ac.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel
            ? $" · {ac.FuelMinutes:0}m"
            : ac.Status == AircraftStatus.OnCatapult && ac.CatapultNumber.HasValue ? $" · CAT {ac.CatapultNumber}" : "";
        return $"{ac.Callsign} ({code}·{loTag}) — [{st}]{extra}";
    }

    private static string FormatHour(double h)
    {
        double x = ((h % 24.0) + 24.0) % 24.0;
        int hh = (int)Math.Floor(x);
        int mm = (int)Math.Floor((x - hh) * 60.0);
        return $"{hh:00}:{mm:00}";
    }

    private void Submit()
    {
        string raw = _cmdInput.Text.Trim();
        if (string.IsNullOrEmpty(raw)) return;
        if (_history.Count == 0 || _history[^1] != raw) { _history.Add(raw); if (_history.Count > 30) _history.RemoveAt(0); }
        _histIdx = -1;
        CommandSubmitted?.Invoke(raw);
    }

    private void OnGuiInput(InputEvent @event)
    {
        if (@event is not InputEventKey k || !k.Pressed || k.Echo) return;
        if (k.Keycode == Key.Up && _history.Count > 0)
        {
            _histIdx = _histIdx < 0 ? _history.Count - 1 : Math.Max(0, _histIdx - 1);
            _cmdInput.Text = _history[_histIdx]; _cmdInput.CaretColumn = _cmdInput.Text.Length; _cmdInput.AcceptEvent();
        }
        else if (k.Keycode == Key.Down && _histIdx >= 0)
        {
            _histIdx++; _cmdInput.Text = _histIdx >= _history.Count ? "" : _history[_histIdx];
            if (_histIdx >= _history.Count) _histIdx = -1;
            _cmdInput.CaretColumn = _cmdInput.Text.Length; _cmdInput.AcceptEvent();
        }
    }
}
