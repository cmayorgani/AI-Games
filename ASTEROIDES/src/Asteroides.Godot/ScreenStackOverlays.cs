using System;
using System.Collections.Generic;
using Asteroides.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Asteroides.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private SpacePalette _palette = GameTheme.NeonCyan;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;

    public void ApplyPalette(SpacePalette palette) => _palette = palette;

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
        float currentUiScale,
        bool inertiaAssist,
        bool mouseAim,
        int highScore,
        Action<float> onUiScaleChanged,
        Action<bool> onInertiaAssistChanged,
        Action<bool> onMouseAimChanged,
        Action<GameMode, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "ASTEROIDES — GRAVEDAD CERO  v1.0.0",
            $"Física newtoniana 0G · Espacio toroidal · Récord: {highScore:N0}");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var modeSelect = new OptionButton();
        modeSelect.AddItem("Oleadas (Progresivo con pausas de 2 s)");
        modeSelect.AddItem("Infinito (Supervivencia continua)");
        modeSelect.AddItem("Práctica (Vidas infinitas, ideal 0G)");
        card.AddChild(new Label { Text = "Modo de juego:" });
        card.AddChild(modeSelect);

        var seedInput = new LineEdit
        {
            Text = "2026",
            PlaceholderText = "Semilla numérica determinista"
        };
        card.AddChild(new Label { Text = "Semilla determinista:" });
        card.AddChild(seedInput);

        var assistCheck = new CheckBox
        {
            Text = "Asistencia de inercia (desactivada = 0G puro)",
            ButtonPressed = inertiaAssist
        };
        assistCheck.Toggled += pressed => onInertiaAssistChanged(pressed);
        card.AddChild(assistCheck);

        var mouseAimCheck = new CheckBox
        {
            Text = "Puntería opcional con ratón (vuelo desacoplado)",
            ButtonPressed = mouseAim
        };
        mouseAimCheck.Toggled += pressed => onMouseAimChanged(pressed);
        card.AddChild(mouseAimCheck);

        card.AddChild(new HSeparator());

        var startBtn = new Button { Text = "▶ Iniciar Partida" };
        startBtn.Pressed += () =>
        {
            var mode = (GameMode)Math.Clamp(modeSelect.Selected, 0, 2);
            int seed = int.TryParse(seedInput.Text.Trim(), out int parsed) ? parsed : 2026;
            ClearAll();
            onStart(mode, seed);
        };
        card.AddChild(startBtn);

        var instructionsBtn = new Button { Text = "Instrucciones del Juego (F1)" };
        instructionsBtn.Pressed += onShowInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onShowCredits;
        card.AddChild(creditsBtn);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        SpacePaletteId currentPalette,
        float currentUiScale,
        bool reducedMotion,
        bool muted,
        bool inertiaAssist,
        bool mouseAim,
        Action<SpacePaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action<bool> onInertiaAssist,
        Action<bool> onMouseAim,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configura la consola sin perder la partida.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.NeonCyan.Name);
        paletteBox.AddItem(GameTheme.PhosphorP31.Name);
        paletteBox.AddItem(GameTheme.HighContrast.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((SpacePaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta táctica:" });
        card.AddChild(paletteBox);

        var assistCheck = new CheckBox { Text = "Asistencia de inercia (freno suave automático)", ButtonPressed = inertiaAssist };
        assistCheck.Toggled += pressed => onInertiaAssist(pressed);
        card.AddChild(assistCheck);

        var mouseAimCheck = new CheckBox { Text = "Puntería opcional con ratón", ButtonPressed = mouseAim };
        mouseAimCheck.Toggled += pressed => onMouseAim(pressed);
        card.AddChild(mouseAimCheck);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (sin sacudida ni parpadeos)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio táctico", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        card.AddChild(new HSeparator());

        var resumeBtn = new Button { Text = "Reanudar (Esc / P)" };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar misma semilla" };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        card.AddChild(restartBtn);

        var instructionsBtn = new Button { Text = "Instrucciones del Juego (F1)" };
        instructionsBtn.Pressed += onInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onCredits;
        card.AddChild(creditsBtn);

        var menuBtn = new Button { Text = "Menú Principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop)
        {
            Pop();
            return;
        }

        var (backdrop, card) = CreateModal("INSTRUCCIONES DEL JUEGO", "Guía completa — ASTEROIDES — Gravedad Cero v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. FÍSICA DE GRAVEDAD CERO REAL (0G)\n" +
                "• Sin fricción: al soltar las teclas de empuje, la nave conserva exactamente su velocidad y dirección indefinidamente.\n" +
                "• La línea punteada desde la nave indica tu vector real de deriva.\n" +
                "• Para frenar o invertir rumbo, aplica empuje contrario o mantén Shift (freno inercial).\n" +
                "• El espacio es toroidal (1920×1080): al salir por un borde reapareces por el opuesto.\n\n" +
                "2. CONTROLES\n" +
                "• Flechas o WASD: propulsores en 4 direcciones y diagonales (la nave apunta a la última dirección de empuje).\n" +
                "• Espacio: disparar láser alineado a la proa (o al ratón si activas puntería opcional).\n" +
                "• Shift: freno inercial (amortiguador retro-cohete).\n" +
                "• P / Esc: pausar y abrir ajustes.\n" +
                "• F1: abrir/cerrar estas instrucciones.\n" +
                "• Ctrl++ / Ctrl+- / Ctrl+0: zoom global de la interfaz (100%–200%).\n\n" +
                "3. ASTEROIDES Y FRAGMENTACIÓN\n" +
                "• Rocoso: estándar; se divide conservando el momento lineal total (Colosal → Grande → Mediano → Pequeño → destruido).\n" +
                "• Metálico: requiere múltiples impactos y muestra grietas progresivas según su daño.\n" +
                "• Helado: más rápido y deja una estela azul cristalina.\n" +
                "• Volátil: núcleo pulsante; al destruirse desata una onda expansiva con reacción en cadena.\n\n" +
                "4. POTENCIADORES\n" +
                "• 2X (Doble Disparo): cañones gemelos durante 10 s.\n" +
                "• PF (Láser Perforante): atraviesa varios asteroides en línea durante 10 s.\n" +
                "• ES (Escudo Extra): recarga inmediatamente el escudo e invulnerabilidad breve.\n" +
                "• PC (Pulso de Choque): empuja radialmente todos los asteroides cercanos.\n\n" +
                "5. ESCUDO, COMBOS Y MODOS\n" +
                "• Tu nave cuenta con 3 vidas y 1 escudo regenerable automáticamente.\n" +
                "• Los aciertos consecutivos multiplican la puntuación; un disparo perdido reinicia el combo.\n" +
                "• Oleadas (pausa de 2 s entre rondas), Infinito (escalada continua) y Práctica (vidas infinitas)."
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · ASTEROIDES v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Motor y tecnología:\n" +
                "• Godot 4.5 .NET (Godot.NET.Sdk/4.5.0)\n" +
                "• C# .NET 8 (Asteroides.Simulation + Asteroides.GodotUi)\n" +
                "• xUnit para pruebas deterministas de física 0G\n" +
                "• Google Antigravity / Google Gemini\n\n" +
                "Audio procedural generado en tiempo real con AudioStreamGenerator (sin archivos externos)."
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(
        SessionSummary summary,
        Action onReplaySameSeed,
        Action onNewSeed,
        Action onMainMenu)
    {
        ClearAll();
        string subtitle = summary.IsNewHighScore
            ? "¡NUEVO RÉCORD PERSONAL!"
            : $"Récord histórico: {summary.HighScore:N0}";
        var (backdrop, card) = CreateModal("RESUMEN DE PARTIDA", subtitle);

        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Modo: {summary.Mode}  ·  Semilla: {summary.Seed}\n" +
                $"Puntuación final: {summary.Score:N0}\n" +
                $"Oleada alcanzada: {summary.WaveReached}  (Superadas: {summary.WavesCleared})\n" +
                $"Asteroides destruidos: {summary.AsteroidsDestroyed}\n" +
                $"Reacciones en cadena volátiles: {summary.ChainReactions}\n" +
                $"Disparos: {summary.ShotsHit}/{summary.ShotsFired}  (Precisión: {summary.AccuracyPercent:0.0}%)\n" +
                $"Combo máximo: {summary.MaxCombo}\n" +
                $"Duración: {summary.ElapsedSeconds:0.0} s"
        };
        card.AddChild(stats);

        card.AddChild(new HSeparator());

        var replayBtn = new Button { Text = "↺ Reintentar misma semilla" };
        replayBtn.Pressed += () => { ClearAll(); onReplaySameSeed(); };
        card.AddChild(replayBtn);

        var newSeedBtn = new Button { Text = "✦ Nueva semilla" };
        newSeedBtn.Pressed += () => { ClearAll(); onNewSeed(); };
        card.AddChild(newSeedBtn);

        var menuBtn = new Button { Text = "Menú Principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, replayBtn);
    }

    private HBoxContainer CreateZoomRow(float currentScale, Action<float> onUiScaleChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        float scale = currentScale;
        var valueBtn = new Button { Text = $"{(int)MathF.Round(scale * 100f)}%", SizeFlagsHorizontal = SizeFlags.ExpandFill };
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
