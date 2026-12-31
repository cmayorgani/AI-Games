using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RobotsWars.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private GamePalette _palette = GameTheme.CyberCyan;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;

    public void ApplyPalette(GamePalette palette) => _palette = palette;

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

    public void ShowMainMenu(
        CombatRulesMode defaultRules,
        PaceMode defaultPace,
        bool mouseAim,
        float currentUiScale,
        int defaultSeed,
        Action<float> onUiScaleChanged,
        Action<CombatRulesMode, PaceMode, bool, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "ROBOTS-WARS — ARENA TÁCTICA  v1.0.0",
            "Combate Cenital de Mechs · 5 Clases Hostiles · Jefe de Sector cada 5 Salas");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        card.AddChild(new Label { Text = "Modo de reglas:" });
        var rulesSelect = new OptionButton();
        rulesSelect.AddItem("Táctico (3 Casco + Escudo + Dash + Compuertas bloqueadas)");
        rulesSelect.AddItem("Clásico Arcade (1 impacto + Salidas abiertas)");
        rulesSelect.Selected = (int)defaultRules;
        card.AddChild(rulesSelect);

        card.AddChild(new Label { Text = "Ritmo de combate:" });
        var paceSelect = new OptionButton();
        paceSelect.AddItem("Deliberado (0.72x)");
        paceSelect.AddItem("Normal (1.0x)");
        paceSelect.AddItem("Intenso (1.35x)");
        paceSelect.Selected = (int)defaultPace;
        card.AddChild(paceSelect);

        bool selectedMouseAim = mouseAim;
        var mouseAimCheck = new CheckBox { Text = "Apuntar y disparar opcionalmente con ratón", ButtonPressed = mouseAim };
        mouseAimCheck.Toggled += pressed => selectedMouseAim = pressed;
        card.AddChild(mouseAimCheck);

        var seedRow = new HBoxContainer();
        seedRow.AddChild(new Label { Text = "Semilla de sector:", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var seedEdit = new LineEdit { Text = defaultSeed.ToString(), CustomMinimumSize = new GodotVec2(120, 0) };
        seedRow.AddChild(seedEdit);
        card.AddChild(seedRow);

        card.AddChild(new HSeparator());

        var startBtn = new Button { Text = "Iniciar Operación", CustomMinimumSize = new GodotVec2(0, 42) };
        startBtn.Pressed += () =>
        {
            var rules = (CombatRulesMode)rulesSelect.Selected;
            var pace = (PaceMode)paceSelect.Selected;
            int seed = int.TryParse(seedEdit.Text.Trim(), out int parsed) ? parsed : defaultSeed;
            ClearAll();
            onStart(rules, pace, selectedMouseAim, seed);
        };
        card.AddChild(startBtn);

        var bottomRow = new HBoxContainer();
        bottomRow.AddThemeConstantOverride("separation", 8);
        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onShowInstructions;
        var creditsBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        creditsBtn.Pressed += onShowCredits;
        bottomRow.AddChild(helpBtn);
        bottomRow.AddChild(creditsBtn);
        card.AddChild(bottomRow);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        GamePaletteId paletteId,
        float currentUiScale,
        PaceMode paceMode,
        bool mouseAim,
        bool reducedMotion,
        bool muted,
        Action<GamePaletteId> onPaletteChanged,
        Action<float> onUiScaleChanged,
        Action<PaceMode> onPaceChanged,
        Action<bool> onMouseAimChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onResume,
        Action onRestart,
        Action onShowInstructions,
        Action onShowCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configuración de accesibilidad, controles y audio");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        card.AddChild(new Label { Text = "Paleta táctica:" });
        var paletteSelect = new OptionButton();
        paletteSelect.AddItem("Ciber Cian");
        paletteSelect.AddItem("Fósforo P31 (Verde)");
        paletteSelect.AddItem("Alto Contraste (Baja Visión)");
        paletteSelect.Selected = (int)paletteId;
        paletteSelect.ItemSelected += idx => onPaletteChanged((GamePaletteId)(int)idx);
        card.AddChild(paletteSelect);

        card.AddChild(new Label { Text = "Ritmo:" });
        var paceSelect = new OptionButton();
        paceSelect.AddItem("Deliberado");
        paceSelect.AddItem("Normal");
        paceSelect.AddItem("Intenso");
        paceSelect.Selected = (int)paceMode;
        paceSelect.ItemSelected += idx => onPaceChanged((PaceMode)(int)idx);
        card.AddChild(paceSelect);

        var mouseAimCheck = new CheckBox { Text = "Apuntado opcional con ratón", ButtonPressed = mouseAim };
        mouseAimCheck.Toggled += pressed => onMouseAimChanged(pressed);
        card.AddChild(mouseAimCheck);

        var reducedCheck = new CheckBox { Text = "Movimiento reducido (congelar rotaciones y parpadeos)", ButtonPressed = reducedMotion };
        reducedCheck.Toggled += pressed => onReducedMotionChanged(pressed);
        card.AddChild(reducedCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio procedural", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMutedChanged(pressed);
        card.AddChild(muteCheck);

        card.AddChild(new HSeparator());

        var resumeBtn = new Button { Text = "Reanudar (P / Esc)", CustomMinimumSize = new GodotVec2(0, 38) };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var row1 = new HBoxContainer();
        row1.AddThemeConstantOverride("separation", 8);
        var restartBtn = new Button { Text = "Reiniciar (R)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onShowInstructions;
        row1.AddChild(restartBtn);
        row1.AddChild(helpBtn);
        card.AddChild(row1);

        var row2 = new HBoxContainer();
        row2.AddThemeConstantOverride("separation", 8);
        var creditsBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        creditsBtn.Pressed += onShowCredits;
        var menuBtn = new Button { Text = "Menú principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBtn.Pressed += onMainMenu;
        row2.AddChild(creditsBtn);
        row2.AddChild(menuBtn);
        card.AddChild(row2);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            Pop();
            return;
        }

        var (backdrop, card) = CreateModal("MANUAL TÁCTICO — ROBOTS-WARS", "Guía rápida de combate, clases enemigas y controles");
        AddParagraph(card,
            "OBJETIVO:\n" +
            "Sobrevive en salas tácticas de 25x17 con 4 salidas anchas (5 celdas). Destruye hostiles, " +
            "utiliza las barreras destructibles como cobertura (se agrietan antes de colapsar) y avanza " +
            "por las compuertas. Cada 5 salas aparece un Jefe de Sector con torretas destructibles.");

        AddParagraph(card,
            "CONTROLES:\n" +
            "• Flechas (↑ ↓ ← →): movimiento en 8 direcciones (normalizado en diagonal).\n" +
            "• W / A / S / D: disparo en 8 direcciones (combinable, p.ej. W+D = noreste).\n" +
            "• Ratón (opcional): activa 'Apuntado con ratón' en menú o ajustes.\n" +
            "• Shift: Impulso (Dash) con invulnerabilidad breve (modo Táctico).\n" +
            "• 1 / 2 / 3 / 4: cambiar entre Plasma, Láser Perforante, Dispersión y Pulso EMP.\n" +
            "• P o Esc: Pausa y ajustes  |  R: Reiniciar  |  F1: Alternar estas instrucciones.\n" +
            "• Ctrl++ / Ctrl+- / Ctrl+0: Zoom de accesibilidad (100% – 200%).");

        AddParagraph(card,
            "CLASES DE ENEMIGOS:\n" +
            "• Explorador (Scout): rápido y ágil, baja resistencia.\n" +
            "• Soldado (Trooper): equilibrado, patrulla y flanquea usando línea de visión.\n" +
            "• Blindado (Heavy): lento, alta resistencia, ráfaga de 3 proyectiles.\n" +
            "• Francotirador (Sniper): fija un láser punteado durante 1.2 s antes de disparar.\n" +
            "• Dron EMP: al destruirse emite una onda que aturde enemigos cercanos.\n" +
            "• Jefe de Sector (salas 5, 10, 15...): núcleo blindado con torretas orbitales destructibles.");

        AddParagraph(card,
            "MODOS DE REGLAS:\n" +
            "• Táctico: 3 puntos de casco, escudo de 1 impacto recargable, calor de arma, Dash y salidas bloqueadas hasta despejar la sala.\n" +
            "• Clásico Arcade: 1 impacto fatal y salidas abiertas desde el inicio.\n" +
            "Todos los enemigos respetan línea de visión (HasLineOfSight) y no disparan a ciegas a través de muros.");

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new GodotVec2(0, 38) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS — ROBOTS-WARS v1.0.0", "AI-Games Series · Licencia MIT");
        AddParagraph(card,
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
            "Licencia: MIT\n" +
            "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)");

        AddParagraph(card,
            "Herramientas y arquitectura:\n" +
            "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini\n\n" +
            "Audio sintetizado en tiempo real con AudioStreamGenerator (sin archivos externos).\n" +
            "Gráficos vectoriales procedurales de alto contraste.");

        var closeBtn = new Button { Text = "Cerrar", CustomMinimumSize = new GodotVec2(0, 36) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(
        SessionSummary summary,
        Action onRestart,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("INFORME DE MISIÓN (AAR)", $"Causa de fin: {summary.CauseOfDeath}");

        AddParagraph(card,
            $"Modo: {CombatLabels.RulesName(summary.RulesMode)}  |  Ritmo: {CombatLabels.PaceName(summary.PaceMode)}\n" +
            $"Semilla: {summary.Seed}  |  Duración: {summary.ElapsedSeconds:0.0} s\n" +
            $"Puntuación final: {summary.Score}\n" +
            $"Salas despejadas: {summary.RoomsCleared}  |  Visitadas: {summary.TotalRoomsVisited}\n" +
            $"Jefes derrotados: {summary.BossesDefeated}");

        card.AddChild(new HSeparator());

        AddParagraph(card,
            $"Bajas totales: {summary.TotalKills}\n" +
            $"Disparos: {summary.ShotsFired}  |  Impactos: {summary.ShotsHit}  |  Precisión: {summary.AccuracyPercent:0.0}%\n" +
            $"Daño al casco: {summary.DamageTaken}  |  Bloqueos de escudo: {summary.ShieldBlocks}\n" +
            $"Impulsos (Dash): {summary.DashesUsed}  |  Pulsos EMP: {summary.EmpPulsesUsed}");

        if (summary.KillsByClass.Count > 0)
        {
            string lines = string.Join("\n", summary.KillsByClass
                .OrderByDescending(kv => kv.Value)
                .Select(kv => $"• {Enemy.DisplayName(kv.Key)}: {kv.Value}"));
            AddParagraph(card, $"Bajas por clase:\n{lines}");
        }

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var retryBtn = new Button { Text = "Reintentar (R)", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(0, 40) };
        retryBtn.Pressed += () => { ClearAll(); onRestart(); };
        var menuBtn = new Button { Text = "Menú principal", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(0, 40) };
        menuBtn.Pressed += onMainMenu;
        row.AddChild(retryBtn);
        row.AddChild(menuBtn);
        card.AddChild(row);

        Push(backdrop, retryBtn);
    }

    private void AddParagraph(VBoxContainer parent, string text)
    {
        var label = new Label
        {
            Text = text,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        label.AddThemeFontSizeOverride("font_size", 13);
        parent.AddChild(label);
    }

    private HBoxContainer CreateZoomRow(float currentScale, Action<float> onUiScaleChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "Zoom pantalla:", SizeFlagsHorizontal = SizeFlags.ExpandFill });

        float scale = currentScale;
        var valueBtn = new Button { Text = $"{(int)MathF.Round(scale * 100f)}%" };
        var minusBtn = new Button { Text = "A-" };
        var plusBtn = new Button { Text = "A+" };

        void Update(float next)
        {
            scale = Mathf.Clamp(MathF.Round(next * 4f) / 4f, 1.0f, 2.0f);
            valueBtn.Text = $"{(int)MathF.Round(scale * 100f)}%";
            onUiScaleChanged(scale);
        }

        minusBtn.Pressed += () => Update(scale - 0.25f);
        valueBtn.Pressed += () => Update(scale >= 2.0f ? 1.0f : scale + 0.25f);
        plusBtn.Pressed += () => Update(scale + 0.25f);

        row.AddChild(minusBtn);
        row.AddChild(valueBtn);
        row.AddChild(plusBtn);
        return row;
    }

    private (Control Backdrop, VBoxContainer Card) CreateModal(string title, string subtitle)
    {
        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.74f) };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        backdrop.AddChild(margin);

        var center = new CenterContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        margin.AddChild(center);

        float vpW = Math.Max(320f, GetViewportRect().Size.X - 64f);
        float vpH = Math.Max(260f, GetViewportRect().Size.Y - 64f);
        float panelW = Math.Min(560f, vpW);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Math.Min(300f, panelW), 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.PrimaryAccent, 2, 6, 14));
        center.AddChild(panel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(560f, vpH - 28f)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);

        var card = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(card);

        var h = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        h.AddThemeFontSizeOverride("font_size", 18);
        card.AddChild(h);

        var sub = new Label
        {
            Text = subtitle,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            Modulate = _palette.TextMuted
        };
        sub.AddThemeFontSizeOverride("font_size", 12);
        card.AddChild(sub);

        card.AddChild(new HSeparator());
        return (backdrop, card);
    }

    private void Push(Control overlay, Control defaultFocus)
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
        defaultFocus.GrabFocus();
    }

    private static void SetSubtreeInteractive(Control node, bool interactive)
    {
        node.FocusBehaviorRecursive = interactive
            ? FocusBehaviorRecursiveEnum.Inherited
            : FocusBehaviorRecursiveEnum.Disabled;
        node.MouseBehaviorRecursive = interactive
            ? MouseBehaviorRecursiveEnum.Inherited
            : MouseBehaviorRecursiveEnum.Disabled;
    }
}
