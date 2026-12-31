using System;
using System.Collections.Generic;
using Godot;
using Pinball.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Pinball.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private PinballPalette _palette = GameTheme.NeonArcade1985;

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
    public void ApplyPalette(PinballPalette palette) => _palette = palette;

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

    public void ShowMainMenu(
        IReadOnlyList<TableDefinition> tables,
        string currentTableId,
        float currentUiScale,
        long highScore,
        Action<float> onUiScaleChanged,
        Action<TableDefinition, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "PINBALL — MESA ARCADE  v1.0.0",
            $"Física 240 Hz · 3 Mesas · Multibola · Récord: {highScore:N0} pts");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        card.AddChild(new Label { Text = "Selecciona tu mesa:" });
        var tableSelect = new OptionButton();
        int selectedIdx = 0;
        for (int i = 0; i < tables.Count; i++)
        {
            var t = tables[i];
            tableSelect.AddItem($"{t.Name} — {t.Subtitle}");
            if (t.Id == currentTableId) selectedIdx = i;
        }
        tableSelect.Select(selectedIdx);
        card.AddChild(tableSelect);

        card.AddChild(new Label { Text = "Semilla determinista:" });
        var seedInput = new SpinBox { MinValue = 1, MaxValue = 999999, Value = 2026 };
        card.AddChild(seedInput);

        var startBtn = new Button { Text = "JUGAR AHORA", CustomMinimumSize = new GodotVec2(0, 44) };
        startBtn.Pressed += () =>
        {
            var table = tables[Math.Clamp(tableSelect.Selected, 0, tables.Count - 1)];
            ClearAll();
            onStart(table, (int)seedInput.Value);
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
            Text = "AI-Games Series v1.0.0 · Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        footer.Modulate = _palette.TextMuted;
        card.AddChild(footer);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        PinballPaletteId currentPalette,
        float currentUiScale,
        bool reducedMotion,
        bool muted,
        Action<PinballPaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configura la mesa sin perder tu partida.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.NeonArcade1985.Name);
        paletteBox.AddItem(GameTheme.EstacionEspacial.Name);
        paletteBox.AddItem(GameTheme.FaroRetro.Name);
        paletteBox.AddItem(GameTheme.HighContrast.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((PinballPaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(paletteBox);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (sin estela ni sacudida)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio arcade", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        var resumeBtn = new Button { Text = "Reanudar (Esc / P)" };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar partida (R)" };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        card.AddChild(restartBtn);

        var instructionsBtn = new Button { Text = "Instrucciones (F1)" };
        instructionsBtn.Pressed += onInstructions;
        card.AddChild(instructionsBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onCredits;
        card.AddChild(creditsBtn);

        var menuBtn = new Button { Text = "Cambiar mesa / Menú" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;

        var (backdrop, card) = CreateModal("INSTRUCCIONES — PINBALL", "Guía completa de juego y atajos");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. CONTROLES PRINCIPALES\n" +
                "• Flipper izquierdo: ← / Z / Shift Izquierdo (o clic en la mitad izquierda).\n" +
                "• Flipper derecho: → / M / / / Shift Derecho (o clic en la mitad derecha).\n" +
                "• Émbolo (Plunger): mantén Espacio o ↓ para cargar potencia y suelta para lanzar.\n" +
                "• Nudge (empujón): X o ↑. ¡Cuidado! 3 empujones rápidos activan TILT y apagan flippers y bumpers hasta que caiga la bola.\n" +
                "• Pausa / Ajustes: P o Esc. Reiniciar: R. Instrucciones: F1.\n" +
                "• Zoom global (baja visión): A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0.\n\n" +
                "2. REGLAS Y PUNTUACIÓN ARCADE\n" +
                "• Pop Bumpers (3): impulso radial + 100 × multiplicador.\n" +
                "• Slingshots (2): rebote diagonal activo + 150 × multiplicador.\n" +
                "• Blancos abatibles (4 Drop Targets): 250 × multiplicador cada uno. Al tumbar los 4 se reinician, sube el multiplicador (1→2→3→5→8), ganas 2,000 × mult y se activa MULTIBOLA (hasta 3 bolas simultáneas) con JACKPOT de 10,000 pts.\n" +
                "• Carriles superiores A-I-G: los flippers rotan las luces (lane change). Al encender los 3 ganas +5,000 pts, sube el multiplicador y se enciende el KICKBACK izquierdo.\n" +
                "• Kickback (outlane izquierdo): mientras esté encendido (KB), si la bola entra al outlane izquierdo la dispara hacia arriba salvándola y se apaga.\n" +
                "• Tiro de habilidad (SKILL SHOT): lanza entre 72% y 88% de carga y entra en un carril superior para +2,500 pts.\n" +
                "• Ball Save (8 s): si la bola cae en los primeros 8 segundos tras el lanzamiento, se relanza gratis automáticamente.\n" +
                "• Bola extra: automática al alcanzar 50,000 puntos.\n\n" +
                "3. TRES MESAS TEMÁTICAS\n" +
                "• Neón Arcade 1985: física equilibrada clásica con 3 bumpers en triángulo y targets a la izquierda.\n" +
                "• Estación Espacial (Cyan/Violeta): mayor gravedad, 4 bumpers orbitales y banco de targets a la derecha.\n" +
                "• Faro Retro (Ámbar/Azul Marino): flippers más amplios, 3 bumpers en arco y targets divididos."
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
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · Pinball v1.0.0");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Tecnología y herramientas:\n" +
                "• Godot 4.5 .NET (Godot.NET.Sdk/4.5.0)\n" +
                "• C# .NET 8 (Pinball.Simulation + Pinball.GodotUi)\n" +
                "• Audio procedural AudioStreamGenerator\n" +
                "• xUnit (verificación determinista de física a 240 Hz)\n" +
                "• Google Antigravity / Google Gemini"
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(PinballSummary summary, Action onRetry, Action onMenu)
    {
        var (backdrop, card) = CreateModal(
            "GAME OVER — RESUMEN DE PARTIDA",
            $"{summary.TableName} · Semilla {summary.Seed}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        string highlightsText = summary.Highlights.Count > 0
            ? string.Join("\n", summary.Highlights)
            : "Sin hitos destacados en esta partida.";

        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Puntuación final: {summary.FinalScore:N0} pts\n" +
                $"Récord guardado: {summary.HighScore:N0} pts\n" +
                $"Tiempo: {mins:00}:{secs:00}  ·  Bolas jugadas: {summary.BallsPlayed}\n" +
                $"Multiplicador máx.: x{summary.MaxMultiplier}  ·  Bumpers: {summary.BumperHits}\n" +
                $"Bancos completados: {summary.DropBanksCompleted}  ·  A-I-G: {summary.RolloversCompleted}\n" +
                $"Multibolas: {summary.MultiballsTriggered}  ·  Ball Saves: {summary.BallSaves}  ·  Kickbacks: {summary.KickbacksTriggered}  ·  Tilts: {summary.Tilts}\n\n" +
                $"Hitos:\n{highlightsText}"
        };
        card.AddChild(stats);

        var retryBtn = new Button { Text = "Jugar de nuevo (misma mesa)" };
        retryBtn.Pressed += () => { ClearAll(); onRetry(); };
        card.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Cambiar mesa / Menú" };
        menuBtn.Pressed += onMenu;
        card.AddChild(menuBtn);

        Push(backdrop, retryBtn);
    }

    private Control CreateZoomRow(float initialScale, Action<float> onUiScaleChanged)
    {
        float scale = Mathf.Clamp(MathF.Round(initialScale * 4f) / 4f, 1.0f, 2.0f);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);

        row.AddChild(new Label { Text = "Zoom pantalla:", SizeFlagsHorizontal = SizeFlags.ExpandFill });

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
        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.76f) };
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
        float panelW = Math.Min(540f, vpW);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Math.Min(300f, panelW), 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.PrimaryAccent, 2, 6, 14));
        center.AddChild(panel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(540f, vpH - 28f)),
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
