using System;
using System.Collections.Generic;
using Godot;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Paratrooper.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private ColorRect _backdrop = null!;
    private CenterContainer _center = null!;
    private Control? _gameRoot;
    private ParatrooperPalette _palette = GameTheme.CgaClasico1982;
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

    public void ApplyPalette(ParatrooperPalette palette)
    {
        _palette = palette;
        if (_backdrop != null)
        {
            _backdrop.Color = palette.Id == ParatrooperPaletteId.AltoContraste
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
            CustomMinimumSize = new GodotVec2(minWidth, 0f)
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
        ParatrooperMode selectedMode,
        bool useMouseAim,
        ParatrooperPaletteId paletteId,
        float uiScale,
        Action<ParatrooperMode> onStart,
        Action<bool> onMouseAimChanged,
        Action<ParatrooperPaletteId> onPaletteChanged,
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

        box.AddChild(CreateTitle("Paratrooper — Defensa Antiaérea"));
        var sub = new Label
        {
            Text = "Clásico 1982 y Táctico Moderno · Pirámide de 4 · Cazas y Power-Ups · Accesible (v1.0.0)",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        sub.AddThemeColorOverride("font_color", _palette.TextMuted);
        box.AddChild(sub);

        ParatrooperMode mode = selectedMode;
        var modeRow = new HBoxContainer();
        modeRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(modeRow);
        modeRow.AddChild(new Label { Text = "Modo:", CustomMinimumSize = new GodotVec2(120, 0) });
        var modeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        modeOpt.AddItem("Clásico 1982 (1 vida, -1 pt/disparo)", (int)ParatrooperMode.Clasico1982);
        modeOpt.AddItem("Táctico Moderno (3 vidas, combos y power-ups)", (int)ParatrooperMode.TacticoModerno);
        modeOpt.Selected = mode == ParatrooperMode.Clasico1982 ? 0 : 1;
        modeOpt.ItemSelected += idx => mode = (ParatrooperMode)(int)idx;
        modeRow.AddChild(modeOpt);

        var mouseChk = new CheckBox
        {
            Text = "Puntería opcional con ratón (además de ←/→ o A/D)",
            ButtonPressed = useMouseAim
        };
        mouseChk.Toggled += pressed => onMouseAimChanged(pressed);
        box.AddChild(mouseChk);

        var palRow = new HBoxContainer();
        palRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(palRow);
        palRow.AddChild(new Label { Text = "Paleta:", CustomMinimumSize = new GodotVec2(120, 0) });
        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        palOpt.AddItem("CGA Clásico 1982", (int)ParatrooperPaletteId.CgaClasico1982);
        palOpt.AddItem("Radar Nocturno P31", (int)ParatrooperPaletteId.RadarNocturnoP31);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)ParatrooperPaletteId.AltoContraste);
        palOpt.Selected = (int)paletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((ParatrooperPaletteId)(int)idx);
        palRow.AddChild(palOpt);

        var zoomRow = new HBoxContainer();
        zoomRow.AddThemeConstantOverride("separation", 10);
        box.AddChild(zoomRow);
        zoomRow.AddChild(new Label { Text = "Zoom UI:", CustomMinimumSize = new GodotVec2(120, 0) });
        var zoomLbl = new Label { Text = $"{Mathf.RoundToInt(uiScale * 100f)}%", CustomMinimumSize = new GodotVec2(60, 0) };
        var zoomDown = new Button { Text = "A-" };
        zoomDown.Pressed += () => { uiScale = Mathf.Clamp(uiScale - 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        var zoomUp = new Button { Text = "A+" };
        zoomUp.Pressed += () => { uiScale = Mathf.Clamp(uiScale + 0.25f, 1.0f, 2.0f); zoomLbl.Text = $"{Mathf.RoundToInt(uiScale * 100f)}%"; onZoomChanged(uiScale); };
        zoomRow.AddChild(zoomDown);
        zoomRow.AddChild(zoomLbl);
        zoomRow.AddChild(zoomUp);

        var playBtn = new Button
        {
            Text = "▶ Defender Base",
            CustomMinimumSize = new GodotVec2(0, 48)
        };
        playBtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
        playBtn.AddThemeColorOverride("font_color", _palette.Bg);
        playBtn.Pressed += () => onStart(mode);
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
        Action<ParatrooperPaletteId> onPaletteChanged,
        Action<float> onZoomChanged,
        Action<bool> onMouseAimToggled,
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
        palOpt.AddItem("CGA Clásico 1982", (int)ParatrooperPaletteId.CgaClasico1982);
        palOpt.AddItem("Radar Nocturno P31", (int)ParatrooperPaletteId.RadarNocturnoP31);
        palOpt.AddItem("Alto Contraste (Baja Visión)", (int)ParatrooperPaletteId.AltoContraste);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPaletteChanged((ParatrooperPaletteId)(int)idx);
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

        var mouseChk = new CheckBox { Text = "Puntería con ratón activa", ButtonPressed = settings.UseMouseAim };
        mouseChk.Toggled += pressed => onMouseAimToggled(pressed);
        box.AddChild(mouseChk);

        var reducedChk = new CheckBox { Text = "Movimiento reducido (menos destellos y barrido)", ButtonPressed = settings.ReducedMotion };
        reducedChk.Toggled += pressed => onReducedMotionToggled(pressed);
        box.AddChild(reducedChk);

        var muteChk = new CheckBox { Text = "Silenciar audio", ButtonPressed = settings.Muted };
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
        var card = CreateCard(640f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);

        box.AddChild(CreateTitle("Instrucciones — Paratrooper"));

        var scroll = new ScrollContainer { CustomMinimumSize = new GodotVec2(580, 320) };
        var body = new Label
        {
            Text =
                "OBJETIVO\n" +
                "• Protege la torreta antiaérea fija girando el cañón entre -80° y +80°.\n" +
                "• Helicópteros: +10 pts · Paracaidistas: +5 pts · Cazas (oleada 2+): +30 pts · Bombas: +15 pts.\n" +
                "• Dispara al paracaídas para cortarlo: si el soldado cae desde suficiente altura (≥65 u), queda neutralizado al tocar tierra (+5 pts) y si cae sobre otro aterrizado también lo elimina (+5 pts extra).\n" +
                "• REGLA DE LA PIRÁMIDE: los paracaidistas aterrizados permanecen inmóviles en su sitio. Al acumularse 4 en un mismo lado (IZQ o DER), avanzan juntos hacia el cañón, forman pirámide y lo hacen explotar.\n\n" +
                "MODOS DE JUEGO\n" +
                "• Clásico 1982: 1 vida, coste de -1 pt por disparo (piso mínimo 0), sin power-ups.\n" +
                "• Táctico Moderno: 3 vidas, multiplicador de combo (hasta x5), sin penalización de munición y cápsulas flotantes (dispara para activarlas):\n" +
                "  - FLK (Flak): Explosión en área al impactar.\n" +
                "  - 2X (Doble Cañón): Ráfaga doble paralela.\n" +
                "  - ESC (Escudo): Protege ante un impacto aéreo y restaura vida.\n\n" +
                "CONTROLES Y ACCESIBILIDAD\n" +
                "• Teclado: ←/→ o A/D para rotar · Espacio/W/↑/Enter para disparar.\n" +
                "• Ratón (opcional): Mover para apuntar · Clic izquierdo para disparar.\n" +
                "• Atajos: F1 o (?) Instrucciones · P/Esc Pausa · Ctrl++/Ctrl+-/Ctrl+0 Zoom (100%–200%) · M Silenciar.",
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
                "Paratrooper — Defensa Antiaérea v1.0.0\n" +
                "Serie AI-Games (#14)\n\n" +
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

    public void ShowSummary(
        ParatrooperSummary summary,
        Action onRestart,
        Action onMainMenu)
    {
        ClearAll();
        var card = CreateCard(540f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 12);
        card.AddChild(box);

        box.AddChild(CreateTitle("Fin de la Defensa"));

        string modeText = summary.Mode == ParatrooperMode.Clasico1982 ? "Clásico 1982" : "Táctico Moderno";
        var stats = new Label
        {
            Text =
                $"Motivo: {summary.EndReason}\n" +
                $"Modo: {modeText} · Oleada: {summary.WaveReached} ({summary.FinalSky})\n" +
                $"Puntuación final: {summary.FinalScore:N0} · Combo máx: x{Math.Max(1, summary.MaxCombo)}\n" +
                $"Helicópteros: {summary.HelicoptersDestroyed} · Cazas: {summary.JetsDestroyed} · Bombas: {summary.BombsIntercepted}\n" +
                $"Paracaidistas: {summary.ParatroopersDefeated} · Cuerdas cortadas: {summary.ChutesCut} · En tierra: {summary.LandedCrushed}\n" +
                $"Disparos: {summary.ShotsFired} · Power-ups: {summary.PowerUpsCollected} · Tiempo: {summary.SurvivalSeconds:0.0}s",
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
}
