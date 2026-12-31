using System;
using System.Collections.Generic;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Pila de modales accesibles con captura de foco/ratón y ScrollContainer:
/// Menú principal (24 circuitos reales), Pausa/Ajustes, Instrucciones (F1), Créditos y Resumen.
/// </summary>
public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private F1Palette _palette = GameTheme.BroadcastTv;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;
    public void ApplyPalette(F1Palette palette) => _palette = palette;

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
        IReadOnlyList<CircuitDefinition> circuits,
        float currentUiScale,
        bool currentRacingLine,
        Action<float> onUiScaleChanged,
        Action<bool> onRacingLineChanged,
        Action<CircuitDefinition, RaceMode, RaceLengthPreset, WeatherState, TireCompound, string, bool> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "F1 — GRAN PREMIO TÁCTICO  v1.0.0",
            "24 Circuitos Reales 2025–2026 · Parrilla de 20 Coches · Simulación Aerodinámica y Estrategia");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        // Filtro por región
        var regionSelect = new OptionButton();
        regionSelect.AddItem($"Todas las regiones ({circuits.Count} circuitos)");
        foreach (var reg in CircuitCatalog.Regions)
        {
            regionSelect.AddItem(reg);
        }
        card.AddChild(new Label { Text = "Región del calendario:" });
        card.AddChild(regionSelect);

        var circuitSelect = new OptionButton();
        var filtered = new List<CircuitDefinition>();

        void PopulateCircuits(string? regionFilter)
        {
            circuitSelect.Clear();
            filtered.Clear();
            foreach (var c in circuits)
            {
                if (regionFilter != null && c.Region != regionFilter) continue;
                filtered.Add(c);
                circuitSelect.AddItem($"Dif.{c.Difficulty} · {c.Name} ({c.City}) — {c.LengthKm:0.000} km · {c.Turns}C · {c.DrsZones} DRS");
            }
            if (filtered.Count > 0) circuitSelect.Select(0);
        }

        PopulateCircuits(null);
        regionSelect.ItemSelected += idx => PopulateCircuits(idx == 0 ? null : regionSelect.GetItemText((int)idx));
        card.AddChild(new Label { Text = "Circuito real:" });
        card.AddChild(circuitSelect);

        // Modo y duración
        var modeSelect = new OptionButton();
        modeSelect.AddItem("Gran Premio (20 coches · salida 5 luces)");
        modeSelect.AddItem("Clasificación (DRS libre · 3 vueltas)");
        modeSelect.AddItem("Campeonato (puntuación progresiva)");
        card.AddChild(new Label { Text = "Modo de juego:" });
        card.AddChild(modeSelect);

        var lengthSelect = new OptionButton();
        lengthSelect.AddItem("Sprint (3 vueltas)");
        lengthSelect.AddItem("Rápida (5 vueltas)");
        lengthSelect.AddItem("Media (12 vueltas)");
        lengthSelect.AddItem("Completa (vueltas reales)");
        lengthSelect.Select(1);
        card.AddChild(new Label { Text = "Duración de carrera:" });
        card.AddChild(lengthSelect);

        var weatherSelect = new OptionButton();
        weatherSelect.AddItem("Seco");
        weatherSelect.AddItem("Nublado");
        weatherSelect.AddItem("Lluvia ligera");
        weatherSelect.AddItem("Lluvia intensa");
        card.AddChild(new Label { Text = "Clima inicial:" });
        card.AddChild(weatherSelect);

        var tireSelect = new OptionButton();
        foreach (var t in TireCatalog.All)
        {
            tireSelect.AddItem(t.DisplayName);
        }
        tireSelect.Select(0);
        card.AddChild(new Label { Text = "Neumático de salida:" });
        card.AddChild(tireSelect);

        var driverSelect = new OptionButton();
        int defaultDriverIdx = 0;
        for (int i = 0; i < TeamCatalog.Drivers.Count; i++)
        {
            var drv = TeamCatalog.Drivers[i];
            var tm = TeamCatalog.GetTeam(drv.TeamId);
            driverSelect.AddItem($"{drv.Code} #{drv.Number} · {drv.Name} — {tm.Name}");
            if (drv.Code == "HAM") defaultDriverIdx = i;
        }
        driverSelect.Select(defaultDriverIdx);
        card.AddChild(new Label { Text = "Escudería y piloto:" });
        card.AddChild(driverSelect);

        var lineCheck = new CheckBox
        {
            Text = "Mostrar trazada ideal / zonas de frenada",
            ButtonPressed = currentRacingLine
        };
        lineCheck.Toggled += pressed => onRacingLineChanged(pressed);
        card.AddChild(lineCheck);

        var startBtn = new Button { Text = "INICIAR GRAN PREMIO", CustomMinimumSize = new GodotVec2(0, 42) };
        startBtn.Pressed += () =>
        {
            if (filtered.Count == 0) return;
            var circuit = filtered[Math.Clamp(circuitSelect.Selected, 0, filtered.Count - 1)];
            var mode = (RaceMode)Math.Clamp(modeSelect.Selected, 0, 2);
            var len = (RaceLengthPreset)Math.Clamp(lengthSelect.Selected, 0, 3);
            var weather = (WeatherState)Math.Clamp(weatherSelect.Selected, 0, 3);
            var tire = (TireCompound)Math.Clamp(tireSelect.Selected, 0, 4);
            string driverCode = TeamCatalog.Drivers[Math.Clamp(driverSelect.Selected, 0, TeamCatalog.Drivers.Count - 1)].Code;
            onStart(circuit, mode, len, weather, tire, driverCode, lineCheck.ButtonPressed);
        };
        card.AddChild(startBtn);

        var btnRow = new HBoxContainer();
        btnRow.AddThemeConstantOverride("separation", 8);
        var instrBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        instrBtn.Pressed += onShowInstructions;
        var creditsBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        creditsBtn.Pressed += onShowCredits;
        btnRow.AddChild(instrBtn);
        btnRow.AddChild(creditsBtn);
        card.AddChild(btnRow);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        F1PaletteId currentPalette,
        float currentUiScale,
        bool showRacingLine,
        CameraViewMode cameraMode,
        bool reducedMotion,
        bool muted,
        Action<F1PaletteId> onPaletteChanged,
        Action<float> onUiScaleChanged,
        Action<bool> onRacingLineChanged,
        Action<CameraViewMode> onCameraModeChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onResume,
        Action onRestart,
        Action onShowInstructions,
        Action onShowCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Accesibilidad visual, cámara, audio y controles");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var palSelect = new OptionButton();
        palSelect.AddItem(GameTheme.BroadcastTv.Name);
        palSelect.AddItem(GameTheme.PitWallP31.Name);
        palSelect.AddItem(GameTheme.HighContrast.Name);
        palSelect.Select((int)currentPalette);
        palSelect.ItemSelected += idx => onPaletteChanged((F1PaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(palSelect);

        var lineCheck = new CheckBox { Text = "Mostrar trazada ideal en pista", ButtonPressed = showRacingLine };
        lineCheck.Toggled += pressed => onRacingLineChanged(pressed);
        card.AddChild(lineCheck);

        var camSelect = new OptionButton();
        camSelect.AddItem("Arcade 3D (Vista trasera tipo OutRun / Monaco GP)");
        camSelect.AddItem("Arcade 2D (Cenital cercana con monoplazas grandes)");
        camSelect.AddItem("Mapa del Circuito (Panorámica completa)");
        camSelect.Select((int)cameraMode);
        camSelect.ItemSelected += idx => onCameraModeChanged((CameraViewMode)(int)idx);
        card.AddChild(new Label { Text = "Vista de cámara (V):" });
        card.AddChild(camSelect);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (detiene animaciones)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotionChanged(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio procedural", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMutedChanged(pressed);
        card.AddChild(muteCheck);

        card.AddChild(new HSeparator());

        var resumeBtn = new Button { Text = "Reanudar carrera (Esc / P)" };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Reiniciar Gran Premio" };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        card.AddChild(restartBtn);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var instrBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        instrBtn.Pressed += onShowInstructions;
        var creditsBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        creditsBtn.Pressed += onShowCredits;
        row.AddChild(instrBtn);
        row.AddChild(creditsBtn);
        card.AddChild(row);

        var menuBtn = new Button { Text = "Volver al menú principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, resumeBtn);
    }

    public void ShowInstructions()
    {
        var (backdrop, card) = CreateModal("INSTRUCCIONES DE PILOTAJE", "Guía rápida de controles, DRS, ERS, neumáticos y boxes");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "• Conducción: ↑↓←→ o WASD (acelerar, frenar y girar).\n" +
                "• ERS Overtake: Mantener Espacio o E para potencia máxima MGU-K.\n" +
                "• Mapa ERS: Q cambia entre BUILD (recarga), BALANCED y OVERTAKE.\n" +
                "• DRS: F activa/desactiva el alerón trasero en zonas verdes DRS (< 1.0 s del coche de delante o libre en Clasificación).\n" +
                "• Parada en boxes: B solicita/cancela BOX en la vuelta actual. Teclas 1–5 eligen el compuesto (1=Blando, 2=Medio, 3=Duro, 4=Intermedio, 5=Lluvia).\n" +
                "• Cámara: V cicla entre Arcade 3D (vista trasera tipo Super Monaco GP), Arcade 2D (cenital cercana) y Mapa del Circuito. Rueda del ratón hace zoom en vistas 2D, doble clic restablece.\n" +
                "• Reincorporación: R devuelve el monoplaza al centro de la trazada si te sales o atascas.\n" +
                "• Accesibilidad: Ctrl++ / Ctrl+- / Ctrl+0 ajustan el zoom global de interfaz (100%–200%). Pasa el ratón por la torre de tiempos para ver la tarjeta ampliada al 200%.\n" +
                "• F1 abre o cierra estas instrucciones. P o Esc abren Pausa y Ajustes.\n\n" +
                "Consejo táctico: En Ciudad de México (2240 m) la menor densidad del aire aumenta la velocidad punta pero reduce carga aerodinámica en curvas."
        };
        text.AddThemeFontSizeOverride("font_size", 13);
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar instrucciones (F1 / Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS — F1 GRAN PREMIO TÁCTICO", "AI-Games Series · v1.0.0 · Licencia MIT");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Herramientas: Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini\n\n" +
                "Nota: Las 10 escuderías y 20 pilotos se representan con sus colores y dorsales característicos. " +
                "Los 24 circuitos representan trazados esquemáticos inspirados en datos públicos del calendario."
        };
        text.AddThemeFontSizeOverride("font_size", 13);
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);
        Push(backdrop, closeBtn);
    }

    public void ShowSummary(RaceSummary summary, Action onRestart, Action onMainMenu)
    {
        var (backdrop, card) = CreateModal(
            $"BANDERA A CUADROS — P{summary.PlayerPosition}",
            $"{summary.CircuitName} · {summary.TotalLaps} vueltas · Mejor Vuelta: {summary.FastestLapCode} ({F1Session.FormatLapTime(summary.FastestLapTime)})");

        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Tu mejor vuelta: {F1Session.FormatLapTime(summary.PlayerBestLap)}\n" +
                $"Tiempo total: {F1Session.FormatLapTime(summary.PlayerTotalTime)}  ·  Paradas en boxes: {summary.PlayerPitStops}"
        };
        stats.AddThemeFontSizeOverride("font_size", 14);
        card.AddChild(stats);
        card.AddChild(new HSeparator());

        var podiumTitle = new Label { Text = "CLASIFICACIÓN FINAL (20 COCHES)" };
        podiumTitle.AddThemeFontSizeOverride("font_size", 12);
        podiumTitle.AddThemeColorOverride("font_color", _palette.TextMuted);
        card.AddChild(podiumTitle);

        var lines = new List<string>();
        foreach (var e in summary.Classification)
        {
            string tag = e.IsPlayer ? "  ◀ TÚ" : "";
            string fl = e.HasFastestLap ? " [FL]" : "";
            string gap = e.Position == 1 ? "LÍDER" : $"+{e.GapToLeaderSec:0.000}s";
            lines.Add($"P{e.Position:00}  {e.Code}  {e.DriverName,-18}  {gap,9}  [{TireCatalog.Get(e.Compound).Code}]  {e.PitStops}P{fl}{tag}");
        }

        var table = new Label
        {
            Text = string.Join("\n", lines),
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        table.AddThemeFontSizeOverride("font_size", 12);
        card.AddChild(table);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var restartBtn = new Button { Text = "Correr de nuevo", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        restartBtn.Pressed += () => { ClearAll(); onRestart(); };
        var menuBtn = new Button { Text = "Menú principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBtn.Pressed += onMainMenu;
        row.AddChild(restartBtn);
        row.AddChild(menuBtn);
        card.AddChild(row);

        Push(backdrop, restartBtn);
    }

    private HBoxContainer CreateZoomRow(float currentScale, Action<float> onUiScaleChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "Zoom interfaz:", SizeFlagsHorizontal = SizeFlags.ExpandFill });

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

        float vpW = Math.Max(340f, GetViewportRect().Size.X - 64f);
        float vpH = Math.Max(280f, GetViewportRect().Size.Y - 64f);
        float panelW = Math.Min(620f, vpW);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Math.Min(320f, panelW), 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.PrimaryAccent, 2, 6, 14));
        center.AddChild(panel);

        var scroll = new ScrollContainer
        {
            CustomMinimumSize = new GodotVec2(panelW - 28f, Math.Min(600f, vpH - 28f)),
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
