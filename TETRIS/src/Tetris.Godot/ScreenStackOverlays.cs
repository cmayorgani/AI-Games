using System;
using System.Collections.Generic;
using Godot;
using Tetris.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Tetris.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private TetrisPalette _palette = GameTheme.NeonArcade;
    private readonly Stack<(Control Backdrop, bool IsInstructions)> _stack = new();
    private Control? _gameRoot;
    private float _uiScale = 1.0f;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _stack.Peek().IsInstructions;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void AttachGameRoot(Control root) => _gameRoot = root;

    public void ApplyPalette(TetrisPalette palette) => _palette = palette;

    public void SetUiScale(float scale) => _uiScale = Mathf.Clamp(scale, 1.0f, 2.0f);

    public void ClearAll()
    {
        while (_stack.Count > 0)
        {
            var (backdrop, _) = _stack.Pop();
            backdrop.QueueFree();
        }
        UpdateVisibility();
    }

    public void PopTop()
    {
        if (_stack.Count == 0)
        {
            return;
        }
        var (backdrop, _) = _stack.Pop();
        backdrop.QueueFree();
        if (_stack.Count > 0)
        {
            _stack.Peek().Backdrop.Visible = true;
        }
        UpdateVisibility();
    }

    private void PushModal(Control card, bool isInstructions = false)
    {
        if (_stack.Count > 0)
        {
            _stack.Peek().Backdrop.Visible = false;
        }

        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(center);
        center.AddChild(card);

        AddChild(backdrop);
        _stack.Push((backdrop, isInstructions));
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        Visible = _stack.Count > 0;
        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (_gameRoot != null)
        {
            _gameRoot.Modulate = Visible ? new Color(0.55f, 0.55f, 0.6f) : Colors.White;
        }
    }

    private PanelContainer CreateCard(float baseWidth)
    {
        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(baseWidth, 0)
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 18));
        return panel;
    }

    private Label CreateTitle(string text)
    {
        var lbl = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", 24);
        lbl.AddThemeColorOverride("font_color", _palette.Accent);
        return lbl;
    }

    public void ShowMainMenu(
        TetrisMode selectedMode,
        int startLevel,
        TetrisPaletteId paletteId,
        float uiScale,
        bool showGhost,
        bool showPatterns,
        Action<TetrisMode, int> onStart,
        Action<TetrisPaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onGhostChanged,
        Action<bool> onPatternsChanged,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        var card = CreateCard(540f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("TETRIS — BLOQUES TÁCTICOS"));
        var subtitle = new Label
        {
            Text = "v1.0.0 · SRS · 7-Bag · Hold · Ghost · T-Spin · Back-to-Back",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        subtitle.AddThemeColorOverride("font_color", _palette.TextMuted);
        box.AddChild(subtitle);

        TetrisMode mode = selectedMode;
        int lvl = Math.Clamp(startLevel, 1, 15);

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 10);
        modeRow.AddChild(new Label { Text = "Modo:", CustomMinimumSize = new GodotVec2(120, 0) });
        var modeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        modeOpt.AddItem("Maratón (niveles 1–20)", (int)TetrisMode.Maraton);
        modeOpt.AddItem("Sprint 40 Líneas", (int)TetrisMode.Sprint40);
        modeOpt.AddItem("Ultra 2 Minutos", (int)TetrisMode.Ultra2Min);
        modeOpt.AddItem("Versus 2P Local", (int)TetrisMode.Versus2P);
        modeOpt.Selected = (int)mode;
        modeOpt.ItemSelected += idx => mode = (TetrisMode)(int)idx;
        modeRow.AddChild(modeOpt);
        box.AddChild(modeRow);

        var lvlRow = new HBoxContainer();
        lvlRow.AddThemeConstantOverride("separation", 10);
        lvlRow.AddChild(new Label { Text = "Nivel inicial:", CustomMinimumSize = new GodotVec2(120, 0) });
        var lvlSpin = new SpinBox { MinValue = 1, MaxValue = 15, Step = 1, Value = lvl, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        lvlSpin.ValueChanged += v => lvl = (int)v;
        lvlRow.AddChild(lvlSpin);
        box.AddChild(lvlRow);

        var palRow = new HBoxContainer();
        palRow.AddThemeConstantOverride("separation", 10);
        palRow.AddChild(new Label { Text = "Paleta:", CustomMinimumSize = new GodotVec2(120, 0) });
        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palOpt.AddItem("Neón Arcade", (int)TetrisPaletteId.NeonArcade);
        palOpt.AddItem("Game Boy Clásico", (int)TetrisPaletteId.GameBoyClasico);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)TetrisPaletteId.AltoContraste);
        palOpt.Selected = (int)paletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((TetrisPaletteId)(int)idx);
        palRow.AddChild(palOpt);
        box.AddChild(palRow);

        var zoomRow = new HBoxContainer();
        zoomRow.AddThemeConstantOverride("separation", 10);
        zoomRow.AddChild(new Label { Text = "Zoom UI:", CustomMinimumSize = new GodotVec2(120, 0) });
        var zoomLbl = new Label { Text = $"{Mathf.RoundToInt(uiScale * 100f)}%", CustomMinimumSize = new GodotVec2(60, 0) };
        var zoomDown = new Button { Text = "A-" };
        zoomDown.Pressed += () => { uiScale = Mathf.Clamp(uiScale - 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        var zoomUp = new Button { Text = "A+" };
        zoomUp.Pressed += () => { uiScale = Mathf.Clamp(uiScale + 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        zoomRow.AddChild(zoomDown);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zoomUp);
        box.AddChild(zoomRow);

        var ghostChk = new CheckBox { Text = "Mostrar Ghost Piece (sombra de caída)", ButtonPressed = showGhost };
        ghostChk.Toggled += pressed => onGhostChanged(pressed);
        box.AddChild(ghostChk);

        var patChk = new CheckBox { Text = "Patrones geométricos por pieza (accesibilidad)", ButtonPressed = showPatterns };
        patChk.Toggled += pressed => onPatternsChanged(pressed);
        box.AddChild(patChk);

        var playBtn = new Button { Text = "▶ Jugar", CustomMinimumSize = new GodotVec2(0, 48) };
        playBtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
        playBtn.AddThemeColorOverride("font_color", _palette.Bg);
        playBtn.Pressed += () => onStart(mode, lvl);
        box.AddChild(playBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 10);
        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onInstructions;
        bottomRow.AddChild(helpBtn);
        var credBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        credBtn.Pressed += onCredits;
        bottomRow.AddChild(credBtn);
        var quitBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        quitBtn.Pressed += onQuit;
        bottomRow.AddChild(quitBtn);
        box.AddChild(bottomRow);

        PushModal(card);
        playBtn.GrabFocus();
    }

    public void ShowPauseSettings(
        UserSettings settings,
        Action<TetrisPaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onGhostToggled,
        Action<bool> onPatternsToggled,
        Action<bool> onReducedMotionToggled,
        Action<bool> onMutedToggled,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onMainMenu)
    {
        var card = CreateCard(520f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("Pausa y Ajustes"));

        var palRow = new HBoxContainer();
        palRow.AddChild(new Label { Text = "Paleta:", CustomMinimumSize = new GodotVec2(130, 0) });
        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palOpt.AddItem("Neón Arcade", (int)TetrisPaletteId.NeonArcade);
        palOpt.AddItem("Game Boy Clásico", (int)TetrisPaletteId.GameBoyClasico);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)TetrisPaletteId.AltoContraste);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((TetrisPaletteId)(int)idx);
        palRow.AddChild(palOpt);
        box.AddChild(palRow);

        float curScale = settings.UiScale;
        var zoomRow = new HBoxContainer();
        zoomRow.AddChild(new Label { Text = "Zoom UI:", CustomMinimumSize = new GodotVec2(130, 0) });
        var zoomLbl = new Label { Text = $"{Mathf.RoundToInt(curScale * 100f)}%", CustomMinimumSize = new GodotVec2(60, 0) };
        var zDown = new Button { Text = "A-" };
        zDown.Pressed += () => { curScale = Mathf.Clamp(curScale - 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(curScale * 100f)}%"; onZoomChanged(curScale); };
        var zUp = new Button { Text = "A+" };
        zUp.Pressed += () => { curScale = Mathf.Clamp(curScale + 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(curScale * 100f)}%"; onZoomChanged(curScale); };
        zoomRow.AddChild(zDown);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zUp);
        box.AddChild(zoomRow);

        var ghostChk = new CheckBox { Text = "Mostrar Ghost Piece", ButtonPressed = settings.ShowGhost };
        ghostChk.Toggled += pressed => onGhostToggled(pressed);
        box.AddChild(ghostChk);

        var patChk = new CheckBox { Text = "Patrones geométricos por pieza", ButtonPressed = settings.ShowPatterns };
        patChk.Toggled += pressed => onPatternsToggled(pressed);
        box.AddChild(patChk);

        var redChk = new CheckBox { Text = "Movimiento reducido", ButtonPressed = settings.ReducedMotion };
        redChk.Toggled += pressed => onReducedMotionToggled(pressed);
        box.AddChild(redChk);

        var muteChk = new CheckBox { Text = "Silenciar audio (M)", ButtonPressed = settings.Muted };
        muteChk.Toggled += pressed => onMutedToggled(pressed);
        box.AddChild(muteChk);

        var resumeBtn = new Button { Text = "Continuar", CustomMinimumSize = new GodotVec2(0, 42) };
        resumeBtn.Pressed += onResume;
        box.AddChild(resumeBtn);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onInstructions;
        var restartBtn = new Button { Text = "Reiniciar", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        restartBtn.Pressed += onRestart;
        var menuBtn = new Button { Text = "Menú Principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBtn.Pressed += onMainMenu;
        row.AddChild(helpBtn);
        row.AddChild(restartBtn);
        row.AddChild(menuBtn);
        box.AddChild(row);

        PushModal(card);
        resumeBtn.GrabFocus();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            return;
        }
        var card = CreateCard(640f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("Instrucciones — Tetris"));

        var scroll = new ScrollContainer { CustomMinimumSize = new GodotVec2(580, 320) };
        var body = new Label
        {
            Text =
                "MODOS DE JUEGO\n" +
                "• Maratón: sube de nivel cada 10 líneas (niveles 1–20) hasta alcanzar el techo.\n" +
                "• Sprint 40L: completa 40 líneas en el menor tiempo posible.\n" +
                "• Ultra 2 Min: consigue la máxima puntuación en 120 segundos.\n" +
                "• Versus 2P Local: duelo pantalla dividida con envío de filas basura al rival.\n\n" +
                "CONTROLES 1 JUGADOR (CON DAS/ARR)\n" +
                "• ← / →  o  A / D: mover izquierda / derecha.\n" +
                "• ↓  o  S: Soft Drop (+1 pt por celda).\n" +
                "• Espacio: Hard Drop instantáneo (+2 pts por celda).\n" +
                "• ↑, W o X: rotar horario (CW, con SRS wall-kicks).\n" +
                "• Z o Q: rotar antihorario (CCW, con SRS wall-kicks).\n" +
                "• E: giro 180° (con kicks básicos).\n" +
                "• C o Shift: Hold (guardar/intercambiar pieza, 1 vez por turno).\n" +
                "• R: Reinicio rápido al instante (mismo modo y nivel).\n" +
                "• Esc / P: Pausa · F1: Instrucciones · M: Silenciar · Ctrl++/Ctrl+-/Ctrl+0: Zoom.\n\n" +
                "CONTROLES VERSUS 2P LOCAL\n" +
                "• J1 (P1): A/D mover · S soft drop · W rotar CW · Q rotar CCW · E 180° · Espacio hard drop · C hold.\n" +
                "• J2 (P2): ←/→ mover · ↓ soft drop · ↑ rotar CW · K rotar CCW · L 180° · Enter hard drop · Shift hold.\n\n" +
                "ATAQUE VERSUS Y MÉTRICAS\n" +
                "• Double: 1 · Triple: 2 · Tetris: 4 · T-Spin S/D/T: 2/4/6 · B2B: +1 · Combo bonus.\n" +
                "• El ataque cancela basura pendiente antes de enviarse. La barra roja muestra la basura entrante.\n" +
                "• PPS (piezas por segundo) y APM (ataque por minuto) visibles en tiempo real.\n\n" +
                "PUNTUACIÓN GUIDELINE\n" +
                "• Single: 100×Nivel · Double: 300×Nivel · Triple: 500×Nivel · Tetris (4 líneas): 800×Nivel.\n" +
                "• T-Spin (regla de 3 esquinas): 400 / 800 / 1200 / 1600×Nivel.\n" +
                "• Back-to-Back: ×1.5 al encadenar Tetrises o T-Spins.\n" +
                "• Combo: +50×combo×Nivel · Perfect Clear: +1800×Nivel.\n\n" +
                "ACCESIBILIDAD\n" +
                "• 3 paletas (incluyendo Alto Contraste), patrones geométricos distintos por tetrominó, Ghost Piece opcional, Movimiento Reducido y Zoom global 100%–200%.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(560, 0)
        };
        scroll.AddChild(body);
        box.AddChild(scroll);

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += PopTop;
        box.AddChild(closeBtn);

        PushModal(card, isInstructions: true);
        closeBtn.GrabFocus();
    }

    public void ShowCredits()
    {
        var card = CreateCard(540f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("Créditos y Herramientas"));

        var info = new Label
        {
            Text =
                "Tetris — Bloques Tácticos v1.0.0\n" +
                "Serie AI-Games (#15)\n\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: GNU GPLv3 (GPL-3.0)\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (GPL-3.0)\n\n" +
                "Herramientas:\n" +
                "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        box.AddChild(info);

        var closeBtn = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += PopTop;
        box.AddChild(closeBtn);

        PushModal(card);
        closeBtn.GrabFocus();
    }

    public void ShowSummary(TetrisSummary summary, Action onRestart, Action onMainMenu)
    {
        ClearAll();
        var card = CreateCard(520f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        box.AddChild(CreateTitle(summary.IsVictory ? "¡Misión Completada!" : "Fin de Partida"));

        string modeText = summary.Mode switch
        {
            TetrisMode.Sprint40 => "Sprint 40L",
            TetrisMode.Ultra2Min => "Ultra 2 Min",
            _ => "Maratón"
        };
        var stats = new Label
        {
            Text =
                $"Motivo: {summary.EndReason}\n" +
                $"Modo: {modeText} · Nivel: {summary.LevelReached}\n" +
                $"Puntuación final: {summary.FinalScore:N0}\n" +
                $"Líneas: {summary.LinesCleared} · Tiempo: {summary.ElapsedSeconds:0.0}s\n" +
                $"Piezas: {summary.PiecesPlaced} · PPS: {summary.PiecesPerSecond:0.00} · APM: {summary.AttackPerMinute:0.0}\n" +
                $"Tetrises: {summary.Tetrises} · T-Spins: {summary.TSpins}\n" +
                $"Combo máx: x{summary.MaxCombo + 1} · Perfect Clears: {summary.PerfectClears}",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        box.AddChild(stats);

        var retryBtn = new Button { Text = "↻ Jugar de Nuevo", CustomMinimumSize = new GodotVec2(0, 44) };
        retryBtn.Pressed += onRestart;
        box.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Menú Principal", CustomMinimumSize = new GodotVec2(0, 40) };
        menuBtn.Pressed += onMainMenu;
        box.AddChild(menuBtn);

        PushModal(card);
        retryBtn.GrabFocus();
    }

    public void ShowVersusSummary(TetrisSummary p1, TetrisSummary p2, Action onRestart, Action onMainMenu)
    {
        ClearAll();
        var card = CreateCard(580f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        string title = p1.IsVictory && !p2.IsVictory
            ? "¡Gana Jugador 1 (J1)!"
            : p2.IsVictory && !p1.IsVictory
                ? "¡Gana Jugador 2 (J2)!"
                : "¡Empate!";
        box.AddChild(CreateTitle(title));

        var cols = new HBoxContainer();
        cols.AddThemeConstantOverride("separation", 20);
        var p1Lbl = new Label
        {
            Text =
                $"JUGADOR 1\n" +
                $"Puntos: {p1.FinalScore:N0}\n" +
                $"Líneas: {p1.LinesCleared}\n" +
                $"Ataque: {p1.AttackSent}\n" +
                $"PPS: {p1.PiecesPerSecond:0.00}\n" +
                $"APM: {p1.AttackPerMinute:0.0}",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        var p2Lbl = new Label
        {
            Text =
                $"JUGADOR 2\n" +
                $"Puntos: {p2.FinalScore:N0}\n" +
                $"Líneas: {p2.LinesCleared}\n" +
                $"Ataque: {p2.AttackSent}\n" +
                $"PPS: {p2.PiecesPerSecond:0.00}\n" +
                $"APM: {p2.AttackPerMinute:0.0}",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        cols.AddChild(p1Lbl);
        cols.AddChild(p2Lbl);
        box.AddChild(cols);

        var retryBtn = new Button { Text = "↻ Revancha", CustomMinimumSize = new GodotVec2(0, 44) };
        retryBtn.Pressed += onRestart;
        box.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Menú Principal", CustomMinimumSize = new GodotVec2(0, 40) };
        menuBtn.Pressed += onMainMenu;
        box.AddChild(menuBtn);

        PushModal(card);
        retryBtn.GrabFocus();
    }
}
