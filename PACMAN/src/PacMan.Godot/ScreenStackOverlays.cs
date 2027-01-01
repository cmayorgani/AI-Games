using System;
using System.Collections.Generic;
using Godot;
using PacMan.Simulation;
using GodotVec2 = Godot.Vector2;

namespace PacMan.GodotUi;

/// <summary>
/// Pila de modales accesibles con bloqueo de foco/ratón y soporte ScrollContainer.
/// </summary>
public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private PacManPalette _palette = GameTheme.ArcadeClassic1980;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;
    public void ApplyPalette(PacManPalette palette) => _palette = palette;

    public void Pop()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        var top = _stack.Pop();
        if (ReferenceEquals(top, _instructionsOverlay))
        {
            _instructionsOverlay = null;
        }
        top.QueueFree();

        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), true, allowButtonFocus: true);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, true, allowButtonFocus: false);
            MouseFilter = MouseFilterEnum.Ignore;
            GetViewport()?.GuiReleaseFocus();
        }
    }

    public void ClearAll()
    {
        _instructionsOverlay = null;
        while (_stack.Count > 0)
        {
            _stack.Pop().QueueFree();
        }
        if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, true, allowButtonFocus: false);
        }
        MouseFilter = MouseFilterEnum.Ignore;
        GetViewport()?.GuiReleaseFocus();
    }

    public void ShowMainMenu(
        string selectedMazeId,
        int highScore,
        bool showAiTargets,
        float currentUiScale,
        Action<string> onSelectMaze,
        Action<bool> onToggleAiTargets,
        Action<float> onUiScaleChanged,
        Action onStartGame,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (_, card) = CreateModal("PAC-MAN — LABERINTO ARCADE v1.0.0", 720, out _);

        var sub = new Label
        {
            Text = $"Elige un laberinto 28×31 y domina la IA clásica de 1980 · Récord: {highScore:N0} pts",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        sub.AddThemeColorOverride("font_color", _palette.TextMuted);
        card.AddChild(sub);

        var mazeGrid = new GridContainer { Columns = Size.X >= 840f ? 2 : 1 };
        mazeGrid.AddThemeConstantOverride("h_separation", 8);
        mazeGrid.AddThemeConstantOverride("v_separation", 8);
        card.AddChild(mazeGrid);

        var mazeButtons = new Dictionary<string, Button>(StringComparer.OrdinalIgnoreCase);
        string currentMazeId = selectedMazeId;

        void RefreshMazeSelectionStyles()
        {
            foreach (var (id, btn) in mazeButtons)
            {
                bool active = string.Equals(id, currentMazeId, StringComparison.OrdinalIgnoreCase);
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(
                    active ? _palette.SurfaceElevated.Lightened(0.10f) : _palette.SurfaceElevated,
                    active ? _palette.Primary : _palette.Border,
                    active ? 2 : 1,
                    8,
                    12,
                    10));
            }
        }

        foreach (var maze in MazeCatalog.All)
        {
            var btn = new Button
            {
                Text = $"{maze.Name}\n{maze.TotalDots} bolas · {maze.TotalEnergizers} energizers · {maze.TunnelRows.Count} túnel(es)\n{maze.Subtitle}",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new GodotVec2(240, 72),
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                Alignment = HorizontalAlignment.Left
            };
            string mazeId = maze.Id;
            btn.Pressed += () =>
            {
                currentMazeId = mazeId;
                onSelectMaze(mazeId);
                RefreshMazeSelectionStyles();
            };
            mazeButtons[mazeId] = btn;
            mazeGrid.AddChild(btn);
        }
        RefreshMazeSelectionStyles();

        // Toggle de overlay de IA
        var aiCheck = new CheckBox
        {
            Text = "Mostrar objetivos de IA en vivo (líneas hacia metas de Blinky/Pinky/Inky/Clyde) [T]",
            ButtonPressed = showAiTargets
        };
        aiCheck.Toggled += pressed => onToggleAiTargets(pressed);
        card.AddChild(aiCheck);

        // Fila de zoom global
        card.AddChild(BuildZoomRow(currentUiScale, onUiScaleChanged));

        // Acciones principales
        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 6);
        card.AddChild(actions);

        var startBtn = new Button
        {
            Text = "▶  INICIAR PARTIDA",
            CustomMinimumSize = new GodotVec2(210, 44)
        };
        ApplyPrimaryButtonStyle(startBtn, 16, 10);
        startBtn.Pressed += () =>
        {
            ClearAll();
            onStartGame();
        };
        actions.AddChild(startBtn);

        var helpBtn = new Button { Text = "Instrucciones (F1)", CustomMinimumSize = new GodotVec2(170, 44) };
        helpBtn.Pressed += onShowInstructions;
        actions.AddChild(helpBtn);

        var creditsBtn = new Button { Text = "Créditos", CustomMinimumSize = new GodotVec2(120, 44) };
        creditsBtn.Pressed += onShowCredits;
        actions.AddChild(creditsBtn);

        startBtn.CallDeferred(Control.MethodName.GrabFocus);
    }

    public void ShowPauseSettings(
        PacManPaletteId currentPalette,
        bool showAiTargets,
        bool reducedMotion,
        bool muted,
        float currentUiScale,
        Action<PacManPaletteId> onPaletteChanged,
        Action<bool> onToggleAiTargets,
        Action<bool> onToggleReducedMotion,
        Action<bool> onToggleMuted,
        Action<float> onUiScaleChanged,
        Action onResume,
        Action onRestart,
        Action onMainMenu)
    {
        var (_, card) = CreateModal("PAUSA Y AJUSTES", 560, out _);

        var paletteLabel = new Label { Text = "Paleta de color accesible:" };
        paletteLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
        card.AddChild(paletteLabel);

        var paletteRow = new HFlowContainer();
        paletteRow.AddThemeConstantOverride("h_separation", 6);
        paletteRow.AddThemeConstantOverride("v_separation", 6);
        card.AddChild(paletteRow);

        foreach (PacManPaletteId pid in Enum.GetValues(typeof(PacManPaletteId)))
        {
            var p = GameTheme.Get(pid);
            var btn = new Button
            {
                Text = pid == currentPalette ? $"● {p.Name}" : p.Name,
                CustomMinimumSize = new GodotVec2(150, 36)
            };
            PacManPaletteId captured = pid;
            btn.Pressed += () => onPaletteChanged(captured);
            paletteRow.AddChild(btn);
        }

        var aiCheck = new CheckBox
        {
            Text = "Mostrar objetivos de IA en vivo [T]",
            ButtonPressed = showAiTargets
        };
        aiCheck.Toggled += pressed => onToggleAiTargets(pressed);
        card.AddChild(aiCheck);

        var motionCheck = new CheckBox
        {
            Text = "Movimiento reducido (energizers y fantasmas estáticos)",
            ButtonPressed = reducedMotion
        };
        motionCheck.Toggled += pressed => onToggleReducedMotion(pressed);
        card.AddChild(motionCheck);

        var muteCheck = new CheckBox
        {
            Text = "Silenciar audio procedural arcade",
            ButtonPressed = muted
        };
        muteCheck.Toggled += pressed => onToggleMuted(pressed);
        card.AddChild(muteCheck);

        card.AddChild(BuildZoomRow(currentUiScale, onUiScaleChanged));

        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 8);
        actions.AddThemeConstantOverride("v_separation", 6);
        card.AddChild(actions);

        var resumeBtn = new Button { Text = "Reanudar (Esc)", CustomMinimumSize = new GodotVec2(140, 40) };
        ApplyPrimaryButtonStyle(resumeBtn, 12, 8);
        resumeBtn.Pressed += () =>
        {
            Pop();
            onResume();
        };
        actions.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar (R)", CustomMinimumSize = new GodotVec2(130, 40) };
        restartBtn.Pressed += () =>
        {
            ClearAll();
            onRestart();
        };
        actions.AddChild(restartBtn);

        var menuBtn = new Button { Text = "Menú principal", CustomMinimumSize = new GodotVec2(140, 40) };
        menuBtn.Pressed += onMainMenu;
        actions.AddChild(menuBtn);
    }

    public void ShowInstructions()
    {
        var (_, card) = CreateModal("GUÍA E INSTRUCCIONES — PAC-MAN 1980", 720, out var backdrop);
        _instructionsOverlay = backdrop;

        AddSection(card, "Objetivo",
            "Come todas las bolas (10 pts) y los 4 energizers (50 pts) de cada laberinto 28×31 para avanzar de nivel. " +
            "Recibes una vida extra al alcanzar 10,000 puntos y aparecen frutas bonus (100 a 5,000 pts) tras comer 70 y 170 bolas.");

        AddSection(card, "Inteligencia Artificial Clásica de los Fantasmas",
            "Los 4 fantasmas deciden su siguiente casilla evaluando 1 paso hacia adelante por distancia euclidiana, " +
            "con desempate clásico Arriba → Izquierda → Abajo → Derecha y prohibición de girar 180° (salvo al cambiar de modo global).\n\n" +
            $"• {GhostAi.GetGhostDescriptionSpanish(GhostId.Blinky)}\n" +
            $"• {GhostAi.GetGhostDescriptionSpanish(GhostId.Pinky)}\n" +
            $"• {GhostAi.GetGhostDescriptionSpanish(GhostId.Inky)}\n" +
            $"• {GhostAi.GetGhostDescriptionSpanish(GhostId.Clyde)}");

        AddSection(card, "Modos Globales, Energizers y Túneles",
            "• Scatter ↔ Chase: las oleadas alternan entre dispersión hacia las esquinas y persecución activa, revirtiendo 180° a los fantasmas.\n" +
            "• Frightened: al comer un energizer, los fantasmas se vuelven azules, más lentos y comestibles en combo 200 → 400 → 800 → 1,600 pts.\n" +
            "• Eaten: un fantasma devorado regresa como solo ojos hacia la puerta de la casa para reaparecer.\n" +
            "• Túneles laterales: teletransportan entre borde izquierdo y derecho, y reducen la velocidad de los fantasmas al 50%.");

        AddSection(card, "Controles y Atajos",
            "• Flechas o WASD: moverse (con búfer de giro para curvas suaves)\n" +
            "• T: activar/desactivar overlay en vivo de objetivos de IA\n" +
            "• P / Esc: pausar y abrir ajustes (o cerrar la ventana superior)\n" +
            "• R: reiniciar nivel actual\n" +
            "• F1: abrir/cerrar esta guía\n" +
            "• Ctrl++ / Ctrl+- / Ctrl+0: aumentar, reducir o restablecer zoom (100%–200%)");

        var closeBtn = new Button { Text = "Cerrar guía (F1 / Esc)", CustomMinimumSize = new GodotVec2(190, 40) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);
    }

    public void ShowCredits()
    {
        var (_, card) = CreateModal("CRÉDITOS — PAC-MAN v1.0.0", 540, out _);

        AddSection(card, "Autoría y Serie",
            "Pac-Man — Laberinto Arcade v1.0.0\n" +
            "Serie: AI-Games Series\n" +
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
            "Licencia: MIT\n" +
            "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)");

        AddSection(card, "Tecnologías y Herramientas",
            "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini");

        var closeBtn = new Button { Text = "Cerrar", CustomMinimumSize = new GodotVec2(140, 38) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);
    }

    public void ShowSummary(
        SessionSummary summary,
        Action onRetry,
        Action onMainMenu)
    {
        ClearAll();
        string title = summary.IsNewHighScore ? "FIN DEL JUEGO — ¡NUEVO RÉCORD!" : "FIN DEL JUEGO — RESUMEN";
        var (_, card) = CreateModal(title, 540, out _);

        var stats = new Label
        {
            Text =
                $"Laberinto: {summary.MazeName} ({summary.MazeId})\n" +
                $"Puntuación final: {summary.Score:N0} pts\n" +
                $"Récord histórico: {summary.HighScore:N0} pts\n" +
                $"Nivel alcanzado: {summary.Level}\n" +
                $"Bolas comidas: {summary.DotsEaten}\n" +
                $"Fantasmas comidos: {summary.GhostsEaten}\n" +
                $"Frutas recogidas: {summary.FruitsEaten}\n" +
                $"Tiempo jugado: {summary.ElapsedSeconds:F1} s\n" +
                $"Semilla determinista: {summary.Seed}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        card.AddChild(stats);

        var actions = new HFlowContainer();
        actions.AddThemeConstantOverride("h_separation", 8);
        card.AddChild(actions);

        var retryBtn = new Button { Text = "Jugar de nuevo (R)", CustomMinimumSize = new GodotVec2(170, 42) };
        ApplyPrimaryButtonStyle(retryBtn, 14, 8);
        retryBtn.Pressed += () =>
        {
            ClearAll();
            onRetry();
        };
        actions.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Elegir laberinto", CustomMinimumSize = new GodotVec2(160, 42) };
        menuBtn.Pressed += onMainMenu;
        actions.AddChild(menuBtn);
    }

    private HFlowContainer BuildZoomRow(float currentUiScale, Action<float> onUiScaleChanged)
    {
        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 6);
        row.AddThemeConstantOverride("v_separation", 4);

        var lbl = new Label { Text = $"Zoom UI ({Mathf.RoundToInt(currentUiScale * 100)}%):" };
        lbl.AddThemeColorOverride("font_color", _palette.TextMuted);
        row.AddChild(lbl);

        foreach (float level in UserSettings.ZoomLevels)
        {
            var btn = new Button
            {
                Text = $"{Mathf.RoundToInt(level * 100)}%",
                CustomMinimumSize = new GodotVec2(64, 32)
            };
            float captured = level;
            if (Math.Abs(level - currentUiScale) < 0.01f)
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Accent, 2, 6, 8, 4));
                btn.AddThemeColorOverride("font_color", _palette.Background);
            }
            btn.Pressed += () =>
            {
                lbl.Text = $"Zoom UI ({Mathf.RoundToInt(captured * 100)}%):";
                onUiScaleChanged(captured);
            };
            row.AddChild(btn);
        }

        return row;
    }

    private void ApplyPrimaryButtonStyle(Button button, int padH, int padV)
    {
        button.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Primary, _palette.Primary, 2, 8, padH, padV));
        button.AddThemeStyleboxOverride("hover", GameTheme.MakeBox(_palette.Primary.Lightened(0.10f), _palette.TextPrimary, 2, 8, padH, padV));
        button.AddThemeStyleboxOverride("focus", GameTheme.MakeBox(_palette.Primary, _palette.Accent, 2, 8, padH, padV));
        button.AddThemeStyleboxOverride("pressed", GameTheme.MakeBox(_palette.Primary.Darkened(0.12f), _palette.TextPrimary, 2, 8, padH, padV));
        button.AddThemeColorOverride("font_color", _palette.Background);
        button.AddThemeColorOverride("font_hover_color", _palette.Background);
        button.AddThemeColorOverride("font_focus_color", _palette.Background);
        button.AddThemeColorOverride("font_pressed_color", _palette.Background);
    }

    private void AddSection(VBoxContainer card, string heading, string body)
    {
        var h = new Label { Text = heading };
        h.AddThemeFontSizeOverride("font_size", 15);
        h.AddThemeColorOverride("font_color", _palette.Primary);
        card.AddChild(h);

        var b = new Label
        {
            Text = body,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        card.AddChild(b);
    }

    private (PanelContainer Panel, VBoxContainer Card) CreateModal(string title, int maxWidth, out Control backdrop)
    {
        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), false, allowButtonFocus: false);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, false, allowButtonFocus: false);
        }

        MouseFilter = MouseFilterEnum.Stop;

        var overlay = new ColorRect
        {
            Color = new Color(0.0f, 0.0f, 0.0f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        overlay.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(overlay);
        backdrop = overlay;

        var scroll = new ScrollContainer
        {
            MouseFilter = MouseFilterEnum.Stop,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        overlay.AddChild(scroll);

        var center = new CenterContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        scroll.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Mathf.Min(maxWidth, Mathf.Max(340f, Size.X - 48f)), 0)
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 12, 20, 18));
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(vbox);

        var titleLbl = new Label
        {
            Text = title,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 20);
        titleLbl.AddThemeColorOverride("font_color", _palette.Primary);
        vbox.AddChild(titleLbl);

        _stack.Push(overlay);
        return (panel, vbox);
    }

    private static void SetSubtreeInteractive(Node node, bool interactive, bool allowButtonFocus = true)
    {
        if (node is Control ctrl)
        {
            if (ctrl is MazeCanvas)
            {
                ctrl.MouseFilter = MouseFilterEnum.Ignore;
                ctrl.FocusMode = FocusModeEnum.None;
            }
            else if (interactive && allowButtonFocus)
            {
                ctrl.FocusMode = ctrl is BaseButton or CheckBox ? FocusModeEnum.All : FocusModeEnum.None;
            }
            else
            {
                ctrl.FocusMode = FocusModeEnum.None;
            }
        }

        foreach (Node child in node.GetChildren())
        {
            SetSubtreeInteractive(child, interactive, allowButtonFocus);
        }
    }
}
