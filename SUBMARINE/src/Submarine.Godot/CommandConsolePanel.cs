using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Submarine.GodotUi;

public partial class CommandConsolePanel : PanelContainer
{
    private SubPalette _palette = GameTheme.SonarP31;
    private SubmarineSession? _session;
    private string? _selectedContact;

    private Label _statusLabel = null!;
    private Label _tubesLabel = null!;
    private Label _logLabel = null!;
    private Label _cmdFeedback = null!;
    private LineEdit _cmdInput = null!;
    private VBoxContainer _contactsBox = null!;
    private readonly List<string> _history = new();
    private int _historyIdx = -1;

    public event Action<string>? CommandSubmitted;
    public event Action<string?>? ContactSelected;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(320, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 5);
        AddChild(vbox);

        _statusLabel = new Label
        {
            Text = "Sin sesión activa",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_statusLabel);

        // Telégrafo rápido
        var telRow = new HFlowContainer();
        telRow.AddThemeConstantOverride("h_separation", 4);
        telRow.AddThemeConstantOverride("v_separation", 4);
        foreach (var (label, cmd) in new[]
        {
            ("ALTO", "V ALTO"), ("1/3", "V 1/3"), ("2/3", "V 2/3"), ("EST", "V EST"), ("FLANCO", "V FLANCO")
        })
        {
            string c = cmd;
            var btn = new Button { Text = label };
            btn.Pressed += () => CommandSubmitted?.Invoke(c);
            telRow.AddChild(btn);
        }
        vbox.AddChild(telRow);

        // Órdenes tácticas rápidas
        var quickRow = new HFlowContainer();
        quickRow.AddThemeConstantOverride("h_separation", 4);
        quickRow.AddThemeConstantOverride("v_separation", 4);
        foreach (var (label, cmd) in new[]
        {
            ("PERI", "PERI"), ("TERMO", "TERMO"), ("CRASH", "CRASH"),
            ("SILENCIO", "SILENCIO"), ("PING", "PING"), ("SNORKEL", "SNORKEL"),
            ("SEÑUELO", "SEÑUELO"), ("BOMBAS", "BOMBAS"), ("REPARAR", "REPARAR")
        })
        {
            string c = cmd;
            var btn = new Button { Text = label, FocusMode = FocusModeEnum.None };
            btn.Pressed += () => CommandSubmitted?.Invoke(c);
            quickRow.AddChild(btn);
        }
        vbox.AddChild(quickRow);

        _tubesLabel = new Label { Text = "Tubos: --", AutowrapMode = TextServer.AutowrapMode.Word };
        _tubesLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_tubesLabel);

        var fireRow = new HBoxContainer();
        fireRow.AddThemeConstantOverride("separation", 4);
        var fireBtn = new Button { Text = "FUEGO Torpedo", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        fireBtn.Pressed += () => CommandSubmitted?.Invoke("FUEGO");
        fireRow.AddChild(fireBtn);
        var decoyBtn = new Button { Text = "Lanzar Señuelo", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        decoyBtn.Pressed += () => CommandSubmitted?.Invoke("SEÑUELO");
        fireRow.AddChild(decoyBtn);
        vbox.AddChild(fireRow);

        vbox.AddChild(new HSeparator());

        // Consola de comandos por texto
        var cmdTitle = new Label { Text = "CONSOLA DE PUENTE (/) >" };
        cmdTitle.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(cmdTitle);

        var inputRow = new HBoxContainer();
        inputRow.AddThemeConstantOverride("separation", 4);
        _cmdInput = new LineEdit
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            PlaceholderText = "Ej: R 270 P 140 V 1/3 SILENCIO",
            ClearButtonEnabled = true
        };
        _cmdInput.TextSubmitted += _ => Submit();
        _cmdInput.GuiInput += OnInputGuiInput;
        inputRow.AddChild(_cmdInput);

        var sendBtn = new Button { Text = "Enviar" };
        sendBtn.Pressed += Submit;
        inputRow.AddChild(sendBtn);
        vbox.AddChild(inputRow);

        _cmdFeedback = new Label
        {
            Text = "R rumbo · P prof · V vel · PERI · VER · CRASH · SILENCIO · PING · FUEGO · SEÑUELO · GUIAR",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _cmdFeedback.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_cmdFeedback);

        vbox.AddChild(new HSeparator());

        var contactsTitle = new Label { Text = "CONTACTOS SONAR / TMA" };
        contactsTitle.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(contactsTitle);

        var contactsScroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(0, 100) };
        _contactsBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        contactsScroll.AddChild(_contactsBox);
        vbox.AddChild(contactsScroll);

        vbox.AddChild(new HSeparator());

        var logScroll = new ScrollContainer { CustomMinimumSize = new GodotVec2(0, 82) };
        _logLabel = new Label { Text = "", AutowrapMode = TextServer.AutowrapMode.Word, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _logLabel.AddThemeFontSizeOverride("font_size", 10);
        logScroll.AddChild(_logLabel);
        vbox.AddChild(logScroll);
    }

    public void ApplyPalette(SubPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 5, 6));
    }

    public void FocusCommandInput()
    {
        _cmdInput.GrabFocus();
        _cmdInput.CaretColumn = _cmdInput.Text.Length;
    }

    public void ShowFeedback(string message, bool accepted)
    {
        _cmdFeedback.Text = message;
        _cmdFeedback.AddThemeColorOverride("font_color", accepted ? _palette.Primary : _palette.Danger);
        if (accepted)
        {
            _cmdInput.Text = "";
        }
    }

    public void SetSelectedContact(string? designator) => _selectedContact = designator;

    public void UpdateFromSnapshot(SubmarineSession session, SubmarineSnapshot snap)
    {
        _session = session;
        var p = snap.Player;
        string cav = p.IsCavitating ? " [CAVITANDO!]" : "";
        string bat = snap.SubSpec.IsNuclear ? "REACTOR ∞" : $"BAT {p.BatteryPercent:0}% · O₂ {p.OxygenPercent:0}%";
        string dcTag = p.DamageControlActive ? " [DC]" : "";
        _statusLabel.Text =
            $"{snap.SubSpec.Name}\n" +
            $"HDG {p.HeadingDeg:000}°→{p.TargetHeadingDeg:000}°  ·  PROF {p.DepthMeters:0}m→{p.TargetDepthMeters:0}m\n" +
            $"VEL {p.SpeedKnots:0.0} kt{cav}  ·  RUIDO {p.OwnNoiseDb:0} dB\n" +
            $"CASCO {p.HullIntegrity:0}%  ·  INUND {p.FloodingPercent:0}%  ·  {bat}\n" +
            $"COMP: P:{p.BowIntegrity:0}% C:{p.ControlIntegrity:0}% M:{p.EngineIntegrity:0}%{dcTag}";

        var tubeTexts = p.Tubes.Select(t =>
            t.Loaded ? $"T{t.TubeIndex}:LISTO" : $"T{t.TubeIndex}:{t.ReloadRemainingSeconds:0}s");
        _tubesLabel.Text = $"{string.Join(" | ", tubeTexts)}  ·  Res:{p.TorpedoesInReserve}  ·  CM:{p.DecoysRemaining}";

        // Contactos
        foreach (Node child in _contactsBox.GetChildren())
        {
            child.QueueFree();
        }
        foreach (var c in snap.Contacts.Where(x => x.Alive && (x.DetectedPassive || x.DetectedVisual)))
        {
            bool sel = string.Equals(c.Designator, _selectedContact, StringComparison.OrdinalIgnoreCase);
            string rng = c.TmaSolutionQuality >= 0.35 ? $"{c.EstimatedRangeMeters / 1000.0:0.1}km" : "???";
            var sig = SubmarineSession.GetAcousticSignature(c);
            string lofar = sig.BladeCount > 0
                ? $"\nLOFAR: {sig.BladeCount}P · {sig.EstimatedRpm:0} RPM · {sig.ClassHint}"
                : $"\nECO: {sig.ClassHint}";
            var btn = new Button
            {
                Alignment = HorizontalAlignment.Left,
                Text = $"{(sel ? "▸ " : "")}{c.Designator} · BRG {c.LastBearingDeg:000}° · {rng} · TMA {c.TmaSolutionQuality * 100:0}%{lofar}"
            };
            btn.AddThemeFontSizeOverride("font_size", 11);
            string des = c.Designator;
            btn.Pressed += () =>
            {
                _selectedContact = des;
                ContactSelected?.Invoke(des);
            };
            _contactsBox.AddChild(btn);
        }

        // Últimos logs
        _logLabel.Text = string.Join("\n", snap.Log.TakeLast(5).Select(l => $"[{l.Speaker}] {l.Text}"));
    }

    private void Submit()
    {
        string raw = _cmdInput.Text.Trim();
        if (string.IsNullOrEmpty(raw))
        {
            return;
        }
        if (_history.Count == 0 || _history[^1] != raw)
        {
            _history.Add(raw);
            if (_history.Count > 30) _history.RemoveAt(0);
        }
        _historyIdx = -1;
        CommandSubmitted?.Invoke(raw);
    }

    private void OnInputGuiInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }
        if (key.Keycode == Key.Up && _history.Count > 0)
        {
            _historyIdx = _historyIdx < 0 ? _history.Count - 1 : Math.Max(0, _historyIdx - 1);
            _cmdInput.Text = _history[_historyIdx];
            _cmdInput.CaretColumn = _cmdInput.Text.Length;
            _cmdInput.AcceptEvent();
        }
        else if (key.Keycode == Key.Down && _historyIdx >= 0)
        {
            _historyIdx++;
            _cmdInput.Text = _historyIdx >= _history.Count ? "" : _history[_historyIdx];
            if (_historyIdx >= _history.Count) _historyIdx = -1;
            _cmdInput.CaretColumn = _cmdInput.Text.Length;
            _cmdInput.AcceptEvent();
        }
    }
}
