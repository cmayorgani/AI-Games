using System;
using System.Collections.Generic;
using EagleLander.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace EagleLander.GodotUi;

/// <summary>
/// Pila de modales con bloqueo de foco/ratón y ScrollContainer adaptable a zoom 100%-200%.
/// </summary>
public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private GamePalette _palette = GameTheme.ApolloP31;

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
        IReadOnlyList<CelestialBody> bodies,
        string selectedBodyId,
        FlightControlMode selectedMode,
        bool infiniteFuel,
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<CelestialBody, FlightControlMode, int, bool> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "EAGLE LANDER — DESCENSO LUNAR  v1.0.0",
            "5 Astros Reales · Control Clásico & Simulación Apollo · AI-Games Series");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var bodySelect = new OptionButton { ClipText = true };
        int initialBodyIdx = 0;
        for (int i = 0; i < bodies.Count; i++)
        {
            var b = bodies[i];
            bodySelect.AddItem($"Nv.{b.Difficulty} ({b.DifficultyLabel}) · {b.Name} — {b.SiteName} ({b.GravityMps2:0.00} m/s²)");
            if (b.Id == selectedBodyId)
            {
                initialBodyIdx = i;
            }
        }
        bodySelect.Select(initialBodyIdx);

        var apolloSelect = new OptionButton { ClipText = true };
        apolloSelect.AddItem("— Libre (usar destino planetario arriba) —");
        int initialApolloIdx = 0;
        for (int i = 0; i < ApolloCatalog.Missions.Count; i++)
        {
            var m = ApolloCatalog.Missions[i];
            apolloSelect.AddItem($"{m.Name} ({m.Year}) · {m.SiteName} · Nv.{m.Difficulty}");
            if (m.Id == selectedBodyId)
            {
                initialApolloIdx = i + 1;
            }
        }
        apolloSelect.Select(initialApolloIdx);

        var bodyDesc = new Label
        {
            Text = initialApolloIdx > 0
                ? ApolloCatalog.Missions[initialApolloIdx - 1].Description
                : bodies[initialBodyIdx].Description,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        bodyDesc.AddThemeFontSizeOverride("font_size", 12);
        bodyDesc.Modulate = _palette.TextMuted;

        var seedInput = new SpinBox { MinValue = 1, MaxValue = 999999, Value = initialApolloIdx > 0 ? ApolloCatalog.Missions[initialApolloIdx - 1].Seed : 2026 };

        bodySelect.ItemSelected += idx =>
        {
            if (idx >= 0 && idx < bodies.Count)
            {
                apolloSelect.Select(0);
                bodyDesc.Text = bodies[(int)idx].Description;
            }
        };
        apolloSelect.ItemSelected += idx =>
        {
            if (idx > 0 && idx <= ApolloCatalog.Missions.Count)
            {
                var m = ApolloCatalog.Missions[(int)idx - 1];
                bodyDesc.Text = $"{m.Name} ({m.Year}) — {m.Description}";
                seedInput.Value = m.Seed;
            }
            else if (bodySelect.Selected >= 0 && bodySelect.Selected < bodies.Count)
            {
                bodyDesc.Text = bodies[bodySelect.Selected].Description;
            }
        };

        card.AddChild(new Label { Text = "Destino planetario (ordenado por dificultad):" });
        card.AddChild(bodySelect);
        card.AddChild(new Label { Text = "Misión histórica Apollo 11–17:" });
        card.AddChild(apolloSelect);
        card.AddChild(bodyDesc);

        var modeSelect = new OptionButton { ClipText = true };
        modeSelect.AddItem("Clásico Asistido (←/→ propulsores, ↑ motor)");
        modeSelect.AddItem("Simulación Apollo (Q/E rotación RCS, W/S empuje 0–100%)");
        modeSelect.Select(selectedMode == FlightControlMode.SimulacionApollo ? 1 : 0);
        card.AddChild(new Label { Text = "Modo de control de vuelo:" });
        card.AddChild(modeSelect);

        var infCheck = new CheckBox
        {
            Text = "Combustible infinito (modo práctica)",
            ButtonPressed = infiniteFuel
        };
        card.AddChild(infCheck);

        card.AddChild(new Label { Text = "Semilla determinista de terreno:" });
        card.AddChild(seedInput);

        var startBtn = new Button
        {
            Text = "INICIAR DESCENSO",
            CustomMinimumSize = new GodotVec2(0, 44)
        };
        startBtn.Pressed += () =>
        {
            var body = apolloSelect.Selected > 0
                ? ApolloCatalog.Missions[apolloSelect.Selected - 1].Body
                : bodies[bodySelect.Selected];
            var mode = modeSelect.Selected == 1
                ? FlightControlMode.SimulacionApollo
                : FlightControlMode.ClasicoAsistido;
            bool inf = infCheck.ButtonPressed;
            int seed = (int)seedInput.Value;
            ClearAll();
            onStart(body, mode, seed, inf);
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
        GamePaletteId currentPalette,
        float currentUiScale,
        bool reducedMotion,
        bool muted,
        Action<GamePaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configura la consola sin perder la misión.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var paletteBox = new OptionButton();
        paletteBox.AddItem(GameTheme.ApolloP31.Name);
        paletteBox.AddItem(GameTheme.DskyAmber.Name);
        paletteBox.AddItem(GameTheme.HighContrast.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((GamePaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta táctica DSKY:" });
        card.AddChild(paletteBox);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (menos partículas/parpadeo)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio procedural", ButtonPressed = muted };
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

        var menuBtn = new Button { Text = "Cambiar destino / Menú" };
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
        var (backdrop, card) = CreateModal("INSTRUCCIONES DEL JUEGO", "Guía completa — Eagle Lander v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. OBJETIVO\n" +
                "Lleva el módulo Eagle hasta una plataforma horizontal segura (PAD x1 / x2 / x3 o BARCAZA en la Tierra) controlando la velocidad vertical, horizontal, inclinación y combustible restante.\n\n" +
                "2. LOS 5 ASTROS REALES\n" +
                "• Nv.1 Luna — Mar de la Tranquilidad (1.62 m/s²): sin atmósfera ni viento.\n" +
                "• Nv.2 Europa — Grietas Hielo (1.31 m/s²): baja gravedad y plataformas más estrechas.\n" +
                "• Nv.3 Marte — Cráter Jezero (3.72 m/s²): atmósfera tenue, arrastre y viento lateral.\n" +
                "• Nv.4 Titán — Lagos de Metano (1.35 m/s²): niebla densa y ráfagas impredecibles.\n" +
                "• Nv.5 Tierra — Plataforma Oceánica (9.81 m/s²): alta gravedad, viento marino y barcaza oscilante.\n\n" +
                "3. MODOS DE CONTROL\n" +
                "• Clásico Asistido: ↑ enciende el motor principal; ← activa el propulsor izquierdo (empuja →); → activa el propulsor derecho (empuja ←). La cápsula se mantiene vertical.\n" +
                "• Simulación Apollo: W/S o ↑/↓ regulan el empuje continuo (0%–100%); Q/E o ←/→ rotan el módulo con propulsores RCS. Al aterrizar la inclinación debe ser ≤ 6°.\n\n" +
                "4. TELEMETRÍA DSKY Y ALARMAS 1201 / 1202\n" +
                "• Cada parámetro crítico incluye icono y color: ✓ seguro, ▲ precaución, ✕ fuera de límite.\n" +
                "• La masa disminuye al consumir combustible (mayor aceleración al final del descenso) y el panel muestra el Δv restante estimado según Tsiolkovsky.\n" +
                "• Durante el descenso pueden dispararse alarmas de sobrecarga Apollo 1201 / 1202. Pulsa PRO (o Enter) para reconocerlas y ganar bonificación.\n" +
                "• Bajo 30 m AGL con el motor encendido se levanta una pluma de polvo de regolito o rocío marino.\n\n" +
                "5. MINIMAPA, CÁMARA Y ACCESIBILIDAD\n" +
                "• El minimapa superior muestra el perfil completo del terreno, los pads y una flecha al pad más cercano.\n" +
                "• La cámara hace zoom automático suave según la altitud. Puedes ajustarla con la rueda del ratón y restablecer con doble clic izquierdo.\n" +
                "• Zoom global de pantalla: botones A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%).\n" +
                "• Paletas disponibles: Apollo P31 (Verde), Ámbar DSKY y Alto Contraste (Baja Visión).\n\n" +
                "6. ATAJOS DE TECLADO\n" +
                "• Espacio: iniciar descenso (en espera) · Enter: PRO (reconocer alarma 1201/1202).\n" +
                "• P / Esc: pausa y ajustes (o cerrar ventana superior).\n" +
                "• R: reiniciar con la misma semilla · F1: abrir o cerrar estas instrucciones."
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
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · Eagle Lander v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Motor y herramientas:\n" +
                "• Godot 4.5 .NET (Godot.NET.Sdk/4.5.0)\n" +
                "• C# / .NET 8 (EagleLander.Simulation + EagleLander.GodotUi)\n" +
                "• Audio procedural con AudioStreamGenerator (sin archivos externos)\n" +
                "• xUnit para pruebas deterministas de física y terreno\n" +
                "• Desarrollado con Google Antigravity / Google Gemini"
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
            summary.LandedSafely ? "CONTACTO CONFIRMADO — ÉXITO" : "MISIÓN TERMINADA — SINIESTRO",
            $"{summary.BodyName} ({summary.SiteName}) · Semilla {summary.Seed}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        string modeText = summary.ControlMode == FlightControlMode.ClasicoAsistido
            ? "Clásico Asistido"
            : "Simulación Apollo";

        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Resultado: {summary.Reason}\n" +
                $"Modo: {modeText}  ·  Tiempo: {mins:00}:{secs:00}\n" +
                $"Puntuación: {summary.Score} pts  ·  Plataforma: {summary.PadLabel} (x{summary.PadMultiplier})\n" +
                $"VSPD contacto: {summary.TouchdownVerticalSpeedMps:+0.0;-0.0;0.0} m/s  ·  HSPD: {summary.TouchdownHorizontalSpeedMps:+0.0;-0.0;0.0} m/s\n" +
                $"Inclinación: {summary.TouchdownTiltDeg:+0.0;-0.0;0.0}°  ·  Precisión centro: {summary.CenterAccuracy * 100:0}%\n" +
                $"Combustible restante: {summary.FuelRemainingPercent:0.0}%  ·  Δv: {summary.DeltaVRemainingMps:0} m/s\n" +
                $"Alarmas Apollo: {summary.AlarmsCleared}/{summary.AlarmsTriggered} reconocidas\n\n" +
                "Registro de eventos:\n" +
                string.Join("\n", summary.KeyEvents)
        };
        card.AddChild(stats);

        if (summary.TelemetryLog is { Count: >= 2 } log)
        {
            var chartTitle = new Label
            {
                Text = "Gráfica de Telemetría de Descenso (Altitud / Vel. Vertical)",
                HorizontalAlignment = HorizontalAlignment.Center
            };
            chartTitle.AddThemeFontSizeOverride("font_size", 12);
            card.AddChild(chartTitle);

            var chart = new TelemetryGraphControl(log, _palette)
            {
                CustomMinimumSize = new GodotVec2(0, 148),
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            card.AddChild(chart);
        }

        var retryBtn = new Button { Text = "Reintentar misma semilla (R)" };
        retryBtn.Pressed += () => { ClearAll(); onRetry(); };
        card.AddChild(retryBtn);

        var menuBtn = new Button { Text = "Cambiar destino / Menú" };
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
        var backdrop = new ColorRect { Color = new Color(0, 0, 0, 0.72f) };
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
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.PrimaryPhosphor, 2, 6, 14));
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

    private sealed partial class TelemetryGraphControl : Control
    {
        private readonly IReadOnlyList<TelemetrySample> _samples;
        private readonly GamePalette _palette;

        public TelemetryGraphControl(IReadOnlyList<TelemetrySample> samples, GamePalette palette)
        {
            _samples = samples;
            _palette = palette;
            MouseFilter = MouseFilterEnum.Ignore;
        }

        public override void _Draw()
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.SpaceBackground);
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Border, false, 1.2f);
            if (_samples.Count < 2 || Size.X < 60 || Size.Y < 60)
            {
                return;
            }

            float padL = 42f, padR = 42f, padT = 18f, padB = 22f;
            float plotW = MathF.Max(10f, Size.X - padL - padR);
            float plotH = MathF.Max(10f, Size.Y - padT - padB);

            double maxTime = Math.Max(0.1, _samples[^1].Time - _samples[0].Time);
            double minTime = _samples[0].Time;
            double maxAlt = 10.0;
            double maxAbsVy = 2.0;
            for (int i = 0; i < _samples.Count; i++)
            {
                if (_samples[i].Altitude > maxAlt) maxAlt = _samples[i].Altitude;
                double av = Math.Abs(_samples[i].VerticalSpeed);
                if (av > maxAbsVy) maxAbsVy = av;
            }

            Color grid = _palette.Border with { A = 0.35f };
            for (int g = 0; g <= 4; g++)
            {
                float gy = padT + plotH * (g / 4f);
                DrawLine(new GodotVec2(padL, gy), new GodotVec2(padL + plotW, gy), grid, 1.0f);
            }

            var altPts = new GodotVec2[_samples.Count];
            var vyPts = new GodotVec2[_samples.Count];
            for (int i = 0; i < _samples.Count; i++)
            {
                float tx = padL + (float)((_samples[i].Time - minTime) / maxTime) * plotW;
                float ay = padT + plotH * (1f - (float)Math.Clamp(_samples[i].Altitude / maxAlt, 0.0, 1.0));
                float vyNorm = (float)Math.Clamp(Math.Abs(_samples[i].VerticalSpeed) / maxAbsVy, 0.0, 1.0);
                float vy = padT + plotH * (1f - vyNorm);
                altPts[i] = new GodotVec2(tx, ay);
                vyPts[i] = new GodotVec2(tx, vy);
            }

            Color altCol = _palette.PrimaryPhosphor;
            Color vyCol = _palette.Warning;
            DrawPolyline(altPts, altCol, 2.0f, antialiased: true);
            DrawPolyline(vyPts, vyCol, 1.8f, antialiased: true);

            Font font = ThemeDB.FallbackFont;
            DrawString(font, new GodotVec2(4, padT + 8), $"{maxAlt:0}m", HorizontalAlignment.Left, -1, 9, altCol);
            DrawString(font, new GodotVec2(4, padT + plotH), "0m", HorizontalAlignment.Left, -1, 9, altCol);
            DrawString(font, new GodotVec2(padL + plotW + 4, padT + 8), $"{maxAbsVy:0.0}m/s", HorizontalAlignment.Left, -1, 9, vyCol);
            DrawString(font, new GodotVec2(padL + plotW + 4, padT + plotH), "0", HorizontalAlignment.Left, -1, 9, vyCol);
            DrawString(font, new GodotVec2(padL, Size.Y - 5), "ALT (m)", HorizontalAlignment.Left, -1, 9, altCol);
            DrawString(font, new GodotVec2(padL + 64, Size.Y - 5), "|VY| (m/s)", HorizontalAlignment.Left, -1, 9, vyCol);
            DrawString(font, new GodotVec2(padL + plotW - 42, Size.Y - 5), $"T+{maxTime:0.0}s", HorizontalAlignment.Left, -1, 9, _palette.TextMuted);
        }
    }
}
