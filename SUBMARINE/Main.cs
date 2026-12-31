using System;
using Godot;
using Submarine.GodotUi;
using Submarine.Simulation;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private SubPalette _palette = GameTheme.SonarP31;
    private SubmarineSession? _session;
    private string? _selectedContact;
    private bool _summaryShown;

    private SubGameMode _lastMode = SubGameMode.Academia;
    private SubClassId _lastClass = SubClassId.TypeViiC;
    private TheaterId _lastTheater = TheaterId.GiukGap;
    private MissionSpec? _lastMission;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomBtn = null!;
    private DepthProfileBar _depthBar = null!;
    private TacticalMapCanvas _map = null!;
    private CommandConsolePanel _console = null!;
    private TacticalAudio _audio = null!;
    private ScreenStackOverlays _overlays = null!;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _palette = GameTheme.Get(_settings.PaletteId);
        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();

        // Instanciar overlays ANTES de ApplyPalette / ApplyUiScale
        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        AddChild(_overlays);

        ApplyPalette(_settings.PaletteId, save: false);
        ApplyUiScale(_settings.UiScale, save: false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        var topPanel = new PanelContainer();
        _gameRoot.AddChild(topPanel);
        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topPanel.AddChild(topBar);

        _topStatus = new Label { Text = "SUBMARINE v1.0.0", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        topBar.AddChild(_topStatus);

        var v1 = new Button { Text = "CIC (1)" }; v1.Pressed += () => _map.CurrentView = StationView.CicMap; topBar.AddChild(v1);
        var v2 = new Button { Text = "Sonar (2)" }; v2.Pressed += () => _map.CurrentView = StationView.Waterfall; topBar.AddChild(v2);
        var v3 = new Button { Text = "Periscopio (3)" }; v3.Pressed += () => _map.CurrentView = StationView.Periscope; topBar.AddChild(v3);

        foreach (double spd in new[] { 1.0, 2.0, 4.0, 8.0 })
        {
            double s = spd;
            var b = new Button { Text = $"{s:0}x" };
            b.Pressed += () => _session?.SetTimeScale(s);
            topBar.AddChild(b);
        }

        var zOut = new Button { Text = "A-" }; zOut.Pressed += () => StepUiScale(-0.25f); topBar.AddChild(zOut);
        _zoomBtn = new Button { Text = "Zoom 100%" };
        _zoomBtn.Pressed += () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f);
        topBar.AddChild(_zoomBtn);
        var zIn = new Button { Text = "A+" }; zIn.Pressed += () => StepUiScale(0.25f); topBar.AddChild(zIn);

        var helpBtn = new Button { Text = "Ayuda (?)" }; helpBtn.Pressed += OpenInstructions; topBar.AddChild(helpBtn);
        var setBtn = new Button { Text = "Ajustes" }; setBtn.Pressed += OpenPauseSettings; topBar.AddChild(setBtn);

        var body = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _depthBar = new DepthProfileBar();
        body.AddChild(_depthBar);

        _map = new TacticalMapCanvas { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        _map.ContactSelected += des => { _selectedContact = des; _console.SetSelectedContact(des); };
        body.AddChild(_map);

        _console = new CommandConsolePanel();
        _console.CommandSubmitted += HandleCommand;
        _console.ContactSelected += des => { _selectedContact = des; _map.SetSelectedContact(des); };
        body.AddChild(_console);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _overlays.HasActiveOverlay)
        {
            return;
        }

        _session.Update(delta);
        var snap = _session.GetSnapshot();
        _depthBar.UpdateSnapshot(snap);
        _map.UpdateSnapshot(snap, delta);
        _console.UpdateFromSnapshot(_session, snap);
        foreach (var evt in snap.AudioEvents)
        {
            _audio.PlayEvent(evt);
        }

        _topStatus.Text = $"{snap.Theater.Name}  |  {snap.ObjectiveStatus}  |  {snap.TimeScale:0}x";

        if (snap.Outcome != SessionOutcome.EnCurso && !_summaryShown)
        {
            _summaryShown = true;
            if (snap.Outcome == SessionOutcome.Victoria && snap.Mission != null)
            {
                _settings.CompletedMissions.Add(snap.Mission.Id);
                _settings.Save();
            }
            _overlays.ShowSummary(_session.GetSummary(), () => StartSession(_lastMode, _lastClass, _lastTheater, _lastMission), ShowMainMenu);
        }
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { StepUiScale(0.25f); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Minus or Key.KpSubtract) { StepUiScale(-0.25f); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(1.0f); GetViewport().SetInputAsHandled(); return; }
        }

        if (key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop) _overlays.PopTop();
            else OpenInstructions();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.Escape)
        {
            if (GetViewport().GuiGetFocusOwner() is LineEdit le)
            {
                le.ReleaseFocus();
                GetViewport().SetInputAsHandled();
                return;
            }
            if (_overlays.HasActiveOverlay) { if (_session != null) _overlays.PopTop(); }
            else if (_session != null) OpenPauseSettings();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _session == null)
        {
            return;
        }

        if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
        {
            return;
        }

        if (key.Keycode is Key.Slash or Key.Enter or Key.KpEnter)
        {
            _console.FocusCommandInput();
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.Key1) { _map.CurrentView = StationView.CicMap; GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Key2) { _map.CurrentView = StationView.Waterfall; GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Key3) { _map.CurrentView = StationView.Periscope; GetViewport().SetInputAsHandled(); }
        else if (_map.CurrentView == StationView.Periscope && key.Keycode == Key.Left)
        {
            _session.SetPeriscopeBearing(_session.Player.PeriscopeBearingDeg - 5.0);
            GetViewport().SetInputAsHandled();
        }
        else if (_map.CurrentView == StationView.Periscope && key.Keycode == Key.Right)
        {
            _session.SetPeriscopeBearing(_session.Player.PeriscopeBearingDeg + 5.0);
            GetViewport().SetInputAsHandled();
        }
        else if (key.Keycode == Key.M)
        {
            _settings.Muted = !_settings.Muted;
            _audio.Muted = _settings.Muted;
            _settings.Save();
            GetViewport().SetInputAsHandled();
        }
    }

    private void StartSession(SubGameMode mode, SubClassId subClass, TheaterId theater, MissionSpec? mission)
    {
        _lastMode = mode;
        _lastClass = subClass;
        _lastTheater = theater;
        _lastMission = mission;
        _summaryShown = false;
        _selectedContact = null;
        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        _session = new SubmarineSession(subClass, theater, mode, _settings.Realism, mission, seed);
        _map.CurrentView = StationView.CicMap;
        _map.ResetZoom();
        _overlays.ClearAll();
    }

    private void HandleCommand(string raw)
    {
        if (_session == null) return;
        var res = _session.ExecuteTextCommand(raw, _selectedContact);
        _console.ShowFeedback(res.Message, res.Accepted);
    }

    private void ShowMainMenu()
    {
        _session = null;
        _overlays.ShowMainMenu(
            _settings,
            StartSession,
            id => ApplyPalette(id, save: true),
            s => ApplyUiScale(s, save: true),
            r => { _settings.Realism = r; _settings.Save(); },
            OpenInstructions,
            () => _overlays.ShowCredits(),
            () => GetTree().Quit());
    }

    private void OpenPauseSettings()
    {
        if (_session == null) return;
        _overlays.ShowPauseSettings(
            _settings,
            id => ApplyPalette(id, save: true),
            s => ApplyUiScale(s, save: true),
            val => { _settings.ReducedMotion = val; _map.ReducedMotion = val; _settings.Save(); },
            val => { _settings.Muted = val; _audio.Muted = val; _settings.Save(); },
            () => _overlays.PopTop(),
            () => StartSession(_lastMode, _lastClass, _lastTheater, _lastMission),
            OpenInstructions,
            ShowMainMenu);
    }

    private void OpenInstructions() => _overlays.ShowInstructions();

    private void ApplyPalette(SubPaletteId id, bool save)
    {
        _settings.PaletteId = id;
        _palette = GameTheme.Get(id);
        Theme = GameTheme.BuildGodotTheme(_palette);
        _depthBar.ApplyPalette(_palette);
        _map.ApplyPalette(_palette);
        _map.ReducedMotion = _settings.ReducedMotion;
        _console.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
        if (save) _settings.Save();
    }

    private void StepUiScale(float delta) => ApplyUiScale(_settings.UiScale + delta, save: true);

    private void ApplyUiScale(float scale, bool save = true)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        _zoomBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        Theme.DefaultFontSize = Mathf.RoundToInt(14f * _settings.UiScale);
        if (save) _settings.Save();
    }
}
