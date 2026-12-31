using System;
using Godot;
using Tetris.GodotUi;
using Tetris.Simulation;

[GlobalClass]
public partial class Main : Control
{
    private const double DasSeconds = 0.145;
    private const double ArrSeconds = 0.035;
    private const double SoftDropIntervalSeconds = 0.045;

    private UserSettings _settings = new();
    private TetrisPalette _palette = GameTheme.NeonArcade;
    private TetrisSession? _session;
    private TetrisSession? _session2;
    private TetrisMode _lastMode = TetrisMode.Maraton;
    private int _lastStartLevel = 1;
    private bool _summaryShown;
    private bool _paused;

    // Input buffer / DAS-ARR (P1)
    private int _heldMoveDir;
    private double _dasTimer;
    private double _arrTimer;
    private bool _pendingLeft;
    private bool _pendingRight;
    private bool _pendingHardDrop;
    private bool _pendingRotateCw;
    private bool _pendingRotateCcw;
    private bool _pendingRotate180;
    private bool _pendingHold;
    private double _softDropTimer;

    // Input buffer / DAS-ARR (P2 Versus)
    private int _p2HeldMoveDir;
    private double _p2DasTimer;
    private double _p2ArrTimer;
    private bool _p2PendingLeft;
    private bool _p2PendingRight;
    private bool _p2PendingHardDrop;
    private bool _p2PendingRotateCw;
    private bool _p2PendingRotateCcw;
    private bool _p2PendingRotate180;
    private bool _p2PendingHold;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private TetrisBoardCanvas _board = null!;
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

        _topStatus = new Label
        {
            Text = "TETRIS v1.0.0 · BLOQUES TÁCTICOS",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        topBar.AddChild(_topStatus);

        var zOut = new Button { Text = "A-", TooltipText = "Reducir zoom (Ctrl+-)" };
        zOut.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zOut);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom global (100%–200%)" };
        _zoomCycleBtn.Pressed += () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f);
        topBar.AddChild(_zoomCycleBtn);

        var zIn = new Button { Text = "A+", TooltipText = "Aumentar zoom (Ctrl++)" };
        zIn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zIn);

        var pauseBtn = new Button { Text = "Pausa" };
        pauseBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Abrir ayuda (F1)" };
        helpBtn.Pressed += OpenInstructions;
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        _board = new TetrisBoardCanvas
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _gameRoot.AddChild(_board);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _paused || _overlays.HasActiveOverlay)
        {
            return;
        }

        if (_lastMode == TetrisMode.Versus2P && _session2 != null)
        {
            ProcessVersusFrame(delta);
            return;
        }

        // Gestionar DAS / ARR horizontal
        bool leftHeld = Input.IsKeyPressed(Key.Left) || Input.IsKeyPressed(Key.A);
        bool rightHeld = Input.IsKeyPressed(Key.Right) || Input.IsKeyPressed(Key.D);
        int desiredDir = (leftHeld && !rightHeld) ? -1 : (rightHeld && !leftHeld) ? 1 : 0;

        bool repeatLeft = false;
        bool repeatRight = false;
        UpdateDasArr(delta, desiredDir, ref _heldMoveDir, ref _dasTimer, ref _arrTimer, ref repeatLeft, ref repeatRight);

        bool softDropHeld = Input.IsKeyPressed(Key.Down) || Input.IsKeyPressed(Key.S);
        if (softDropHeld)
        {
            _softDropTimer += delta;
        }
        else
        {
            _softDropTimer = SoftDropIntervalSeconds;
        }

        var input = new TetrisActionInput(
            MoveLeft: _pendingLeft || repeatLeft,
            MoveRight: _pendingRight || repeatRight,
            SoftDrop: softDropHeld,
            HardDrop: _pendingHardDrop,
            RotateCw: _pendingRotateCw,
            RotateCcw: _pendingRotateCcw,
            Rotate180: _pendingRotate180,
            Hold: _pendingHold);

        _pendingLeft = false;
        _pendingRight = false;
        _pendingHardDrop = false;
        _pendingRotateCw = false;
        _pendingRotateCcw = false;
        _pendingRotate180 = false;
        _pendingHold = false;

        _session.Step(delta, input);
        var snap = _session.GetSnapshot();
        _board.UpdateSnapshot(snap);

        foreach (var evt in snap.AudioEvents)
        {
            _audio.PlayEvent(evt);
        }

        string modeLabel = snap.Mode switch
        {
            TetrisMode.Sprint40 => "Sprint 40L",
            TetrisMode.Ultra2Min => "Ultra 2m",
            _ => "Maratón"
        };
        _topStatus.Text = $"TETRIS · {modeLabel}  |  Nv.{snap.Level}  |  Líneas: {snap.Lines}  |  {snap.Score:N0} pts  |  PPS {snap.PiecesPerSecond:0.00} · APM {snap.AttackPerMinute:0.0}";

        if (snap.Phase != GamePhase.Playing && !_summaryShown)
        {
            _summaryShown = true;
            var summary = _session.GetSummary();
            _settings.RecordResult(summary);
            _board.SetDisplayOptions(_settings.ShowGhost, _settings.ShowPatterns, _settings.ReducedMotion, _settings.UiScale, _settings.BestSprintSeconds);
            _overlays.ShowSummary(
                summary,
                () => StartGame(_lastMode, _lastStartLevel),
                ShowMainMenu);
        }
    }

    private void ProcessVersusFrame(double delta)
    {
        if (_session == null || _session2 == null)
        {
            return;
        }

        bool p1LeftHeld = Input.IsKeyPressed(Key.A);
        bool p1RightHeld = Input.IsKeyPressed(Key.D);
        int p1Dir = (p1LeftHeld && !p1RightHeld) ? -1 : (p1RightHeld && !p1LeftHeld) ? 1 : 0;
        bool p1RepeatL = false;
        bool p1RepeatR = false;
        UpdateDasArr(delta, p1Dir, ref _heldMoveDir, ref _dasTimer, ref _arrTimer, ref p1RepeatL, ref p1RepeatR);

        bool p2LeftHeld = Input.IsKeyPressed(Key.Left);
        bool p2RightHeld = Input.IsKeyPressed(Key.Right);
        int p2Dir = (p2LeftHeld && !p2RightHeld) ? -1 : (p2RightHeld && !p2LeftHeld) ? 1 : 0;
        bool p2RepeatL = false;
        bool p2RepeatR = false;
        UpdateDasArr(delta, p2Dir, ref _p2HeldMoveDir, ref _p2DasTimer, ref _p2ArrTimer, ref p2RepeatL, ref p2RepeatR);

        var p1Input = new TetrisActionInput(
            MoveLeft: _pendingLeft || p1RepeatL,
            MoveRight: _pendingRight || p1RepeatR,
            SoftDrop: Input.IsKeyPressed(Key.S),
            HardDrop: _pendingHardDrop,
            RotateCw: _pendingRotateCw,
            RotateCcw: _pendingRotateCcw,
            Rotate180: _pendingRotate180,
            Hold: _pendingHold);

        var p2Input = new TetrisActionInput(
            MoveLeft: _p2PendingLeft || p2RepeatL,
            MoveRight: _p2PendingRight || p2RepeatR,
            SoftDrop: Input.IsKeyPressed(Key.Down),
            HardDrop: _p2PendingHardDrop,
            RotateCw: _p2PendingRotateCw,
            RotateCcw: _p2PendingRotateCcw,
            Rotate180: _p2PendingRotate180,
            Hold: _p2PendingHold);

        _pendingLeft = _pendingRight = _pendingHardDrop = _pendingRotateCw = _pendingRotateCcw = _pendingRotate180 = _pendingHold = false;
        _p2PendingLeft = _p2PendingRight = _p2PendingHardDrop = _p2PendingRotateCw = _p2PendingRotateCcw = _p2PendingRotate180 = _p2PendingHold = false;

        _session.Step(delta, p1Input);
        _session2.Step(delta, p2Input);

        int toP2 = _session.ConsumeOutgoingAttack();
        if (toP2 > 0) _session2.QueueGarbage(toP2);
        int toP1 = _session2.ConsumeOutgoingAttack();
        if (toP1 > 0) _session.QueueGarbage(toP1);

        if (_session.Phase == GamePhase.GameOver && _session2.Phase == GamePhase.Playing)
        {
            _session2.DeclareVersusVictory("¡Gana J2! J1 ha colapsado");
        }
        else if (_session2.Phase == GamePhase.GameOver && _session.Phase == GamePhase.Playing)
        {
            _session.DeclareVersusVictory("¡Gana J1! J2 ha colapsado");
        }

        var snap1 = _session.GetSnapshot();
        var snap2 = _session2.GetSnapshot();
        _board.UpdateVersusSnapshots(snap1, snap2);

        foreach (var evt in snap1.AudioEvents) _audio.PlayEvent(evt);
        foreach (var evt in snap2.AudioEvents) _audio.PlayEvent(evt);

        _topStatus.Text = $"TETRIS 2P  |  J1: {snap1.Score:N0} pts · ATK {snap1.AttackSent} · PPS {snap1.PiecesPerSecond:0.00}  ||  J2: {snap2.Score:N0} pts · ATK {snap2.AttackSent} · PPS {snap2.PiecesPerSecond:0.00}";

        if ((snap1.Phase != GamePhase.Playing || snap2.Phase != GamePhase.Playing) && !_summaryShown)
        {
            _summaryShown = true;
            _overlays.ShowVersusSummary(
                _session.GetSummary(),
                _session2.GetSummary(),
                () => StartGame(TetrisMode.Versus2P, _lastStartLevel),
                ShowMainMenu);
        }
    }

    private static void UpdateDasArr(
        double delta,
        int desiredDir,
        ref int heldDir,
        ref double dasTimer,
        ref double arrTimer,
        ref bool repeatLeft,
        ref bool repeatRight)
    {
        if (desiredDir != heldDir)
        {
            heldDir = desiredDir;
            dasTimer = 0.0;
            arrTimer = 0.0;
        }
        else if (desiredDir != 0)
        {
            dasTimer += delta;
            if (dasTimer >= DasSeconds)
            {
                arrTimer += delta;
                if (arrTimer >= ArrSeconds)
                {
                    arrTimer -= ArrSeconds;
                    if (desiredDir < 0) repeatLeft = true;
                    else repeatRight = true;
                }
            }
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
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd)
            {
                StepUiScale(0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode is Key.Minus or Key.KpSubtract)
            {
                StepUiScale(-0.25f);
                GetViewport().SetInputAsHandled();
                return;
            }
            if (key.Keycode is Key.Key0 or Key.Kp0)
            {
                ApplyUiScale(1.0f);
                GetViewport().SetInputAsHandled();
                return;
            }
        }

        if (key.Keycode == Key.F1)
        {
            if (_overlays.IsInstructionsOnTop)
            {
                _overlays.PopTop();
            }
            else
            {
                OpenInstructions();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode is Key.Escape or Key.P)
        {
            if (_overlays.HasActiveOverlay)
            {
                if (_session != null)
                {
                    _overlays.PopTop();
                    _paused = _overlays.HasActiveOverlay;
                }
            }
            else if (_session != null)
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.M)
        {
            _settings.Muted = !_settings.Muted;
            _audio.Muted = _settings.Muted;
            _settings.Save();
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay || _session == null || _paused)
        {
            return;
        }

        if (key.Keycode == Key.R)
        {
            StartGame(_lastMode, _lastStartLevel);
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_lastMode == TetrisMode.Versus2P && _session2 != null)
        {
            switch (key.Keycode)
            {
                // P1: A/D/S/W + Espacio + Q/E/C
                case Key.A:
                    _pendingLeft = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.D:
                    _pendingRight = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.W:
                    _pendingRotateCw = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Q:
                    _pendingRotateCcw = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.E:
                    _pendingRotate180 = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Space:
                    _pendingHardDrop = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.C:
                    _pendingHold = true;
                    GetViewport().SetInputAsHandled();
                    break;

                // P2: ←/→/↓/↑ + Enter + K/L/Shift
                case Key.Left:
                    _p2PendingLeft = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Right:
                    _p2PendingRight = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Up:
                    _p2PendingRotateCw = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.K:
                    _p2PendingRotateCcw = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.L:
                    _p2PendingRotate180 = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Enter:
                case Key.KpEnter:
                    _p2PendingHardDrop = true;
                    GetViewport().SetInputAsHandled();
                    break;
                case Key.Shift:
                    _p2PendingHold = true;
                    GetViewport().SetInputAsHandled();
                    break;
            }
            return;
        }

        switch (key.Keycode)
        {
            case Key.Left:
            case Key.A:
                _pendingLeft = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Right:
            case Key.D:
                _pendingRight = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Up:
            case Key.W:
            case Key.X:
                _pendingRotateCw = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Z:
            case Key.Q:
                _pendingRotateCcw = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.E:
                _pendingRotate180 = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.Space:
                _pendingHardDrop = true;
                GetViewport().SetInputAsHandled();
                break;
            case Key.C:
            case Key.Shift:
                _pendingHold = true;
                GetViewport().SetInputAsHandled();
                break;
        }
    }

    private void StartGame(TetrisMode mode, int startLevel)
    {
        _lastMode = mode;
        _lastStartLevel = Math.Clamp(startLevel, 1, 15);
        _summaryShown = false;
        _paused = false;
        _pendingLeft = _pendingRight = _pendingHardDrop = _pendingRotateCw = _pendingRotateCcw = _pendingRotate180 = _pendingHold = false;
        _p2PendingLeft = _p2PendingRight = _p2PendingHardDrop = _p2PendingRotateCw = _p2PendingRotateCcw = _p2PendingRotate180 = _p2PendingHold = false;
        _heldMoveDir = 0;
        _p2HeldMoveDir = 0;
        _dasTimer = _arrTimer = _p2DasTimer = _p2ArrTimer = 0.0;

        int seed = (int)(Time.GetTicksMsec() & 0x7FFFFFFF);
        _session = new TetrisSession(new TetrisConfig
        {
            Mode = mode,
            StartLevel = _lastStartLevel,
            Seed = seed
        }, highScore: _settings.GetHighScore(mode));

        if (mode == TetrisMode.Versus2P)
        {
            _session2 = new TetrisSession(new TetrisConfig
            {
                Mode = mode,
                StartLevel = _lastStartLevel,
                Seed = seed
            }, highScore: 0);
        }
        else
        {
            _session2 = null;
        }

        _overlays.ClearAll();
        _board.SetDisplayOptions(_settings.ShowGhost, _settings.ShowPatterns, _settings.ReducedMotion, _settings.UiScale, _settings.BestSprintSeconds);
        if (_session2 != null)
        {
            _board.UpdateVersusSnapshots(_session.GetSnapshot(), _session2.GetSnapshot());
        }
        else
        {
            _board.UpdateSnapshot(_session.GetSnapshot());
        }
    }

    private void ShowMainMenu()
    {
        _paused = false;
        _session = null;
        _session2 = null;
        _overlays.ShowMainMenu(
            _lastMode,
            _lastStartLevel,
            _settings.PaletteId,
            _settings.UiScale,
            _settings.ShowGhost,
            _settings.ShowPatterns,
            StartGame,
            id => ApplyPalette(id, save: true),
            s => ApplyUiScale(s, save: true),
            val => { _settings.ShowGhost = val; _settings.Save(); RefreshBoardOptions(); },
            val => { _settings.ShowPatterns = val; _settings.Save(); RefreshBoardOptions(); },
            OpenInstructions,
            () => _overlays.ShowCredits(),
            () => GetTree().Quit());
    }

    private void OpenPauseSettings()
    {
        if (_session == null)
        {
            return;
        }
        _paused = true;
        _overlays.ShowPauseSettings(
            _settings,
            id => ApplyPalette(id, save: true),
            s => ApplyUiScale(s, save: true),
            val => { _settings.ShowGhost = val; _settings.Save(); RefreshBoardOptions(); },
            val => { _settings.ShowPatterns = val; _settings.Save(); RefreshBoardOptions(); },
            val => { _settings.ReducedMotion = val; _settings.Save(); RefreshBoardOptions(); },
            val => { _settings.Muted = val; _audio.Muted = val; _settings.Save(); },
            () => { _overlays.PopTop(); _paused = _overlays.HasActiveOverlay; },
            () => StartGame(_lastMode, _lastStartLevel),
            OpenInstructions,
            ShowMainMenu);
    }

    private void OpenInstructions()
    {
        _paused = true;
        _overlays.ShowInstructions();
    }

    private void ApplyPalette(TetrisPaletteId id, bool save)
    {
        _settings.PaletteId = id;
        _palette = GameTheme.Get(id);
        Theme = GameTheme.BuildGodotTheme(_palette);
        _board.ApplyPalette(_palette);
        _overlays?.ApplyPalette(_palette);
        if (save)
        {
            _settings.Save();
        }
    }

    private void StepUiScale(float delta) => ApplyUiScale(_settings.UiScale + delta, save: true);

    private void ApplyUiScale(float scale, bool save = true)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        _zoomCycleBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        Theme.DefaultFontSize = Mathf.RoundToInt(14f * _settings.UiScale);
        _overlays?.SetUiScale(_settings.UiScale);
        RefreshBoardOptions();
        if (save)
        {
            _settings.Save();
        }
    }

    private void RefreshBoardOptions()
    {
        _board.SetDisplayOptions(_settings.ShowGhost, _settings.ShowPatterns, _settings.ReducedMotion, _settings.UiScale, _settings.BestSprintSeconds);
    }
}
