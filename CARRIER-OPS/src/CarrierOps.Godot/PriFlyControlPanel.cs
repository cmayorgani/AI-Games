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
    private Label _opsLabel = null!;
    private Label _feedback = null!;
    private LineEdit _cmdInput = null!;
    private Label _logLabel = null!;
    private readonly List<string> _history = new();
    private int _histIdx = -1;

    public event Action<string>? CommandSubmitted;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(320, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 5);
        AddChild(vbox);

        _shipLabel = new Label { Text = "PRI-FLY", AutowrapMode = TextServer.AutowrapMode.Word };
        _shipLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_shipLabel);

        var btns = new HFlowContainer();
        btns.AddThemeConstantOverride("h_separation", 4);
        btns.AddThemeConstantOverride("v_separation", 4);
        foreach (var (lbl, cmd) in new[]
        {
            ("Al Viento", "ALVIENTO"), ("Subir Hangar", "SUBIR"), ("A Catapulta", "CAT"),
            ("LANZAR", "LANZAR"), ("RECUPERAR", "RECUPERAR"), ("WAVE OFF", "WAVEOFF"),
            ("Cisterna", "CISTERNA"), ("DEFENSA SAM", "DEFENSA"), ("BOMBEROS", "BOMBEROS")
        })
        {
            string c = cmd;
            var b = new Button { Text = lbl };
            b.Pressed += () => CommandSubmitted?.Invoke(c);
            btns.AddChild(b);
        }
        vbox.AddChild(btns);

        _opsLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.Word };
        _opsLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_opsLabel);

        vbox.AddChild(new HSeparator());
        vbox.AddChild(new Label { Text = "CONSOLA PRI-FLY (/) >" });
        var row = new HBoxContainer();
        _cmdInput = new LineEdit { SizeFlagsHorizontal = SizeFlags.ExpandFill, PlaceholderText = "Ej: ALVIENTO SUBIR CAT LANZAR", ClearButtonEnabled = true };
        _cmdInput.TextSubmitted += _ => Submit();
        _cmdInput.GuiInput += OnGuiInput;
        row.AddChild(_cmdInput);
        var send = new Button { Text = "Enviar" }; send.Pressed += Submit; row.AddChild(send);
        vbox.AddChild(row);

        _feedback = new Label { Text = "R · V · ALVIENTO · SUBIR · CAT · LANZAR · RECUPERAR · WAVEOFF · DEFENSA", AutowrapMode = TextServer.AutowrapMode.Word };
        _feedback.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_feedback);

        vbox.AddChild(new HSeparator());
        var scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        _logLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.Word, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _logLabel.AddThemeFontSizeOverride("font_size", 10);
        scroll.AddChild(_logLabel);
        vbox.AddChild(scroll);
    }

    public void ApplyPalette(CarrierPalette p) { _palette = p; AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Surface, p.Border, 1, 6, 7)); }
    public void FocusCommandInput() { _cmdInput.GrabFocus(); _cmdInput.CaretColumn = _cmdInput.Text.Length; }

    public void ShowFeedback(string msg, bool ok)
    {
        _feedback.Text = msg;
        _feedback.AddThemeColorOverride("font_color", ok ? _palette.Safe : _palette.Danger);
        if (ok) _cmdInput.Text = "";
    }

    public void UpdateFromSnapshot(CarrierSnapshot snap)
    {
        _shipLabel.Text =
            $"{snap.CarrierSpec.Name}\n" +
            $"HDG {snap.ShipHeadingDeg:000}°→{snap.TargetShipHeadingDeg:000}°  ·  VEL {snap.ShipSpeedKnots:0} kt\n" +
            $"VIENTO {snap.AmbientWindDeg:000}°/{snap.AmbientWindKnots:0}kt  ·  WOD {snap.WindOverDeckKnots:0} kt";
        int hangar = snap.Aircraft.Count(a => a.Status == AircraftStatus.Hangar);
        int deck = snap.Aircraft.Count(a => a.Status is AircraftStatus.DeckParked or AircraftStatus.OnCatapult);
        int air = snap.Aircraft.Count(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel);
        _opsLabel.Text = $"Hangar:{hangar} · Cubierta:{deck} · Vuelo:{air}\nLanz:{snap.LaunchesCompleted} · Recup:{snap.RecoveriesCompleted} · 3-Wire:{snap.Perfect3Wires} · Amenazas:{snap.Threats.Count(t => t.Alive)}";
        _logLabel.Text = string.Join("\n", snap.Log.TakeLast(10));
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
