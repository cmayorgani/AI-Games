using System;
using System.Collections.Generic;
using Centipede.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Centipede.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private GardenPalette _palette = GameTheme.NeonArcade1981;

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

    public void ApplyPalette(GardenPalette palette) => _palette = palette;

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
        FireMode currentFireMode,
        bool mouseControl,
        int highScore,
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<FireMode, bool, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "CENTIPEDE — JARDÍN TÁCTICO  v1.0.0",
            $"Arcade táctico 28×30 · Récord actual: {highScore:N0} pts");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var fireSelect = new OptionButton();
        fireSelect.AddItem("Clásico Arcade 1981 (1 disparo en pantalla)");
        fireSelect.AddItem("Moderno Rápido (hasta 3 disparos)");
        fireSelect.Select((int)currentFireMode);
        card.AddChild(new Label { Text = "Modo de disparo:" });
        card.AddChild(fireSelect);

        var mouseCheck = new CheckBox
        {
            Text = "Control opcional con ratón / trackball en la zona baja",
            ButtonPressed = mouseControl
        };
        card.AddChild(mouseCheck);

        var seedInput = new SpinBox { MinValue = 1, MaxValue = 999999, Value = 2026 };
        card.AddChild(new Label { Text = "Semilla determinista:" });
        card.AddChild(seedInput);

        var startBtn = new Button { Text = "INICIAR JARDÍN TÁCTICO", CustomMinimumSize = new GodotVec2(0, 42) };
        startBtn.Pressed += () =>
        {
            var mode = (FireMode)fireSelect.Selected;
            bool useMouse = mouseCheck.ButtonPressed;
            int seed = (int)seedInput.Value;
            ClearAll();
            onStart(mode, useMouse, seed);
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
            Text = "AI-Games Series v1.0.0 · Por Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · Google Antigravity / Google Gemini",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(footer);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        GardenPaletteId currentPalette,
        float currentUiScale,
        FireMode currentFireMode,
        bool mouseControl,
        bool reducedMotion,
        bool muted,
        Action<GardenPaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<FireMode> onFireMode,
        Action<bool> onMouseControl,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configura la partida sin perder tu progreso.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.NeonArcade1981.Name);
        paletteBox.AddItem(GameTheme.PhosphorGardenP31.Name);
        paletteBox.AddItem(GameTheme.HighContrastLowVision.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((GardenPaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(paletteBox);

        var fireBox = new OptionButton();
        fireBox.AddItem("Clásico Arcade (1 disparo)");
        fireBox.AddItem("Moderno Rápido (3 disparos)");
        fireBox.Select((int)currentFireMode);
        fireBox.ItemSelected += idx => onFireMode((FireMode)(int)idx);
        card.AddChild(new Label { Text = "Modo de disparo:" });
        card.AddChild(fireBox);

        var mouseCheck = new CheckBox { Text = "Control con ratón / trackball", ButtonPressed = mouseControl };
        mouseCheck.Toggled += pressed => onMouseControl(pressed);
        card.AddChild(mouseCheck);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (baja visión / confort)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio arcade", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        var resumeBtn = new Button { Text = "Reanudar (Esc / P)" };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar misma semilla (R)" };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        card.AddChild(restartBtn);

        var instructionsBtn = new Button { Text = "Instrucciones del Juego (F1)" };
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
        var (backdrop, card) = CreateModal("INSTRUCCIONES DEL JUEGO", "Guía completa — Centipede: Jardín Táctico v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. OBJETIVO\n" +
                "Defiende el jardín táctico (grilla 28×30) destruyendo las cadenas del ciempiés y las criaturas invasoras antes de que alcancen tu Bug Blaster en las 6 filas inferiores.\n\n" +
                "2. IA AUTÉNTICA DE DIVISIÓN\n" +
                "• El ciempiés avanza en zigzag bajando 1 fila cada vez que choca con un borde o un hongo.\n" +
                "• Disparar a un segmento del cuerpo (+10 pts) lo convierte en un hongo normal y promueve al segmento inmediatamente posterior a una nueva CABEZA independiente.\n" +
                "• Disparar a una cabeza otorga +100 pts y también genera un hongo.\n\n" +
                "3. HONGOS Y ENVENENAMIENTO\n" +
                "• Cada hongo tiene 4 puntos de vida (HP): se astilla visualmente con cada disparo y otorga +1 pt al destruirse.\n" +
                "• Al perder una vida, todos los hongos dañados o envenenados se regeneran a 4 HP otorgando +5 pts cada uno.\n" +
                "• Si una cabeza de ciempiés toca un hongo ENVENENADO (púrpura con triángulo tóxico), se lanza en picada vertical recta hacia la zona del jugador.\n\n" +
                "4. CRIATURAS ESPECIALES\n" +
                "• Araña: rebota en diagonal dentro de la zona del jugador y devora hongos. Su puntuación depende de la distancia a la que la abates: 300 (lejos), 600 (media) o 900 pts (quemarropa).\n" +
                "• Pulga: aparece cuando quedan menos de 5 hongos en la zona baja. Cae recto sembrando hongos nuevos; tiene 2 HP y se acelera tras el primer impacto (+200 pts).\n" +
                "• Escorpión: cruza las filas medias-altas envenenando hongos normales (+1000 pts).\n\n" +
                "5. VIDAS Y PROGRESIÓN\n" +
                "• Inicias con 3 vidas y obtienes una vida extra cada 10,000 puntos.\n" +
                "• Limpiar todas las cadenas avanza a la siguiente oleada con mayor velocidad y cabezas independientes extra.\n\n" +
                "6. CONTROLES Y ACCESIBILIDAD\n" +
                "• Flechas o WASD: mover el Bug Blaster (restringido a las 6 filas inferiores).\n" +
                "• Espacio: disparar (Clásico Arcade: 1 disparo activo / Moderno Rápido: hasta 3).\n" +
                "• Ratón / Trackball (opcional): actívalo desde el menú o Ajustes para moverte y disparar con clic izquierdo.\n" +
                "• P / Esc: pausa y ajustes. R: reiniciar semilla. F1: abrir o cerrar estas instrucciones.\n" +
                "• Zoom global (baja visión): botones A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%).\n" +
                "• Paletas disponibles: Neón Arcade 1981, Jardín Fósforo P31 y Alto Contraste."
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
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · Centipede v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Herramientas y tecnología:\n" +
                "• Godot 4.5 .NET (Godot.NET.Sdk/4.5.0)\n" +
                "• C# .NET 8 (Centipede.Simulation + Centipede.GodotUi)\n" +
                "• Audio procedural con AudioStreamGenerator\n" +
                "• xUnit para pruebas deterministas de simulación\n" +
                "• Google Antigravity / Google Gemini"
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(SessionSummary summary, Action onRetry, Action onMenu)
    {
        var (backdrop, card) = CreateModal(
            summary.IsNewHighScore ? "FIN DE PARTIDA — ¡NUEVO RÉCORD!" : "FIN DE PARTIDA",
            $"Oleada {summary.WaveReached} · Semilla {summary.Seed} · {summary.FireMode}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Motivo: {summary.EndReason}\n" +
                $"Puntuación final: {summary.FinalScore:N0}   ·   Récord: {summary.HighScore:N0}\n" +
                $"Tiempo: {mins:00}:{secs:00}   ·   Vidas extra: {summary.ExtraLivesEarned}\n\n" +
                $"Segmentos destruidos: {summary.SegmentsDestroyed} (Cabezas: {summary.HeadsDestroyed})\n" +
                $"Hongos destruidos: {summary.MushroomsDestroyed}   ·   Regenerados (+5): {summary.MushroomsRegenerated}\n" +
                $"Arañas: {summary.SpidersDestroyed}   ·   Pulgas: {summary.FleasDestroyed}   ·   Escorpiones: {summary.ScorpionsDestroyed}"
        };
        card.AddChild(stats);

        var retryBtn = new Button { Text = "Reintentar misma semilla (R)" };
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

        var label = new Label
        {
            Text = "Zoom pantalla:",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        row.AddChild(label);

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
        var backdrop = new ColorRect
        {
            Color = new Color(0, 0, 0, 0.74f)
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var margin = new MarginContainer();
        margin.SetAnchorsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 16);
        margin.AddThemeConstantOverride("margin_right", 16);
        margin.AddThemeConstantOverride("margin_top", 16);
        margin.AddThemeConstantOverride("margin_bottom", 16);
        backdrop.AddChild(margin);

        var center = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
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
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(560f, vpH - 28f)),
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        panel.AddChild(scroll);

        var card = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(card);

        var h = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Word };
        h.AddThemeFontSizeOverride("font_size", 18);
        card.AddChild(h);

        var sub = new Label { Text = subtitle, HorizontalAlignment = HorizontalAlignment.Center, AutowrapMode = TextServer.AutowrapMode.Word };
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
