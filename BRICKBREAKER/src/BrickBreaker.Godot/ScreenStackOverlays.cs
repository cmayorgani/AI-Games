using System;
using System.Collections.Generic;
using BrickBreaker.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace BrickBreaker.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private ArenaPalette _palette = GameTheme.NeonArcade;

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

    public void ApplyPalette(ArenaPalette palette) => _palette = palette;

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
        int initialLevel,
        bool useMousePaddle,
        int highScore,
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<int, bool, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "BRICKBREAKER — MURO ARCADE  v1.0.0",
            $"20 niveles · 7 cápsulas · Récord actual: {highScore:N0} pts");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var levelSelect = new OptionButton();
        for (int i = 1; i <= LevelCatalog.TotalLevels; i++)
        {
            var lvl = LevelCatalog.GetLevel(i);
            string tag = i is 10 or 20 ? " ★ FORTALEZA" : string.Empty;
            levelSelect.AddItem($"Nivel {lvl.Number:00}: {lvl.Name}{tag}");
        }
        levelSelect.Select(Math.Clamp(initialLevel - 1, 0, LevelCatalog.TotalLevels - 1));
        card.AddChild(new Label { Text = "Seleccionar nivel inicial (1–20):" });
        card.AddChild(levelSelect);

        var mouseCheck = new CheckBox
        {
            Text = "Controlar paleta con ratón (clic izquierdo lanza / dispara)",
            ButtonPressed = useMousePaddle
        };
        card.AddChild(mouseCheck);

        var seedInput = new SpinBox { MinValue = 1, MaxValue = 999999, Value = 2026 };
        card.AddChild(new Label { Text = "Semilla determinista:" });
        card.AddChild(seedInput);

        var startBtn = new Button
        {
            Text = "INICIAR MURO ARCADE",
            CustomMinimumSize = new GodotVec2(0, 44)
        };
        startBtn.Pressed += () =>
        {
            int level = levelSelect.Selected + 1;
            bool mouse = mouseCheck.ButtonPressed;
            int seed = (int)seedInput.Value;
            ClearAll();
            onStart(level, mouse, seed);
        };
        card.AddChild(startBtn);

        var instructionsBtn = new Button { Text = "Instrucciones (F1)" };
        instructionsBtn.Pressed += onShowInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onShowCredits;
        card.AddChild(creditsBtn);

        var footer = new Label
        {
            Text = "AI-Games Series v1.0.0 · Por Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(footer);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        ArenaPaletteId currentPalette,
        float currentUiScale,
        bool useMousePaddle,
        bool reducedMotion,
        bool muted,
        Action<ArenaPaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onMousePaddle,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Ajusta accesibilidad, paleta o controles.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (100%–200%):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.NeonArcade.Name);
        paletteBox.AddItem(GameTheme.PhosphorP31.Name);
        paletteBox.AddItem(GameTheme.HighContrast.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((ArenaPaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(paletteBox);

        var mouseCheck = new CheckBox { Text = "Controlar paleta con ratón", ButtonPressed = useMousePaddle };
        mouseCheck.Toggled += pressed => onMousePaddle(pressed);
        card.AddChild(mouseCheck);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (sin sacudida ni chispas)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio procedural (M)", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        var resumeBtn = new Button { Text = "Reanudar (Esc / P)" };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar nivel actual (R)" };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        card.AddChild(restartBtn);

        var instructionsBtn = new Button { Text = "Instrucciones (F1)" };
        instructionsBtn.Pressed += onInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onCredits;
        card.AddChild(creditsBtn);

        var menuBtn = new Button { Text = "Menú principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            return;
        }
        var (backdrop, card) = CreateModal("INSTRUCCIONES", "BrickBreaker — Muro Arcade v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. OBJETIVO\n" +
                "Rompe todos los ladrillos destructibles en los 20 niveles arcade (con fortalezas blindadas destacadas en los niveles 10 y 20). Los bloques de acero indestructibles no impiden completar el nivel.\n\n" +
                "2. FÍSICA Y COMBOS\n" +
                "• Rebote por zonas en la paleta hasta ±65° desde la vertical.\n" +
                "• Efecto English: mover la paleta al impactar transfiere giro horizontal.\n" +
                "• Los golpes consecutivos sin tocar la paleta aumentan el multiplicador de combo (hasta ×8).\n\n" +
                "3. TIPOS DE LADRILLO (color + forma)\n" +
                "• Estándar: 1 golpe.\n" +
                "• Blindado (2–3 HP): muestra grietas progresivas y puntos de vida.\n" +
                "• Indestructible: acero con remaches; inmune a bolas y láser.\n" +
                "• Explosivo: icono de rombo/llama; detonación en cadena 3×3.\n" +
                "• Poder: estrella giratoria; suelta una cápsula garantizada.\n\n" +
                "4. LAS 7 CÁPSULAS\n" +
                "• [M] Multibola: hasta 3 bolas simultáneas (no pierdes vida mientras quede una).\n" +
                "• [L] Láser: cañones duales en la paleta (Espacio / clic izquierdo).\n" +
                "• [C] Catch: atrapa la bola en la paleta para apuntar el relanzamiento.\n" +
                "• [W] Expand: ensancha la paleta temporalmente.\n" +
                "• [S] Slow: reduce la velocidad de la bola.\n" +
                "• [F] Fireball: bola de fuego perforante durante 8 s.\n" +
                "• [E] ExtraLife: +1 vida adicional.\n\n" +
                "5. CONTROLES Y ACCESIBILIDAD\n" +
                "• ← / → o A / D: mover paleta. Espacio: lanzar / disparar láser.\n" +
                "• Ratón opcional: activar en menú o Ajustes.\n" +
                "• P / Esc: pausa y ajustes. R: reiniciar nivel. M: silenciar. F1 / ?: instrucciones.\n" +
                "• Zoom global: A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%)."
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (Esc / F1)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · BrickBreaker v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Herramientas utilizadas:\n" +
                "• Godot 4.5 .NET (Godot.NET.Sdk/4.5.0)\n" +
                "• C# .NET 8 (BrickBreaker.Simulation + BrickBreaker.GodotUi)\n" +
                "• xUnit (pruebas deterministas de física y reglas)\n" +
                "• Audio procedural con AudioStreamGenerator\n" +
                "• Google Antigravity / Google Gemini"
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(BrickBreakerSummary summary, Action onRetry, Action onMenu)
    {
        string title = summary.IsVictory
            ? (summary.IsNewHighScore ? "¡VICTORIA — NUEVO RÉCORD!" : "¡VICTORIA TOTAL!")
            : (summary.IsNewHighScore ? "FIN DE PARTIDA — ¡NUEVO RÉCORD!" : "FIN DE PARTIDA");

        var (backdrop, card) = CreateModal(
            title,
            $"Nivel {summary.LevelReached} · Semilla {summary.Seed}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Resultado: {summary.EndReason}\n" +
                $"Puntuación final: {summary.FinalScore:N0}   ·   Récord: {summary.HighScore:N0}\n" +
                $"Tiempo: {mins:00}:{secs:00}   ·   Niveles completados: {summary.LevelsCleared}\n\n" +
                $"Ladrillos destruidos: {summary.BricksDestroyed}   ·   Combo máximo: {summary.MaxCombo}\n" +
                $"Cápsulas recogidas: {summary.CapsulesCollected}   ·   Vidas extra: {summary.ExtraLivesEarned}\n" +
                $"Láseres disparados: {summary.LasersFired}   ·   Explosiones: {summary.ExplosionsTriggered}"
        };
        card.AddChild(stats);

        var retryBtn = new Button { Text = "Reintentar (R)" };
        retryBtn.Pressed += () => { ClearAll(); onRetry(); };
        card.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Menú principal" };
        menuBtn.Pressed += onMenu;
        card.AddChild(menuBtn);

        Push(backdrop, retryBtn);
    }

    private Control CreateZoomRow(float initialScale, Action<float> onUiScaleChanged)
    {
        float scale = Mathf.Clamp(MathF.Round(initialScale * 4f) / 4f, 1.0f, 2.0f);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);

        row.AddChild(new Label
        {
            Text = "Zoom pantalla:",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        });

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
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Accent, 2, 6, 14));
        center.AddChild(panel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(580f, vpH - 28f)),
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
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        sub.AddThemeFontSizeOverride("font_size", 12);
        sub.Modulate = _palette.TextMuted;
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
        node.FocusBehaviorRecursive = interactive ? FocusBehaviorRecursiveEnum.Inherited : FocusBehaviorRecursiveEnum.Disabled;
        node.MouseBehaviorRecursive = interactive ? MouseBehaviorRecursiveEnum.Inherited : MouseBehaviorRecursiveEnum.Disabled;
    }
}
