using System;
using System.Collections.Generic;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Atc.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private RadarPalette _palette = RadarTheme.MilitaryP31;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && ReferenceEquals(_stack.Peek(), _instructionsOverlay);

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        ProcessMode = ProcessModeEnum.Always;
    }

    public void AttachGameRoot(Control gameRoot) => _gameRoot = gameRoot;

    public void ApplyPalette(RadarPalette palette) => _palette = palette;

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
        IReadOnlyList<AirportDefinition> airports,
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<AirportDefinition, SessionMode, TrafficFlowMode, int> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal("ATC — AIR TRAFFIC CONTROL  v1.0.0", "Consola Táctica Militar PPI · 13 Aeropuertos Reales · 6 Zonas");

        // Control de zoom de pantalla visible desde el primer segundo (baja visión)
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        var regionSelect = new OptionButton();
        regionSelect.AddItem("Todas las zonas (13 aeropuertos)");
        var regions = new List<string>();
        foreach (var a in airports)
        {
            if (!regions.Contains(a.Region))
            {
                regions.Add(a.Region);
                regionSelect.AddItem(a.Region);
            }
        }
        card.AddChild(new Label { Text = "Zona mundial:" });
        card.AddChild(regionSelect);

        var airportSelect = new OptionButton();
        var filteredAirports = new List<AirportDefinition>();

        void PopulateAirports(string? regionFilter)
        {
            airportSelect.Clear();
            filteredAirports.Clear();
            foreach (var a in airports)
            {
                if (regionFilter != null && a.Region != regionFilter)
                {
                    continue;
                }
                filteredAirports.Add(a);
                string diff = a.Difficulty switch
                {
                    1 => "Fácil",
                    2 => "Media",
                    3 => "Alta",
                    4 => "Difícil",
                    _ => "Experto"
                };
                string rwyLabel = a.EffectivePhysicalRunways == 1 ? "1 pista" : $"{a.EffectivePhysicalRunways} pistas";
                airportSelect.AddItem($"Nv.{a.Difficulty} ({diff}) · {rwyLabel} · {a.Icao} — {a.City} [{a.Region}]");
            }
            if (filteredAirports.Count > 0)
            {
                airportSelect.Select(0); // El más fácil de la zona seleccionado por defecto
            }
        }

        PopulateAirports(null);
        regionSelect.ItemSelected += idx =>
        {
            PopulateAirports(idx == 0 ? null : regionSelect.GetItemText((int)idx));
        };
        card.AddChild(new Label { Text = "Aeropuerto real (ordenado por complejidad y pistas):" });
        card.AddChild(airportSelect);

        var flowSelect = new OptionButton();
        flowSelect.AddItem("Ambos (Entrantes azules + Salientes blancos)");
        flowSelect.AddItem("Solo Entrantes (tarjetas azules)");
        flowSelect.AddItem("Solo Salientes (tarjetas blancas)");
        flowSelect.Select(0);
        card.AddChild(new Label { Text = "Flujo de tráfico:" });
        card.AddChild(flowSelect);

        var modeSelect = new OptionButton();
        modeSelect.AddItem("Oleadas (apertura progresiva de pistas)");
        modeSelect.AddItem("Tutorial (guiado / calma)");
        modeSelect.AddItem("Infinito (Endless)");
        card.AddChild(new Label { Text = "Modo de juego:" });
        card.AddChild(modeSelect);

        var seedInput = new SpinBox { MinValue = 1, MaxValue = 999999, Value = 2026 };
        card.AddChild(new Label { Text = "Semilla determinista:" });
        card.AddChild(seedInput);

        var startBtn = new Button { Text = "INICIAR CONSOLA PPI", CustomMinimumSize = new GodotVec2(0, 42) };
        startBtn.Pressed += () =>
        {
            if (filteredAirports.Count == 0)
            {
                return;
            }
            var airport = filteredAirports[airportSelect.Selected];
            var flow = flowSelect.Selected switch
            {
                1 => TrafficFlowMode.ArrivalsOnly,
                2 => TrafficFlowMode.DeparturesOnly,
                _ => TrafficFlowMode.Both
            };
            var mode = modeSelect.Selected switch
            {
                1 => SessionMode.Tutorial,
                2 => SessionMode.Infinito,
                _ => SessionMode.Oleadas
            };
            ClearAll();
            onStart(airport, mode, flow, (int)seedInput.Value);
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
            Text = "AI-Games Series v1.0.0 · Por Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · Google Antigravity · SOLO SIMULACIÓN",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(footer);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        RadarPaletteId currentPalette,
        float currentUiScale,
        bool sweepEnabled,
        float sweepOpacity,
        bool reducedMotion,
        bool muted,
        Action<RadarPaletteId> onPalette,
        Action<float> onUiScaleChanged,
        Action<bool> onSweepEnabled,
        Action<float> onSweepOpacity,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Configura la consola sin perder la partida.");

        card.AddChild(new Label { Text = "Zoom global de pantalla (baja visión):" });
        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));

        var sweepCheck = new CheckBox { Text = "Efecto de escaneo del radar (Barrido PPI)", ButtonPressed = sweepEnabled };
        sweepCheck.Toggled += pressed => onSweepEnabled(pressed);
        card.AddChild(sweepCheck);

        var paletteBox = new OptionButton();
        paletteBox.AddItem(RadarTheme.MilitaryP31.Name);
        paletteBox.AddItem(RadarTheme.TacticalAmber.Name);
        paletteBox.AddItem(RadarTheme.TraconGraphite.Name);
        paletteBox.Select((int)currentPalette);
        paletteBox.ItemSelected += idx => onPalette((RadarPaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta táctica:" });
        card.AddChild(paletteBox);

        var sweepSlider = new HSlider { MinValue = 0.0, MaxValue = 0.40, Step = 0.02, Value = sweepOpacity };
        sweepSlider.ValueChanged += v => onSweepOpacity((float)v);
        card.AddChild(new Label { Text = "Intensidad de barrido PPI:" });
        card.AddChild(sweepSlider);

        var rmCheck = new CheckBox { Text = "Movimiento reducido (detener barrido/pulsos)", ButtonPressed = reducedMotion };
        rmCheck.Toggled += pressed => onReducedMotion(pressed);
        card.AddChild(rmCheck);

        var muteCheck = new CheckBox { Text = "Silenciar audio táctico", ButtonPressed = muted };
        muteCheck.Toggled += pressed => onMuted(pressed);
        card.AddChild(muteCheck);

        var resumeBtn = new Button { Text = "Reanudar (Esc)" };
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

        var menuBtn = new Button { Text = "Cambiar aeropuerto / Menú" };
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
        var (backdrop, card) = CreateModal("INSTRUCCIONES DEL JUEGO", "Guía completa de operación — ATC v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "1. OBJETIVO Y AEROPUERTOS\n" +
                "Dirige con seguridad todo el tráfico entrante (aterrizajes) y saliente (despegues) manteniendo la separación reglamentaria, respetando altitud mínima, zonas de exclusión y clima.\n" +
                "• Catálogo de 13 aeropuertos reales en 6 zonas del mundo, ordenados por complejidad y número de pistas (de 1 a 6 pistas físicas).\n" +
                "• El aeropuerto más fácil inicia seleccionado por defecto. Puedes cambiar de aeropuerto o de flujo (Ambos / Solo Entrantes / Solo Salientes) desde el menú o la barra superior.\n" +
                "• Apertura progresiva: cada partida comienza con 1 pista para aterrizar (ARR) y 1 pista para despegar (DEP); al avanzar de oleada/dificultad se desbloquean más pistas.\n\n" +
                "2. TARJETAS DE VUELO (PANEL DERECHO)\n" +
                "• Azules: vuelos entrantes (ENTRANTE). Blancas: vuelos salientes (SALIENTE).\n" +
                "• Cada tarjeta muestra el indicativo, modelo real de aeronave, nivel de vuelo, velocidad, pista asignada y código squawk.\n" +
                "• La tarjeta seleccionada se resalta con un borde punteado animado (o fijo si Movimiento Reducido está activo), sincronizado con el círculo punteado giratorio del radar.\n" +
                "• Al pasar el ratón sobre cualquier tarjeta aparece un popup ampliado al 200 % sin cambiar ningún zoom global ni del radar.\n" +
                "• El panel no se redimensiona manualmente: usa el botón ⤢ 50% / ⤡ Normal para maximizarlo al 50 % de la pantalla (2 columnas) o volver al tamaño por defecto.\n\n" +
                "3. CONTROLES DEL RADAR CON RATÓN\n" +
                "• Clic izquierdo sobre avión o tarjeta: seleccionar vuelo y mostrar su ruta histórica completa (PathHistory).\n" +
                "• Arrastrar desde un avión: previsualizar y asignar nuevo rumbo (HDG). Soltar sobre un fix/waypoint: directo a punto (DCT).\n" +
                "• Rueda del ratón dentro del radar: zoom exclusivo del radar (0.45x–6.0x).\n" +
                "• Doble clic izquierdo dentro del radar: restablecer zoom del radar a 1.0x centrado.\n" +
                "• Arrastrar con clic derecho: regla táctica RBL (rumbo magnético y distancia en NM).\n" +
                "• Clic derecho corto sobre un avión: menú contextual rápido (HDG ±15°, HOLD, ILS, G/A, IDENT, Corregir Colación, Escribir comando por texto).\n\n" +
                "4. CONSOLA DE COMANDOS POR TEXTO (ATC REAL)\n" +
                "Los controles/botones manuales de altitud fueron reemplazados por la consola de comandos en el panel derecho.\n" +
                "• Formato: [INDICATIVO] <COMANDO> [PARÁMETRO] ...  (si omites el indicativo se aplica al vuelo seleccionado; puedes encadenar varios comandos en una sola línea).\n" +
                "• Enfocar consola: pulsa / o Enter · Autocompletar: Tab (indicativos, fixes/VOR, pistas y comandos) · Enviar: Enter · Historial: ↑ / ↓ · Salir de la caja: Esc.\n" +
                "• Altitud: A 6000 · ALT 4000 · FL080 · A 80 (valores ≤400 se interpretan en cientos de pies; rango 1,000–40,000 ft; 250 KIAS automático bajo 10,000 ft).\n" +
                "• Rumbo: H 270 · HDG 090 · H +15 / H -15 · L 20 (virar izquierda) · R 30 (virar derecha).\n" +
                "• Velocidad: S 200 · SPD 180 · VEL 220 (80–450 kt IAS).\n" +
                "• Directo a VOR / Fix: DCT MGA · D XOLOT · DIR VOR  (si tras D escribes un número como D 5000 se interpreta como descenso).\n" +
                "• Espera (Holding): HOLD (VOR/fix cercano) · HOLD MGA · HOLD XOLOT L (virajes izquierda; derecha por defecto).\n" +
                "• Aproximación ILS: ILS (pista asignada) · ILS 10 · APP 28L.\n" +
                "• Despegue: DESP · DESP 10 · TO 28R.\n" +
                "• Frustrada (Go-Around): GA · GOAROUND.\n" +
                "• Transpondedor e Ident: SQ 2410 (4 dígitos octales 0–7) · IDENT / ID.\n" +
                "• Cancelar instrucción pendiente: CANCEL · CXL.\n" +
                "• Corregir colación (+75 pts): FIX · CORREGIR · READBACK.\n" +
                "• Traspasos de sector: CON / CONTACT (+50 pts, acusa contacto inicial en entradas marcadas [CON]) · HO / HANDOFF (+100 pts, libera salidas marcadas [HO] al superar FL160 o ≥ 18 NM).\n" +
                "• Cambiar configuración de pistas (global, sin vuelo): CFG 1 · CFG 2.\n" +
                "• Ejemplos prácticos:\n" +
                "  - A 5000  →  bajar/subir vuelo seleccionado a 5,000 ft.\n" +
                "  - FL090  →  Nivel de Vuelo 090 (9,000 ft).\n" +
                "  - AUR104 H 270 A 6000 S 190  →  rumbo 270°, 6,000 ft y 190 kt al vuelo AUR104.\n" +
                "  - 104 ILS 10  →  autorizar ILS pista 10 usando sufijo único del indicativo.\n\n" +
                "5. CÓDIGOS DE TRANSPONDEDOR (SQUAWK)\n" +
                "• 7700: Emergencia general (prioridad absoluta y borde rojo).\n" +
                "• 7600: Falla de radio (NORDO — ignora órdenes y sigue su ruta/altitud).\n" +
                "• 7500: Interferencia ilícita / secuestro.\n" +
                "• 1200 / 7000: Tráfico VFR. 7400: Intruso UAS/dron. 7777: Tránsito militar.\n" +
                "• PSR ONLY: eco primario sin Modo C (altitud desconocida).\n\n" +
                "6. ALERTAS Y SEGURIDAD\n" +
                "• CA / PROX: conflicto de separación horizontal/vertical.\n" +
                "• Estela turbulenta OACI: en aproximación final se exige mayor distancia detrás de Heavy y Super.\n" +
                "• MSAW: avión por debajo de la altitud mínima de seguridad.\n" +
                "• EXCLUSIÓN (P/R/D/TFR): zonas 3D prohibidas/restringidas/peligrosas (puedes sobrevolarlas por encima de su techo).\n" +
                "• WX: células meteorológicas que conviene rodear (aviso en banner si cruzan la senda ILS de 0–10 NM). Combustible: atiende avisos MINIMUM FUEL.\n\n" +
                "7. ACCESIBILIDAD Y ATAJOS DE TECLADO\n" +
                "• / o Enter: enfocar la consola de comandos por texto (↑/↓ historial, Esc salir del cuadro).\n" +
                "• Zoom global (baja visión): botones A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%).\n" +
                "• Barrido: ON/OFF: activa o desactiva el efecto de escaneo del radar PPI.\n" +
                "• VOR/ILS: ON/OFF y Espacios: ON/OFF: muestra/oculta balizas VOR/DME, plumas ILS (OM/MM) y CTR/TMA/aeropuertos cercanos.\n" +
                "• Replay 60s: pausa y revisa los últimos 60 segundos del radar.\n" +
                "• Atajos rápidos EuroScope: Q/E viraje ±15°, L autorizar ILS, G motor y al aire, O espera en VOR, T despegar, K corregir colación.\n" +
                "• Cartillas (C): abre el visor EFB (IAP, STAR, SID, AD) con perfil vertical y overlay en radar.\n" +
                "• J-Ring (J): anillos de separación alrededor de las aeronaves.\n" +
                "• Tab / Shift+Tab: ciclar vuelos. 1–9: seleccionar vuelo por número de tarjeta.\n" +
                "• Espacio: pausar/reanudar. + / - (sin Ctrl): velocidad del reloj (1x–8x).\n" +
                "• R: centrar vista del radar. F1: abrir estas instrucciones. Esc: cerrar ventana o abrir Ajustes.\n\n" +
                "SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL."
        };
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · ATC v1.0.0");

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n\n" +
                "Motor y tecnología:\n" +
                "• Godot Engine 4.5 (.NET) — Godot.NET.Sdk/4.5.0\n" +
                "• C# / .NET 8 (Atc.Simulation + Atc.GodotUi)\n" +
                "• Shader GLSL 2D de barrido militar PPI\n" +
                "• xUnit para verificación determinista\n" +
                "• Desarrollado con Google Antigravity / Google Gemini\n\n" +
                "Fuentes aeronáuticas de referencia:\n" +
                "• OurAirports (CC0 / Dominio Público)\n" +
                "• FAA CIFP (Dominio Público — Not for Navigation)\n" +
                "• Referencias públicas OACI/FAA (sin PDFs comerciales)\n\n" +
                "SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL."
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
            summary.EndedByFailure ? "FIN DE TURNO — INCIDENTES CRÍTICOS" : "TURNO COMPLETADO",
            $"{summary.AirportIcao} · {summary.Mode} · Semilla {summary.Seed}");

        int mins = (int)(summary.ElapsedSeconds / 60);
        int secs = (int)(summary.ElapsedSeconds % 60);
        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Motivo: {summary.EndReason}\n" +
                $"Calificación AAR: {summary.Grade}  ·  Seguridad: {summary.SafetyScore}/100  ·  Eficiencia: {summary.EfficiencyScore}/100\n" +
                $"Tiempo: {mins:00}:{secs:00}  ·  Puntuación: {summary.Score}  ·  Colaciones corregidas: {summary.ReadbacksCorrected}\n" +
                $"Aterrizajes: {summary.LandingsCompleted}  ·  Salidas: {summary.DeparturesCompleted}\n" +
                $"Go-Arounds: {summary.GoArounds}  ·  Infracciones CA: {summary.CriticalIncidents}  ·  Zonas: {summary.ZoneViolations}\n\n" +
                "Eventos clave:\n" +
                string.Join("\n", summary.KeyEvents)
        };
        card.AddChild(stats);

        var retryBtn = new Button { Text = "Repetir misma semilla" };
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
            Color = new Color(0, 0, 0, 0.72f)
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
        float panelW = Math.Min(540f, vpW);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(Math.Min(300f, panelW), 0),
            SizeFlagsHorizontal = SizeFlags.ShrinkCenter
        };
        panel.AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(_palette.Surface, _palette.PrimaryPhosphor, 2, 6, 14));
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
