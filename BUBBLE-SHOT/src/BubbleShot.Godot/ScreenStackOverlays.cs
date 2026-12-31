using System;
using System.Collections.Generic;
using BubbleShot.Simulation;
using Godot;

namespace BubbleShot.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private ColorRect _backdrop = null!;
    private CenterContainer _center = null!;
    private Control? _gameRoot;
    private BubblePalette _palette = GameTheme.NeonCristal;
    private Control? _instructionsPanel;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _instructionsPanel != null && _stack.Peek() == _instructionsPanel;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;

        _backdrop = new ColorRect
        {
            Color = new Color(0.02f, 0.04f, 0.08f, 0.72f),
            Visible = false,
            MouseFilter = MouseFilterEnum.Stop
        };
        _backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        _center = new CenterContainer
        {
            Visible = false,
            MouseFilter = MouseFilterEnum.Ignore
        };
        _center.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_center);
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;

    public void ApplyPalette(BubblePalette palette)
    {
        _palette = palette;
        if (_backdrop != null)
        {
            _backdrop.Color = palette.Id == BubblePaletteId.AltoContraste
                ? new Color(0f, 0f, 0f, 0.85f)
                : new Color(0.02f, 0.04f, 0.09f, 0.74f);
        }
    }

    public void ClearAll()
    {
        while (_stack.Count > 0)
        {
            Control top = _stack.Pop();
            top.QueueFree();
        }
        _instructionsPanel = null;
        UpdateVisibility();
    }

    public void PopTop()
    {
        if (_stack.Count == 0)
        {
            return;
        }

        Control top = _stack.Pop();
        if (top == _instructionsPanel)
        {
            _instructionsPanel = null;
        }
        top.QueueFree();
        UpdateVisibility();
    }

    private void PushModal(Control panel, bool isInstructions = false)
    {
        foreach (Control existing in _stack)
        {
            existing.Visible = false;
        }

        _center.AddChild(panel);
        _stack.Push(panel);
        if (isInstructions)
        {
            _instructionsPanel = panel;
        }
        UpdateVisibility();
    }

    private void UpdateVisibility()
    {
        bool active = _stack.Count > 0;
        _backdrop.Visible = active;
        _center.Visible = active;
        MouseFilter = active ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;

        if (_stack.Count > 0)
        {
            _stack.Peek().Visible = true;
        }

        if (_gameRoot != null)
        {
            _gameRoot.ProcessMode = ProcessModeEnum.Inherit;
        }
    }

    private PanelContainer CreateCard(float minWidth = 540f)
    {
        var card = new PanelContainer
        {
            CustomMinimumSize = new Vector2(minWidth, 0f)
        };
        card.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Accent, 2, 12, 22));
        return card;
    }

    private Label CreateTitle(string text)
    {
        var lbl = new Label
        {
            Text = text,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        lbl.AddThemeFontSizeOverride("font_size", 28);
        lbl.AddThemeColorOverride("font_color", _palette.Accent);
        return lbl;
    }

    public void ShowMainMenu(
        BubbleShotMode selectedMode,
        int selectedLevel,
        AimGuideMode selectedGuide,
        BubblePaletteId paletteId,
        float uiScale,
        Action<BubbleShotMode, int> onStart,
        Action<AimGuideMode> onGuideChanged,
        Action<BubblePaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        var card = CreateCard(640f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        box.AddChild(CreateTitle("Bubble Shot — Cañón Arcade"));
        var sub = new Label
        {
            Text = "20 Niveles Puzzle + Modo Infinito · Avalanchas · Tiros con Rebote · Accesible (v1.0.0)",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        sub.AddThemeColorOverride("font_color", _palette.TextMuted);
        box.AddChild(sub);

        BubbleShotMode mode = selectedMode;
        int level = selectedLevel;

        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(modeRow);
        modeRow.AddChild(new Label { Text = "Modo:", CustomMinimumSize = new Vector2(110, 0) });
        var modeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        modeOpt.AddItem("Puzzles (20 niveles)", (int)BubbleShotMode.Puzzle);
        modeOpt.AddItem("Infinito Arcade", (int)BubbleShotMode.Infinito);
        modeOpt.AddItem("Versus 2P Local", (int)BubbleShotMode.Versus2P);
        modeOpt.Selected = (int)mode;
        modeRow.AddChild(modeOpt);

        var levelRow = new HBoxContainer();
        levelRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(levelRow);
        levelRow.AddChild(new Label { Text = "Nivel inicial:", CustomMinimumSize = new Vector2(110, 0) });
        var levelOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        foreach (BubbleLevelDefinition def in LevelCatalog.GetAll())
        {
            levelOpt.AddItem($"{def.Number:00}. {def.Name} — {def.Chapter}", def.Number);
        }
        levelOpt.Selected = Math.Clamp(level - 1, 0, LevelCatalog.TotalLevels - 1);
        levelOpt.ItemSelected += idx => level = (int)idx + 1;
        levelOpt.Disabled = mode != BubbleShotMode.Puzzle;
        modeOpt.ItemSelected += idx =>
        {
            mode = (BubbleShotMode)(int)idx;
            levelOpt.Disabled = mode != BubbleShotMode.Puzzle;
        };
        levelRow.AddChild(levelOpt);

        var guideRow = new HBoxContainer();
        guideRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(guideRow);
        guideRow.AddChild(new Label { Text = "Guía de mira:", CustomMinimumSize = new Vector2(110, 0) });
        var guideOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        guideOpt.AddItem("Completa (con fantasma)", (int)AimGuideMode.Completa);
        guideOpt.AddItem("Un Rebote", (int)AimGuideMode.UnRebote);
        guideOpt.AddItem("Corta", (int)AimGuideMode.Corta);
        guideOpt.Selected = (int)selectedGuide;
        guideOpt.ItemSelected += idx => onGuideChanged((AimGuideMode)(int)idx);
        guideRow.AddChild(guideOpt);

        var palRow = new HBoxContainer();
        palRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(palRow);
        palRow.AddChild(new Label { Text = "Paleta:", CustomMinimumSize = new Vector2(110, 0) });
        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palOpt.AddItem("Neón Cristal", (int)BubblePaletteId.NeonCristal);
        palOpt.AddItem("Arcade Retro", (int)BubblePaletteId.ArcadeRetro);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)BubblePaletteId.AltoContraste);
        palOpt.Selected = (int)paletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((BubblePaletteId)(int)idx);
        palRow.AddChild(palOpt);

        var zoomRow = new HBoxContainer();
        zoomRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(zoomRow);
        zoomRow.AddChild(new Label { Text = "Zoom UI:", CustomMinimumSize = new Vector2(110, 0) });
        var zoomLbl = new Label { Text = $"{Mathf.RoundToInt(uiScale * 100f)}%", CustomMinimumSize = new Vector2(60, 0) };
        var zoomDown = new Button { Text = "A-" };
        zoomDown.Pressed += () => { uiScale = Mathf.Clamp(uiScale - 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        var zoomUp = new Button { Text = "A+" };
        zoomUp.Pressed += () => { uiScale = Mathf.Clamp(uiScale + 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        zoomRow.AddChild(zoomDown);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zoomUp);

        var playBtn = new Button
        {
            Text = "▶ Jugar Ahora",
            CustomMinimumSize = new Vector2(0, 48)
        };
        playBtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
        playBtn.AddThemeColorOverride("font_color", _palette.Bg);
        playBtn.Pressed += () => onStart(mode, level);
        box.AddChild(playBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(bottomRow);

        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onInstructions;
        bottomRow.AddChild(helpBtn);

        var credBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        credBtn.Pressed += onCredits;
        bottomRow.AddChild(credBtn);

        var quitBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        quitBtn.Pressed += onQuit;
        bottomRow.AddChild(quitBtn);

        PushModal(card);
        playBtn.GrabFocus();
    }

    public void ShowPauseSettings(
        UserSettings settings,
        Action<BubblePaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onSymbolsToggled,
        Action<AimGuideMode> onGuideChanged,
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
        palRow.AddChild(new Label { Text = "Paleta:", CustomMinimumSize = new Vector2(140, 0) });
        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palOpt.AddItem("Neón Cristal", (int)BubblePaletteId.NeonCristal);
        palOpt.AddItem("Arcade Retro", (int)BubblePaletteId.ArcadeRetro);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)BubblePaletteId.AltoContraste);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((BubblePaletteId)(int)idx);
        palRow.AddChild(palOpt);
        box.AddChild(palRow);

        var guideRow = new HBoxContainer();
        guideRow.AddChild(new Label { Text = "Guía de mira:", CustomMinimumSize = new Vector2(140, 0) });
        var guideOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        guideOpt.AddItem("Completa", (int)AimGuideMode.Completa);
        guideOpt.AddItem("Un Rebote", (int)AimGuideMode.UnRebote);
        guideOpt.AddItem("Corta", (int)AimGuideMode.Corta);
        guideOpt.Selected = (int)settings.AimGuide;
        guideOpt.ItemSelected += idx => onGuideChanged((AimGuideMode)(int)idx);
        guideRow.AddChild(guideOpt);
        box.AddChild(guideRow);

        float curScale = settings.UiScale;
        var zoomRow = new HBoxContainer();
        zoomRow.AddChild(new Label { Text = "Zoom UI:", CustomMinimumSize = new Vector2(140, 0) });
        var zoomLbl = new Label { Text = $"{Mathf.RoundToInt(curScale * 100f)}%", CustomMinimumSize = new Vector2(60, 0) };
        var zDown = new Button { Text = "A-" };
        zDown.Pressed += () => { curScale = Mathf.Clamp(curScale - 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(curScale * 100f)}%"; onZoomChanged(curScale); };
        var zUp = new Button { Text = "A+" };
        zUp.Pressed += () => { curScale = Mathf.Clamp(curScale + 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(curScale * 100f)}%"; onZoomChanged(curScale); };
        zoomRow.AddChild(zDown);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zUp);
        box.AddChild(zoomRow);

        var symbolsChk = new CheckBox { Text = "Mostrar símbolos geométricos en burbujas (Daltonismo)", ButtonPressed = settings.ShowSymbols };
        symbolsChk.Toggled += pressed => onSymbolsToggled(pressed);
        box.AddChild(symbolsChk);

        var reducedChk = new CheckBox { Text = "Movimiento reducido (sin partículas ni parpadeo)", ButtonPressed = settings.ReducedMotion };
        reducedChk.Toggled += pressed => onReducedMotionToggled(pressed);
        box.AddChild(reducedChk);

        var muteChk = new CheckBox { Text = "Silenciar audio", ButtonPressed = settings.Muted };
        muteChk.Toggled += pressed => onMutedToggled(pressed);
        box.AddChild(muteChk);

        var resumeBtn = new Button { Text = "Continuar", CustomMinimumSize = new Vector2(0, 42) };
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
        var card = CreateCard(640f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("Instrucciones — Bubble Shot"));

        var scroll = new ScrollContainer { CustomMinimumSize = new Vector2(580, 320) };
        var body = new Label
        {
            Text =
                "OBJETIVO\n" +
                "• Junta 3 o más burbujas del mismo color para explotarlas.\n" +
                "• Al cortar el anclaje al techo, las burbujas flotantes caen en AVALANCHA (+200 pts/u + bonus cuadrático).\n" +
                "• Rebota contra las paredes laterales (Bank Shot) para alcanzar ángulos ocultos (+250 pts y carga especial extra).\n" +
                "• No dejes que ninguna burbuja cruce la línea de peligro roja.\n\n" +
                "CONTROLES (1 JUGADOR)\n" +
                "• Ratón: Mover para apuntar · Clic izquierdo para disparar · Clic derecho para intercambiar burbuja.\n" +
                "• Teclado: ←/→ o A/D para girar el cañón · Espacio/W/↑/Enter para disparar · Shift/C/Tab/S/↓ para intercambiar.\n" +
                "• Accesibilidad: F1 o (?) Instrucciones · Ctrl++/Ctrl+-/Ctrl+0 Zoom (100%–200%) · P/Esc Pausa · M Silenciar.\n\n" +
                "CONTROLES VERSUS 2P LOCAL\n" +
                "• J1 (P1): A/D apuntar · W/Espacio disparar · C/Tab intercambiar burbuja.\n" +
                "• J2 (P2): ←/→ apuntar · ↑/Enter disparar · Shift intercambiar burbuja.\n" +
                "• Ataque: avalanchas de ≥3 burbujas caídas o limpiezas de ≥5 burbujas envían presión al rival.\n" +
                "• Cada 7 burbujas de ataque pendientes añaden 1 fila nueva desde arriba cuando el rival falla un tiro.\n\n" +
                "BURBUJAS ESPECIALES (se cargan al 100% en Energía Especial)\n" +
                "• ✹ Bomba: Destruye todas las burbujas en su radio, incluida la Piedra (⛨).\n" +
                "• ✦ Arcoíris: Comodín que conecta y explota grupos adyacentes de varios colores.\n" +
                "• ═ Láser de Fila: Elimina toda la fila horizontal donde aterriza.\n" +
                "• ◌ Borrador de Color: Elimina todas las burbujas del color que toca.\n\n" +
                "MODOS\n" +
                "• Puzzles (20 niveles en 4 capítulos): El techo baja cuando agotas tiros sin eliminar burbujas.\n" +
                "• Infinito Arcade: Aparece una nueva fila arriba preservando la alineación hexagonal.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(560, 0)
        };
        scroll.AddChild(body);
        box.AddChild(scroll);

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new Vector2(0, 40) };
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
                "Bubble Shot — Cañón Arcade v1.0.0\n" +
                "Serie AI-Games\n\n" +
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

        var closeBtn = new Button { Text = "Volver", CustomMinimumSize = new Vector2(0, 40) };
        closeBtn.Pressed += PopTop;
        box.AddChild(closeBtn);

        PushModal(card);
        closeBtn.GrabFocus();
    }

    public void ShowSummary(
        BubbleShotSummary summary,
        Action onPrimaryAction,
        Action onRestart,
        Action onMainMenu)
    {
        ClearAll();
        var card = CreateCard(520f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        string title = summary.IsVictory
            ? "¡Victoria Total (20/20)!"
            : summary.IsLevelClear
                ? $"¡Nivel {summary.LevelReached} Completado!"
                : "Fin de la Partida";
        box.AddChild(CreateTitle(title));

        var stats = new Label
        {
            Text =
                $"Nivel: {summary.LevelReached} — {summary.LevelName}\n" +
                $"Puntuación: {summary.Score:N0}\n" +
                $"Burbujas explotadas: {summary.BubblesPopped} · Caídas en avalancha: {summary.BubblesDropped}\n" +
                $"Avalancha máxima: {summary.MaxAvalanche} · Racha máxima: x{Math.Max(1, summary.MaxStreak)}\n" +
                $"Tiros con rebote (Bank Shots): {summary.BankShotsLanded} · Disparos: {summary.ShotsFired}",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        box.AddChild(stats);

        string primaryLabel = summary.IsLevelClear ? "▶ Siguiente Nivel" : "↻ Jugar de Nuevo";
        var primaryBtn = new Button { Text = primaryLabel, CustomMinimumSize = new Vector2(0, 44) };
        primaryBtn.Pressed += onPrimaryAction;
        box.AddChild(primaryBtn);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        if (summary.IsLevelClear)
        {
            var retryBtn = new Button { Text = "Repetir Nivel", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            retryBtn.Pressed += onRestart;
            row.AddChild(retryBtn);
        }
        var menuBtn = new Button { Text = "Menú Principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBtn.Pressed += onMainMenu;
        row.AddChild(menuBtn);
        box.AddChild(row);

        PushModal(card);
        primaryBtn.GrabFocus();
    }

    public void ShowVersusSummary(
        BubbleShotSummary p1,
        BubbleShotSummary p2,
        int p1Attack,
        int p2Attack,
        Action onRestart,
        Action onMainMenu)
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
        cols.AddChild(new Label
        {
            Text =
                $"JUGADOR 1\n" +
                $"Puntos: {p1.Score:N0}\n" +
                $"Explotadas: {p1.BubblesPopped}\n" +
                $"Avalanchas: {p1.BubblesDropped}\n" +
                $"Ataque enviado: {p1Attack}",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        });
        cols.AddChild(new Label
        {
            Text =
                $"JUGADOR 2\n" +
                $"Puntos: {p2.Score:N0}\n" +
                $"Explotadas: {p2.BubblesPopped}\n" +
                $"Avalanchas: {p2.BubblesDropped}\n" +
                $"Ataque enviado: {p2Attack}",
            HorizontalAlignment = HorizontalAlignment.Center,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        });
        box.AddChild(cols);

        var retryBtn = new Button { Text = "↻ Revancha", CustomMinimumSize = new Vector2(0, 44) };
        retryBtn.Pressed += onRestart;
        box.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Menú Principal", CustomMinimumSize = new Vector2(0, 40) };
        menuBtn.Pressed += onMainMenu;
        box.AddChild(menuBtn);

        PushModal(card);
        retryBtn.GrabFocus();
    }
}
