using System;
using Godot;
using RunHorse.GodotUi;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private UserSettings _settings = new();
    private RunHorseSession? _session;
    private RaceLaunchConfig? _lastLaunchConfig;
    private GamePaletteId _paletteId = GamePaletteId.HipodromoClasico;
    private GamePalette _palette = GameTheme.HipodromoClasico;
    private float _uiScale = 1.0f;
    private bool _paused;
    private bool _summaryShown;
    private double _hoofTimer;

    private VBoxContainer _gameRoot = null!;
    private Label _topStatus = null!;
    private Button _zoomCycleBtn = null!;
    private Button _photoFinishBtn = null!;
    private Button _nextRaceBtn = null!;
    private Button _pauseBtn = null!;
    private TrackCanvas _trackCanvas = null!;
    private RaceSidebar _sidebar = null!;
    private TacticalAudio _audio = null!;
    private CardHoverPopup _hoverPopup = null!;
    private ScreenStackOverlays _overlays = null!;

    private const float DefaultSidebarWidth = 340f;

    public override void _Ready()
    {
        _settings = UserSettings.Load();
        _paletteId = _settings.PaletteId;
        _palette = GameTheme.Get(_paletteId);
        _uiScale = _settings.UiScale;

        Theme = GameTheme.BuildGodotTheme(_palette);

        _audio = new TacticalAudio { Muted = _settings.Muted };
        AddChild(_audio);

        BuildLayout();

        _hoverPopup = new CardHoverPopup();
        AddChild(_hoverPopup);

        _overlays = new ScreenStackOverlays();
        _overlays.AttachGameRoot(_gameRoot);
        _overlays.ApplyPalette(_palette);
        AddChild(_overlays);

        _trackCanvas.ReducedMotion = _settings.ReducedMotion;
        _sidebar.ReducedMotion = _settings.ReducedMotion;
        ApplyPalette(_paletteId);

        Resized += UpdateSidebarWidth;
        ApplyUiScale(_uiScale, save: false);
        ShowMainMenu();
    }

    private void BuildLayout()
    {
        _gameRoot = new VBoxContainer();
        _gameRoot.SetAnchorsPreset(LayoutPreset.FullRect);
        _gameRoot.AddThemeConstantOverride("separation", 4);
        AddChild(_gameRoot);

        // Barra superior adaptable con HFlowContainer (evita recortes con zoom 150%-200%)
        var topBarPanel = new PanelContainer();
        _gameRoot.AddChild(topBarPanel);

        var topBar = new HFlowContainer();
        topBar.AddThemeConstantOverride("h_separation", 6);
        topBar.AddThemeConstantOverride("v_separation", 4);
        topBarPanel.AddChild(topBar);

        var zoomOutBtn = new Button { Text = "A-", TooltipText = "Reducir zoom de pantalla (Ctrl+-)" };
        zoomOutBtn.Pressed += () => StepUiScale(-0.25f);
        topBar.AddChild(zoomOutBtn);

        _zoomCycleBtn = new Button { Text = "Zoom 100%", TooltipText = "Cambiar zoom global de pantalla (100%-200%)" };
        _zoomCycleBtn.Pressed += CycleUiScale;
        topBar.AddChild(_zoomCycleBtn);

        var zoomInBtn = new Button { Text = "A+", TooltipText = "Aumentar zoom de pantalla (Ctrl++)" };
        zoomInBtn.Pressed += () => StepUiScale(0.25f);
        topBar.AddChild(zoomInBtn);

        _topStatus = new Label
        {
            Text = "RUN HORSE v1.0.0 · HIPÓDROMO TÁCTICO",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipText = true
        };
        _topStatus.AddThemeFontSizeOverride("font_size", 14);
        topBar.AddChild(_topStatus);

        _photoFinishBtn = new Button
        {
            Text = "🎞 Foto-Finish 0.5x",
            Visible = false,
            TooltipText = "Repetir la recta final en cámara lenta 0.5x"
        };
        _photoFinishBtn.Pressed += TogglePhotoFinishReplay;
        topBar.AddChild(_photoFinishBtn);

        _nextRaceBtn = new Button
        {
            Text = "🏁 Nueva (R)",
            TooltipText = "Iniciar una nueva carrera o la siguiente fecha de Copa (R)"
        };
        _nextRaceBtn.Pressed += StartOrRestartRace;
        topBar.AddChild(_nextRaceBtn);

        _pauseBtn = new Button { Text = "Pausa" };
        _pauseBtn.Pressed += TogglePause;
        topBar.AddChild(_pauseBtn);

        var helpBtn = new Button { Text = "Instrucciones (?)", TooltipText = "Abrir guía completa del juego (F1)" };
        helpBtn.Pressed += () =>
        {
            _hoverPopup.HidePopup();
            _overlays.ShowInstructions();
        };
        topBar.AddChild(helpBtn);

        var settingsBtn = new Button { Text = "Ajustes" };
        settingsBtn.Pressed += OpenPauseSettings;
        topBar.AddChild(settingsBtn);

        // Cuerpo principal: pista + barra lateral
        var body = new HBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 4);
        _gameRoot.AddChild(body);

        _trackCanvas = new TrackCanvas
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(320, 220)
        };
        _trackCanvas.HorseSelected += OnHorseSelected;
        _trackCanvas.ReplayStateChanged += OnReplayStateChanged;
        body.AddChild(_trackCanvas);

        _sidebar = new RaceSidebar();
        _sidebar.HorseSelected += OnHorseSelected;
        _sidebar.SprintRequested += TryTriggerSprint;
        _sidebar.CardHovered += (runner, rect) =>
        {
            if (runner == null || _session == null || _overlays.HasActiveOverlay)
            {
                _hoverPopup.HidePopup();
                return;
            }
            _hoverPopup.ShowForRunner(runner, _session.Mode, rect, _palette);
        };
        body.AddChild(_sidebar);
    }

    public override void _Process(double delta)
    {
        if (_session == null || _paused || _overlays.HasActiveOverlay || _trackCanvas.IsReplayActive)
        {
            return;
        }

        if (_session.IsRunning)
        {
            _session.StepRealTime(delta);

            // Ritmo de cascos acelerando con la velocidad media del pelotón
            _hoofTimer -= delta;
            if (_hoofTimer <= 0.0)
            {
                double maxSpeed = 0.0;
                foreach (var r in _session.Runners)
                {
                    if (r.CurrentSpeedMps > maxSpeed)
                    {
                        maxSpeed = r.CurrentSpeedMps;
                    }
                }
                float norm = (float)(maxSpeed / Math.Max(1.0, _session.Track.EffectiveBaseSpeedMps));
                _audio.PlayHoofbeat(norm);
                _hoofTimer = Mathf.Clamp(0.32 / Math.Max(0.6f, norm), 0.14, 0.36);
            }

            if (_session.Phase == RacePhase.Finished && !_summaryShown)
            {
                _summaryShown = true;
                _photoFinishBtn.Visible = true;
                _audio.PlayFinishBellAndCheer();
                _hoverPopup.HidePopup();
                UpdateStatusBar();
                _overlays.ShowSummary(
                    _session.BuildSummary(),
                    () => _trackCanvas.StartPhotoFinishReplay(),
                    StartOrRestartRace,
                    ShowMainMenu);
            }
        }

        UpdateStatusBar();
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo)
        {
            return;
        }

        // Atajos de zoom global (Ctrl++, Ctrl+-, Ctrl+0)
        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Equal or Key.Plus or Key.KpAdd)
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

        // F1 alterna Instrucciones
        if (key.Keycode == Key.F1)
        {
            _hoverPopup.HidePopup();
            _overlays.ShowInstructions();
            GetViewport().SetInputAsHandled();
            return;
        }

        // Esc / P manejan pila de modales o pausa
        if (key.Keycode is Key.Escape or Key.P)
        {
            if (_overlays.HasActiveOverlay)
            {
                _overlays.Pop();
                if (!_overlays.HasActiveOverlay)
                {
                    _paused = false;
                    _pauseBtn.Text = "Pausa";
                }
            }
            else if (_session != null)
            {
                OpenPauseSettings();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (_overlays.HasActiveOverlay)
        {
            return;
        }

        if (key.Keycode == Key.Space)
        {
            if (_session == null)
            {
                ShowMainMenu();
            }
            else if (_session.Phase == RacePhase.Finished)
            {
                StartOrRestartRace();
            }
            else if (_session.Mode == RaceMode.GrandPrixTactico)
            {
                TryTriggerSprint();
            }
            GetViewport().SetInputAsHandled();
            return;
        }

        if (key.Keycode == Key.R && _session != null)
        {
            StartOrRestartRace();
            GetViewport().SetInputAsHandled();
        }
    }

    private void StartTournament(RaceLaunchConfig config)
    {
        _lastLaunchConfig = config;
        _session = new RunHorseSession();
        _session.ConfigureTournament(
            mode: config.Mode,
            format: config.Format,
            track: config.Track,
            laneCount: config.LaneCount,
            players: config.Players.Count > 0 ? config.Players : null,
            customHorseNames: config.CustomHorseNames);

        LaunchNextRace();
    }

    private void StartOrRestartRace()
    {
        if (_session == null)
        {
            if (_lastLaunchConfig != null)
            {
                StartTournament(_lastLaunchConfig);
            }
            else
            {
                ShowMainMenu();
            }
            return;
        }

        LaunchNextRace();
    }

    private void LaunchNextRace()
    {
        if (_session == null)
        {
            return;
        }

        _paused = false;
        _summaryShown = false;
        _hoofTimer = 0.28;
        _pauseBtn.Text = "Pausa";
        _photoFinishBtn.Visible = false;
        _photoFinishBtn.Text = "🎞 Foto-Finish 0.5x";
        _hoverPopup.HidePopup();

        _session.StartNextRace();
        _trackCanvas.AttachSession(_session);
        _sidebar.AttachSession(_session);
        _audio.PlayBugleFanfare();
        _audio.PlayGateClang();
        UpdateStatusBar();
    }

    private void OnHorseSelected(string horseId)
    {
        if (_session == null)
        {
            return;
        }

        _session.SelectHorse(horseId);
        _audio.PlaySelect();
        _trackCanvas.QueueRedraw();
    }

    private void TryTriggerSprint()
    {
        if (_session == null || _paused || _overlays.HasActiveOverlay)
        {
            return;
        }

        if (_session.TriggerSprint())
        {
            _audio.PlaySprintCue();
        }
    }

    private void TogglePhotoFinishReplay()
    {
        if (_trackCanvas.IsReplayActive)
        {
            _trackCanvas.StopPhotoFinishReplay();
        }
        else
        {
            _trackCanvas.StartPhotoFinishReplay();
        }
    }

    private void OnReplayStateChanged(bool active)
    {
        _photoFinishBtn.Text = active ? "⏹ Detener Replay" : "🎞 Foto-Finish 0.5x";
    }

    private void TogglePause()
    {
        if (_session == null)
        {
            return;
        }

        _paused = !_paused;
        _pauseBtn.Text = _paused ? "Reanudar" : "Pausa";
        UpdateStatusBar();
    }

    private void ShowMainMenu()
    {
        _hoverPopup.HidePopup();
        _paused = true;
        _overlays.ShowMainMenu(
            _uiScale,
            scale => ApplyUiScale(scale),
            StartTournament,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits());
    }

    private void OpenPauseSettings()
    {
        _hoverPopup.HidePopup();
        _paused = true;
        _pauseBtn.Text = "Reanudar";
        _overlays.ShowPauseSettings(
            _paletteId,
            _uiScale,
            _settings.ReducedMotion,
            _audio.Muted,
            ApplyPalette,
            scale => ApplyUiScale(scale),
            rm =>
            {
                _settings.ReducedMotion = rm;
                _trackCanvas.ReducedMotion = rm;
                _sidebar.ReducedMotion = rm;
                _settings.Save();
            },
            muted =>
            {
                _audio.Muted = muted;
                _settings.Muted = muted;
                _settings.Save();
            },
            () => { _paused = false; _pauseBtn.Text = "Pausa"; },
            StartOrRestartRace,
            () => _overlays.ShowInstructions(),
            () => _overlays.ShowCredits(),
            ShowMainMenu);
    }

    private void UpdateStatusBar()
    {
        if (_session == null)
        {
            _topStatus.Text = "RUN HORSE v1.0.0 · HIPÓDROMO TÁCTICO";
            return;
        }

        string phaseText = _paused
            ? "PAUSA"
            : _trackCanvas.IsReplayActive
                ? "FOTO-FINISH 0.5x"
                : _session.Phase switch
                {
                    RacePhase.Opening => "LARGADA",
                    RacePhase.MidRace => "MITAD DE CARRERA",
                    RacePhase.FinalStretch => "RECTA FINAL",
                    RacePhase.Finished => "FINALIZADA",
                    _ => "PREPARANDO"
                };

        _topStatus.Text = $"{_session.ModeLabel} · {_session.Track.DisplaySummary} · {phaseText}";
        _nextRaceBtn.Text = _session.Phase == RacePhase.Finished && !_session.IsCupComplete
            ? $"🏁 Siguiente ({_session.CurrentRaceNumber + 1}/{_session.TotalRacesInFormat})"
            : "🏁 Nueva (R)";
    }

    private void UpdateSidebarWidth()
    {
        float vpWidth = GetViewportRect().Size.X;
        float targetWidth = Math.Min(DefaultSidebarWidth, Math.Max(250f, vpWidth * 0.34f));
        _sidebar.CustomMinimumSize = new GodotVec2(targetWidth, 0);
        _trackCanvas.QueueRedraw();
    }

    private void ApplyUiScale(float scale, bool save = true)
    {
        _uiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        var root = GetTree()?.Root;
        if (root != null)
        {
            root.ContentScaleFactor = _uiScale;
        }
        _zoomCycleBtn.Text = $"Zoom {(int)MathF.Round(_uiScale * 100f)}%";
        UpdateSidebarWidth();
        if (save)
        {
            _settings.UiScale = _uiScale;
            _settings.Save();
        }
    }

    private void StepUiScale(float delta) => ApplyUiScale(_uiScale + delta);

    private void CycleUiScale()
    {
        float next = _uiScale >= 2.0f ? 1.0f : _uiScale + 0.25f;
        ApplyUiScale(next);
    }

    private void ApplyPalette(GamePaletteId id)
    {
        _paletteId = id;
        _palette = GameTheme.Get(id);
        _settings.PaletteId = id;
        _settings.Save();

        Theme = GameTheme.BuildGodotTheme(_palette);
        _trackCanvas.ApplyPalette(_palette);
        _sidebar.ApplyPalette(_palette);
        _hoverPopup.ApplyPalette(_palette);
        _overlays.ApplyPalette(_palette);
    }
}
