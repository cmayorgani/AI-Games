using System;
using System.Collections.Generic;
using global::Godot;
using Pong.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Pong.Godot;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private PongPalette _palette = GameTheme.CrtRetroClasico;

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
    public void ApplyPalette(PongPalette palette) => _palette = palette;

    public void Pop()
    {
        if (_stack.Count == 0) return;

        var top = _stack.Pop();
        if (ReferenceEquals(top, _instructionsOverlay))
        {
            _instructionsOverlay = null;
        }
        top.QueueFree();

        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), true);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, true);
            MouseFilter = MouseFilterEnum.Ignore;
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
            SetSubtreeInteractive(_gameRoot, true);
        }
        MouseFilter = MouseFilterEnum.Ignore;
    }

    private void Push(Control overlay)
    {
        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), false);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, false);
        }

        _stack.Push(overlay);
        MouseFilter = MouseFilterEnum.Stop;
        AddChild(overlay);
    }

    private static void SetSubtreeInteractive(Control root, bool interactive)
    {
        root.ProcessMode = interactive ? ProcessModeEnum.Inherit : ProcessModeEnum.Disabled;
    }

    private (Control Root, VBoxContainer Card) CreateBackdropCard(float minWidth, float minHeight)
    {
        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop,
            FocusMode = FocusModeEnum.None
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None
        };
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(minWidth, minHeight),
            MouseFilter = MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 22));
        center.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 12);
        panel.AddChild(vbox);

        return (backdrop, vbox);
    }

    private Label MakeHeading(string text, int fontSize = 28)
    {
        var lbl = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", _palette.Accent);
        return lbl;
    }

    private Label MakeSubtitle(string text, int fontSize = 15)
    {
        var lbl = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        lbl.AddThemeColorOverride("font_color", _palette.TextMuted);
        return lbl;
    }

    private Button MakeButton(string text, Action onClick, bool accent = false)
    {
        var btn = new Button
        {
            Text = text,
            CustomMinimumSize = new GodotVec2(0, 42)
        };
        if (accent)
        {
            btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent.Darkened(0.68f), _palette.Accent, 2, 6, 10));
            btn.AddThemeColorOverride("font_color", _palette.TextPrimary);
        }
        btn.Pressed += onClick;
        return btn;
    }

    public void ShowMainMenu(
        PongConfig currentConfig,
        PongPaletteId currentPalette,
        float currentZoom,
        bool reducedMotion,
        bool muted,
        Action<PongConfig> onStart,
        Action<PongPaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        PongConfig draft = currentConfig;

        var (root, box) = CreateBackdropCard(560, 520);
        box.AddChild(MakeHeading("PONG — DUELO ARCADE", 34));
        box.AddChild(MakeSubtitle("Física 120 Hz · Efecto English · 4 Niveles de IA · 4 Modificadores Arcade"));

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 14);
        grid.AddThemeConstantOverride("v_separation", 10);
        box.AddChild(grid);

        // Mode
        grid.AddChild(new Label { Text = "Modo de juego:" });
        var modeOpt = new OptionButton();
        modeOpt.AddItem("1P vs IA", (int)PongMode.OnePlayerVsAi);
        modeOpt.AddItem("2P Local (W/S y ↑/↓)", (int)PongMode.TwoPlayersLocal);
        modeOpt.Select((int)draft.Mode);
        grid.AddChild(modeOpt);

        // AI Difficulty
        var diffLabel = new Label { Text = "Dificultad IA:" };
        grid.AddChild(diffLabel);
        var diffOpt = new OptionButton();
        diffOpt.AddItem("Fácil", (int)AiDifficulty.Facil);
        diffOpt.AddItem("Normal", (int)AiDifficulty.Normal);
        diffOpt.AddItem("Difícil", (int)AiDifficulty.Dificil);
        diffOpt.AddItem("Maestro", (int)AiDifficulty.Maestro);
        diffOpt.Select((int)draft.Difficulty);
        diffOpt.Disabled = draft.Mode == PongMode.TwoPlayersLocal;
        grid.AddChild(diffOpt);

        modeOpt.ItemSelected += idx =>
        {
            draft = draft with { Mode = (PongMode)modeOpt.GetItemId((int)idx) };
            diffOpt.Disabled = draft.Mode == PongMode.TwoPlayersLocal;
        };
        diffOpt.ItemSelected += idx =>
        {
            draft = draft with { Difficulty = (AiDifficulty)diffOpt.GetItemId((int)idx) };
        };

        // Score Target
        grid.AddChild(new Label { Text = "Objetivo de puntaje:" });
        var scoreOpt = new OptionButton();
        int selectedScoreIdx = 1;
        for (int i = 0; i < PongConfig.AllowedTargetScores.Length; i++)
        {
            int pts = PongConfig.AllowedTargetScores[i];
            scoreOpt.AddItem($"{pts} puntos", pts);
            if (pts == draft.TargetScore)
            {
                selectedScoreIdx = i;
            }
        }
        scoreOpt.Select(selectedScoreIdx);
        scoreOpt.ItemSelected += idx =>
        {
            draft = draft with { TargetScore = scoreOpt.GetItemId((int)idx) };
        };
        grid.AddChild(scoreOpt);

        // Modifier
        grid.AddChild(new Label { Text = "Modificador arcade:" });
        var modOpt = new OptionButton();
        modOpt.AddItem("Clásico Puro", (int)PongModifier.ClasicoPuro);
        modOpt.AddItem("Bumpers Centrales", (int)PongModifier.BumpersCentrales);
        modOpt.AddItem("Multibola Rally (8 golpes)", (int)PongModifier.MultibolaRally);
        modOpt.AddItem("Palas Encogibles", (int)PongModifier.PalasEncogibles);
        modOpt.AddItem("Paredes Portal", (int)PongModifier.ParedesPortal);
        modOpt.Select((int)draft.Modifier);
        modOpt.ItemSelected += idx =>
        {
            draft = draft with { Modifier = (PongModifier)modOpt.GetItemId((int)idx) };
        };
        grid.AddChild(modOpt);

        // Palette
        grid.AddChild(new Label { Text = "Paleta visual:" });
        var palOpt = new OptionButton();
        palOpt.AddItem(GameTheme.CrtRetroClasico.Name, (int)PongPaletteId.CrtRetroClasico);
        palOpt.AddItem(GameTheme.NeonCianMagenta.Name, (int)PongPaletteId.NeonCianMagenta);
        palOpt.AddItem(GameTheme.AltoContraste.Name, (int)PongPaletteId.AltoContraste);
        palOpt.Select((int)currentPalette);
        palOpt.ItemSelected += idx =>
        {
            var nextPal = (PongPaletteId)palOpt.GetItemId((int)idx);
            onPaletteChanged(nextPal);
        };
        grid.AddChild(palOpt);

        // Zoom controls
        grid.AddChild(new Label { Text = "Zoom interfaz:" });
        var zoomRow = new HBoxContainer();
        zoomRow.AddThemeConstantOverride("separation", 8);
        var zoomValue = new Label
        {
            Text = $"{Mathf.RoundToInt(currentZoom * 100f)}%",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var zoomDown = new Button { Text = "A-" };
        var zoomUp = new Button { Text = "A+" };
        float localZoom = currentZoom;
        zoomDown.Pressed += () =>
        {
            localZoom = Mathf.Clamp(localZoom - 0.25f, 1.0f, 2.0f);
            zoomValue.Text = $"{Mathf.RoundToInt(localZoom * 100f)}%";
            onZoomChanged(localZoom);
        };
        zoomUp.Pressed += () =>
        {
            localZoom = Mathf.Clamp(localZoom + 0.25f, 1.0f, 2.0f);
            zoomValue.Text = $"{Mathf.RoundToInt(localZoom * 100f)}%";
            onZoomChanged(localZoom);
        };
        zoomRow.AddChild(zoomDown);
        zoomRow.AddChild(zoomValue);
        zoomRow.AddChild(zoomUp);
        grid.AddChild(zoomRow);

        // Accessibility toggles
        var checksRow = new HBoxContainer();
        checksRow.AddThemeConstantOverride("separation", 18);
        var reducedCheck = new CheckBox
        {
            Text = "Reducir movimiento",
            ButtonPressed = reducedMotion
        };
        reducedCheck.Toggled += pressed => onReducedMotionChanged(pressed);
        var muteCheck = new CheckBox
        {
            Text = "Silenciar audio (M)",
            ButtonPressed = muted
        };
        muteCheck.Toggled += pressed => onMutedChanged(pressed);
        checksRow.AddChild(reducedCheck);
        checksRow.AddChild(muteCheck);
        box.AddChild(checksRow);

        // Primary actions
        box.AddChild(MakeButton("INICIAR PARTIDA", () => onStart(draft), accent: true));

        var footerRow = new HBoxContainer();
        footerRow.AddThemeConstantOverride("separation", 10);
        var helpBtn = MakeButton("Instrucciones (F1)", onInstructions);
        helpBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var creditsBtn = MakeButton("Créditos", onCredits);
        creditsBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var quitBtn = MakeButton("Salir", onQuit);
        quitBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        footerRow.AddChild(helpBtn);
        footerRow.AddChild(creditsBtn);
        footerRow.AddChild(quitBtn);
        box.AddChild(footerRow);

        Push(root);
    }

    public void ShowPauseSettings(
        PongPaletteId currentPalette,
        float currentZoom,
        bool reducedMotion,
        bool muted,
        Action onResume,
        Action onRestart,
        Action onMainMenu,
        Action<PongPaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onInstructions,
        Action onCredits)
    {
        var (root, box) = CreateBackdropCard(460, 390);
        box.AddChild(MakeHeading("PAUSA Y AJUSTES", 26));

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 10);
        box.AddChild(grid);

        grid.AddChild(new Label { Text = "Paleta:" });
        var palOpt = new OptionButton();
        palOpt.AddItem(GameTheme.CrtRetroClasico.Name, (int)PongPaletteId.CrtRetroClasico);
        palOpt.AddItem(GameTheme.NeonCianMagenta.Name, (int)PongPaletteId.NeonCianMagenta);
        palOpt.AddItem(GameTheme.AltoContraste.Name, (int)PongPaletteId.AltoContraste);
        palOpt.Select((int)currentPalette);
        palOpt.ItemSelected += idx => onPaletteChanged((PongPaletteId)palOpt.GetItemId((int)idx));
        grid.AddChild(palOpt);

        grid.AddChild(new Label { Text = "Zoom:" });
        var zoomRow = new HBoxContainer();
        zoomRow.AddThemeConstantOverride("separation", 8);
        float localZoom = currentZoom;
        var zoomLbl = new Label
        {
            Text = $"{Mathf.RoundToInt(localZoom * 100f)}%",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var zMinus = new Button { Text = "A-" };
        var zPlus = new Button { Text = "A+" };
        zMinus.Pressed += () =>
        {
            localZoom = Mathf.Clamp(localZoom - 0.25f, 1.0f, 2.0f);
            zoomLbl.Text = $"{Mathf.RoundToInt(localZoom * 100f)}%";
            onZoomChanged(localZoom);
        };
        zPlus.Pressed += () =>
        {
            localZoom = Mathf.Clamp(localZoom + 0.25f, 1.0f, 2.0f);
            zoomLbl.Text = $"{Mathf.RoundToInt(localZoom * 100f)}%";
            onZoomChanged(localZoom);
        };
        zoomRow.AddChild(zMinus);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zPlus);
        grid.AddChild(zoomRow);

        var reducedCheck = new CheckBox
        {
            Text = "Reducir movimiento (sin estelas ni chispas)",
            ButtonPressed = reducedMotion
        };
        reducedCheck.Toggled += pressed => onReducedMotionChanged(pressed);
        box.AddChild(reducedCheck);

        var muteCheck = new CheckBox
        {
            Text = "Silenciar audio (M)",
            ButtonPressed = muted
        };
        muteCheck.Toggled += pressed => onMutedChanged(pressed);
        box.AddChild(muteCheck);

        box.AddChild(MakeButton("Reanudar (Esc / P)", onResume, accent: true));

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        var restartBtn = MakeButton("Reiniciar (R)", onRestart);
        restartBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var menuBtn = MakeButton("Menú principal", onMainMenu);
        menuBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row.AddChild(restartBtn);
        row.AddChild(menuBtn);
        box.AddChild(row);

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 10);
        var helpBtn = MakeButton("Instrucciones (F1)", onInstructions);
        helpBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var creditsBtn = MakeButton("Créditos", onCredits);
        creditsBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        row2.AddChild(helpBtn);
        row2.AddChild(creditsBtn);
        box.AddChild(row2);

        Push(root);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            Pop();
            return;
        }

        var (root, box) = CreateBackdropCard(600, 440);
        box.AddChild(MakeHeading("INSTRUCCIONES Y CONTROLES", 24));

        var body = new RichTextLabel
        {
            FitContent = true,
            ScrollActive = true,
            CustomMinimumSize = new GodotVec2(540, 290),
            Text =
                "CONTROLES:\n" +
                "• 1P vs IA: W / S o Flechas ↑ / ↓ mueven tu paleta (izquierda).\n" +
                "• 2P Local: Jugador 1 usa W / S (izquierda). Jugador 2 usa ↑ / ↓ (derecha).\n\n" +
                "FÍSICA Y EFECTO ENGLISH:\n" +
                "• Rebote continuo hasta ±60° según el punto de impacto en la paleta.\n" +
                "• Si mueves la paleta al golpear, imprimes efecto (spin) que curva la bola en vuelo.\n" +
                "• Cada golpe del rally aumenta la velocidad hasta un tope seguro.\n" +
                "• Tras cada punto hay una pausa de saque de 0.9 s (±18°) hacia quien concedió el punto.\n\n" +
                "MODIFICADORES ARCADE:\n" +
                "• Clásico Puro: reglas tradicionales de duelo.\n" +
                "• Bumpers Centrales: 2 obstáculos circulares elásticos en la línea media.\n" +
                "• Multibola Rally: al alcanzar 8 golpes seguidos entra una segunda bola.\n" +
                "• Palas Encogibles: las palas se reducen progresivamente (con mínimo seguro).\n" +
                "• Paredes Portal: bordes superior e inferior conectan verticalmente.\n\n" +
                "ATAJOS GLOBALES:\n" +
                "• F1 o botón ?: Mostrar/ocultar esta ayuda   • P / Esc: Pausa y ajustes\n" +
                "• Ctrl++ / Ctrl+- / Ctrl+0: Zoom 100%–200%   • M: Silenciar audio   • R: Revancha rápida"
        };
        box.AddChild(body);

        box.AddChild(MakeButton("Cerrar (F1 / Esc)", Pop, accent: true));
        _instructionsOverlay = root;
        Push(root);
    }

    public void ShowCredits()
    {
        var (root, box) = CreateBackdropCard(520, 310);
        box.AddChild(MakeHeading("CRÉDITOS", 26));

        var info = new Label
        {
            Text =
                "Pong — Duelo Arcade v1.0.0\n\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Herramientas:\n" +
                "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        box.AddChild(info);

        box.AddChild(MakeButton("Cerrar", Pop, accent: true));
        Push(root);
    }

    public void ShowSummary(PongSummary summary, Action onRematch, Action onMainMenu)
    {
        ClearAll();
        var (root, box) = CreateBackdropCard(500, 380);

        string winnerLabel = summary.Winner switch
        {
            PongWinner.Left => summary.Mode == PongMode.OnePlayerVsAi ? "¡VICTORIA JUGADOR 1!" : "¡GANA JUGADOR 1!",
            PongWinner.Right => summary.Mode == PongMode.OnePlayerVsAi ? "GANA LA IA" : "¡GANA JUGADOR 2!",
            _ => "FIN DE PARTIDA"
        };

        box.AddChild(MakeHeading(winnerLabel, 30));
        box.AddChild(MakeSubtitle($"{summary.LeftScore}  —  {summary.RightScore}", 34));

        string stats =
            $"Modo: {(summary.Mode == PongMode.OnePlayerVsAi ? $"1P vs IA ({summary.Difficulty})" : "2P Local")}\n" +
            $"Modificador: {summary.Modifier}   ·   Objetivo: {summary.TargetScore} pts\n" +
            $"Mejor rally: {summary.BestRally} golpes   ·   Golpes totales: {summary.TotalPaddleHits}\n" +
            $"Multibolas activadas: {summary.MultiballActivations}   ·   Duración: {summary.DurationSeconds:0.0} s";

        var statsLbl = new Label
        {
            Text = stats,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        box.AddChild(statsLbl);

        box.AddChild(MakeButton("Revancha rápida (R)", onRematch, accent: true));
        box.AddChild(MakeButton("Menú principal", onMainMenu));

        Push(root);
    }
}
