using System;
using System.Collections.Generic;
using System.Linq;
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
        ChampionshipState championship,
        WeatherCondition preferredWeather,
        float currentUiScale,
        bool currentRacingLine,
        Action<float> onUiScaleChanged,
        Action<bool> onRacingLineChanged,
        Action<CircuitDefinition, RaceMode, RaceLengthPreset, WeatherState, TireCompound, string, bool, bool, bool> onStart,
        Action onShowChampionship,
        Action onShowInstructions,
        Action onShowCredits,
        Action<CircuitDefinition, RaceMode, RaceLengthPreset, WeatherState, TireCompound, string, bool, bool, IReadOnlyList<QualifyingResult>>? onStartWithGrid = null)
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
        modeSelect.AddItem("Contrarreloj (coche fantasma · Ghost Lap)");
        card.AddChild(new Label { Text = "Modo de juego:" });
        card.AddChild(modeSelect);

        var lengthSelect = new OptionButton();
        lengthSelect.AddItem("Sprint (3 vueltas)");
        lengthSelect.AddItem("Rápida (5 vueltas)");
        lengthSelect.AddItem("Media (12 vueltas)");
        lengthSelect.AddItem("Distancia real 100% (vueltas reales)");
        lengthSelect.AddItem("Larga (25% de la distancia real)");
        lengthSelect.AddItem("Muy larga (50% de la distancia real)");
        lengthSelect.Select(1);
        card.AddChild(new Label { Text = "Duración de carrera:" });
        card.AddChild(lengthSelect);

        var weatherSelect = new OptionButton();
        weatherSelect.AddItem("Seco");
        weatherSelect.AddItem("Lluvia (Intermedio)");
        weatherSelect.AddItem("Lluvia intensa");
        weatherSelect.AddItem("Nublado");
        weatherSelect.Select(preferredWeather == WeatherCondition.Rain ? 1 : 0);
        card.AddChild(new Label { Text = "Clima inicial (Seco / Lluvia):" });
        card.AddChild(weatherSelect);

        var weatherOptions = new[]
        {
            WeatherState.Seco,
            WeatherState.LluviaLigera,
            WeatherState.LluviaIntensa,
            WeatherState.Nublado
        };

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

        var local2PCheck = new CheckBox
        {
            Text = "2 Jugadores Local (P1: WASD · P2: Flechas)",
            ButtonPressed = false
        };
        card.AddChild(local2PCheck);

        var qualyCheck = new CheckBox
        {
            Text = "Clasificación previa a 1 vuelta (Qualy -> Parrilla)",
            ButtonPressed = false
        };
        card.AddChild(qualyCheck);

        var champStatusText = championship.SeasonCompleted
            ? $"Campeonato 24/24 GP completado"
            : $"Campeonato: Ronda {championship.CurrentRound}/{ChampionshipState.TotalRounds} ({championship.CurrentCircuit.Name})";
        var champHint = new Label { Text = champStatusText, HorizontalAlignment = HorizontalAlignment.Center };
        champHint.AddThemeFontSizeOverride("font_size", 11);
        champHint.AddThemeColorOverride("font_color", _palette.TextMuted);
        card.AddChild(champHint);

        var startBtn = new Button { Text = "INICIAR GRAN PREMIO", CustomMinimumSize = new GodotVec2(0, 42) };
        startBtn.Pressed += () =>
        {
            if (filtered.Count == 0) return;
            var circuit = filtered[Math.Clamp(circuitSelect.Selected, 0, filtered.Count - 1)];
            var mode = (RaceMode)Math.Clamp(modeSelect.Selected, 0, 3);
            var len = (RaceLengthPreset)Math.Clamp(lengthSelect.Selected, 0, 5);
            var weather = weatherOptions[Math.Clamp(weatherSelect.Selected, 0, weatherOptions.Length - 1)];
            var tire = (TireCompound)Math.Clamp(tireSelect.Selected, 0, 4);
            string driverCode = TeamCatalog.Drivers[Math.Clamp(driverSelect.Selected, 0, TeamCatalog.Drivers.Count - 1)].Code;
            onStart(circuit, mode, len, weather, tire, driverCode, lineCheck.ButtonPressed, local2PCheck.ButtonPressed, qualyCheck.ButtonPressed);
        };
        card.AddChild(startBtn);

        var q123Btn = new Button { Text = "Simular Q1 / Q2 / Q3 → Ver parrilla" };
        q123Btn.Pressed += () =>
        {
            if (filtered.Count == 0) return;
            var circuit = filtered[Math.Clamp(circuitSelect.Selected, 0, filtered.Count - 1)];
            var mode = (RaceMode)Math.Clamp(modeSelect.Selected, 0, 3);
            var len = (RaceLengthPreset)Math.Clamp(lengthSelect.Selected, 0, 5);
            var weather = weatherOptions[Math.Clamp(weatherSelect.Selected, 0, weatherOptions.Length - 1)];
            var tire = (TireCompound)Math.Clamp(tireSelect.Selected, 0, 4);
            string driverCode = TeamCatalog.Drivers[Math.Clamp(driverSelect.Selected, 0, TeamCatalog.Drivers.Count - 1)].Code;
            var weekend = QualifyingSimulator.Run(circuit, TeamCatalog.Drivers, weather, seed: 2026, playerDriverCode: driverCode);
            ShowWeekendQualifyingResults(
                weekend,
                onStartRace: () =>
                {
                    if (onStartWithGrid != null)
                    {
                        onStartWithGrid(circuit, mode, len, weather, tire, driverCode, lineCheck.ButtonPressed, local2PCheck.ButtonPressed, weekend.StartingGrid);
                    }
                    else
                    {
                        onStart(circuit, mode, len, weather, tire, driverCode, lineCheck.ButtonPressed, local2PCheck.ButtonPressed, false);
                    }
                });
        };
        card.AddChild(q123Btn);

        var champBtn = new Button { Text = "Clasificación del Campeonato (24 GP)" };
        champBtn.Pressed += onShowChampionship;
        card.AddChild(champBtn);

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
        bool rotateWithCar,
        bool reducedMotion,
        bool muted,
        Action<F1PaletteId> onPaletteChanged,
        Action<float> onUiScaleChanged,
        Action<bool> onRacingLineChanged,
        Action<CameraViewMode> onCameraModeChanged,
        Action<bool> onRotateWithCarChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onResume,
        Action onRestart,
        Action onShowChampionship,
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
        card.AddChild(new Label { Text = "Paleta visual:", AutowrapMode = TextServer.AutowrapMode.Word, CustomMinimumSize = new GodotVec2(10, 0) });
        card.AddChild(palSelect);

        var lineCheck = new CheckBox { Text = "Mostrar trazada ideal en pista", ButtonPressed = showRacingLine };
        lineCheck.Toggled += pressed => onRacingLineChanged(pressed);
        card.AddChild(lineCheck);

        var camModes = new[]
        {
            CameraViewMode.TopDown2DRacing,
            CameraViewMode.Arcade2D,
            CameraViewMode.MapaCircuito,
            CameraViewMode.Arcade3D
        };
        var camSelect = new OptionButton();
        camSelect.AddItem("2D Racing (Cenital UR2D / GeneRally · por defecto)");
        camSelect.AddItem("Arcade 2D (Cenital cercana con monoplazas grandes)");
        camSelect.AddItem("Mapa del Circuito (Panorámica completa)");
        camSelect.AddItem("Arcade 3D (Vista trasera tipo OutRun / Monaco GP)");
        int selCam = Array.IndexOf(camModes, cameraMode);
        camSelect.Select(selCam >= 0 ? selCam : 0);
        camSelect.ItemSelected += idx => onCameraModeChanged(camModes[Math.Clamp((int)idx, 0, camModes.Length - 1)]);
        card.AddChild(new Label { Text = "Vista de cámara (V):", AutowrapMode = TextServer.AutowrapMode.Word, CustomMinimumSize = new GodotVec2(10, 0) });
        card.AddChild(camSelect);

        var rotateCheck = new CheckBox
        {
            Text = "Orientación cenital: rotar con el coche (O) — si se desactiva, norte arriba (GeneRally)",
            ButtonPressed = rotateWithCar
        };
        rotateCheck.Toggled += pressed => onRotateWithCarChanged(pressed);
        card.AddChild(rotateCheck);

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

        var champBtn = new Button { Text = "Clasificación del Campeonato (24 GP)" };
        champBtn.Pressed += onShowChampionship;
        card.AddChild(champBtn);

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
        var (backdrop, card) = CreateModal("INSTRUCCIONES DE PILOTAJE", "Guía rápida de controles, vista 2D Racing, DRS, ERS, neumáticos y boxes");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0),
            Text =
                "• Conducción (1P): ↑↓←→ o WASD (acelerar, frenar y girar). Física a paso fijo independiente del framerate.\n" +
                "• Vista cenital 2D Racing (por defecto): estilo Ultimate Racing 2D / GeneRally con zoom dinámico según la velocidad, asfalto texturizado, pianos rojo/blanco, grava, césped, barreras de neumáticos, tribunas, parrilla pintada y garajes por escudería.\n" +
                "• Orientación de cámara (O): alterna entre fija (norte arriba, estilo GeneRally) o rotada con el monoplaza. Tecla V cicla entre 2D Racing, Arcade 2D, Mapa del Circuito y Arcade 3D.\n" +
                "• Superficies y recuperación: asfalto y pit ofrecen agarre óptimo; pianos algo menor; grava y césped frenan y sueltan polvo. Si sales de pista y te quedas atascado, la recuperación suave te devuelve al asfalto (también manual con R).\n" +
                "• Modo 2 Jugadores Local: P1 con WASD (E/Espacio ERS, F DRS, B BOX, R reincorporar) y P2 con Flechas (Enter ERS, / DRS, M BOX, Retroceso reincorporar). La cámara 2D Racing ajusta zoom y centro automáticamente para encuadrar a ambos.\n" +
                "• ERS Overtake: Mantener Espacio o E para potencia máxima MGU-K. Q cambia entre BUILD, BALANCED y OVERTAKE.\n" +
                "• DRS y Rebufo: F activa/desactiva el DRS en zonas verdes (< 1.0 s). Ir detrás de otro coche (< 35 m, < 22°) activa rebufo aerodinámico.\n" +
                "• Daño y Boxes: Los choques fuertes dañan el alerón delantero y la carrocería (subviraje y menor velocidad punta, chispas y humo). Pulsa B para pedir BOXES (~2.6 s): cambia el compuesto, restaura desgaste al 0% y repara alerón y chasis al 100%. Teclas 1–5 eligen compuesto (1=Blando, 2=Medio, 3=Duro, 4=Intermedio, 5=Lluvia).\n" +
                "• Carrera larga: Elige Sprint (3v), Rápida (5v), Media (12v), Larga (25%), Muy larga (50%) o Distancia real (100%). La IA gestiona desgaste, paradas y puede cometer errores ocasionales.\n" +
                "• Contrarreloj (Ghost Lap) y Qualy: graba tu mejor vuelta fantasma en Contrarreloj y clasifica a 1 vuelta para definir la parrilla de 20 coches.\n" +
                "• Campeonato (24 GP): Puntuación oficial F1 (25–18–15–12–10–8–6–4–2–1) para Pilotos (20) y Constructores (10).\n" +
                "• Accesibilidad: Ctrl++ / Ctrl+- / Ctrl+0 ajustan el zoom global de interfaz (100%–200%), 3 paletas (incluyendo Alto Contraste). F1 abre o cierra estas instrucciones. P o Esc abren Pausa.\n\n" +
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
        var (backdrop, card) = CreateModal("CRÉDITOS — F1 GRAN PREMIO TÁCTICO", "AI-Games Series · v1.0.0 · GNU GPL-3.0");
        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0),
            Text =
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: GNU GPL-3.0 — Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (GPL-3.0)\n\n" +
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

    public void ShowChampionshipStandings(
        ChampionshipState championship,
        Action? onStartNextRound = null,
        Action? onResetChampionship = null)
    {
        var drivers = championship.GetDriverStandings();
        var constructors = championship.GetConstructorStandings();
        string title = championship.SeasonCompleted
            ? "CAMPEONATO F1 — TEMPORADA COMPLETA (24/24)"
            : $"CLASIFICACIÓN DEL CAMPEONATO — RONDA {championship.CurrentRound}/{ChampionshipState.TotalRounds}";
        string subtitle = championship.SeasonCompleted
            ? $"Campeón Pilotos: {drivers[0].Name} ({drivers[0].Points} pts) · Constructores: {constructors[0].TeamName} ({constructors[0].Points} pts)"
            : $"Siguiente GP: {championship.CurrentCircuit.Name} ({championship.CurrentCircuit.City}) · Puntuación oficial: 25-18-15-12-10-8-6-4-2-1";

        var (backdrop, card) = CreateModal(title, subtitle);

        var driversTitle = new Label { Text = "CAMPEONATO DE PILOTOS (20)" };
        driversTitle.AddThemeFontSizeOverride("font_size", 12);
        driversTitle.AddThemeColorOverride("font_color", _palette.PrimaryAccent);
        card.AddChild(driversTitle);

        var driverLines = new List<string>(drivers.Count);
        foreach (var d in drivers)
        {
            driverLines.Add($"P{d.Position:00}  {d.Code} #{d.Number,-2}  {d.Name,-18}  {d.Points,4} pts  ({d.Wins}V / {d.Podiums}P)");
        }
        var driverTable = new Label
        {
            Text = string.Join("\n", driverLines),
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        driverTable.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(driverTable);

        card.AddChild(new HSeparator());

        var teamsTitle = new Label { Text = "CAMPEONATO DE CONSTRUCTORES (10)" };
        teamsTitle.AddThemeFontSizeOverride("font_size", 12);
        teamsTitle.AddThemeColorOverride("font_color", _palette.SecondaryAccent);
        card.AddChild(teamsTitle);

        var teamLines = new List<string>(constructors.Count);
        foreach (var t in constructors)
        {
            teamLines.Add($"P{t.Position:00}  {t.TeamName,-28}  {t.Points,4} pts  ({t.Wins}V)");
        }
        var teamTable = new Label
        {
            Text = string.Join("\n", teamLines),
            AutowrapMode = TextServer.AutowrapMode.Off
        };
        teamTable.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(teamTable);

        card.AddChild(new HSeparator());

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        if (!championship.SeasonCompleted && onStartNextRound != null)
        {
            var nextBtn = new Button { Text = $"Correr Ronda {championship.CurrentRound}: {championship.CurrentCircuit.City}", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            nextBtn.Pressed += () => { ClearAll(); onStartNextRound(); };
            row.AddChild(nextBtn);
        }
        if (onResetChampionship != null)
        {
            var resetBtn = new Button { Text = "Reiniciar temporada", SizeFlagsHorizontal = SizeFlags.ExpandFill };
            resetBtn.Pressed += () => { Pop(); onResetChampionship(); };
            row.AddChild(resetBtn);
        }
        card.AddChild(row);

        var closeBtn = new Button { Text = "Cerrar (Esc)" };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);
        Push(backdrop, closeBtn);
    }

    public void ShowWeekendQualifyingResults(QualifyingWeekendResult weekend, Action onStartRace)
    {
        var playerEntry = weekend.StartingGrid.FirstOrDefault(r => r.IsPlayer);
        string sub = playerEntry != null
            ? $"{weekend.CircuitName} · Pole: {weekend.PoleDriverCode} ({F1Session.FormatLapTime(weekend.PoleLapTimeSec)}) · Tu salida: P{playerEntry.GridPosition}"
            : $"{weekend.CircuitName} · Pole: {weekend.PoleDriverCode} ({F1Session.FormatLapTime(weekend.PoleLapTimeSec)})";
        var (backdrop, card) = CreateModal("CLASIFICACIÓN Q1 / Q2 / Q3", sub);

        var q3Title = new Label { Text = "Q3 — TOP 10 (PARRILLA P1–P10)" };
        q3Title.AddThemeFontSizeOverride("font_size", 12);
        q3Title.AddThemeColorOverride("font_color", _palette.PurpleFastest);
        card.AddChild(q3Title);
        var q3Lines = weekend.Q3Results.Select(e =>
            $"P{e.Position:00}  {e.Code}  {e.DriverName,-18}  {F1Session.FormatLapTime(e.LapTimeSec)}{(e.IsPlayer ? "  ◀ TÚ" : "")}");
        var q3Label = new Label { Text = string.Join("\n", q3Lines), AutowrapMode = TextServer.AutowrapMode.Off };
        q3Label.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(q3Label);

        card.AddChild(new HSeparator());

        var q2Title = new Label { Text = "Q2 ELIMINADOS (PARRILLA P11–P15)" };
        q2Title.AddThemeFontSizeOverride("font_size", 12);
        q2Title.AddThemeColorOverride("font_color", _palette.Warning);
        card.AddChild(q2Title);
        var q2Lines = weekend.Q2Eliminated.Select((e, i) =>
            $"P{11 + i:00}  {e.Code}  {e.DriverName,-18}  {F1Session.FormatLapTime(e.LapTimeSec)}{(e.IsPlayer ? "  ◀ TÚ" : "")}");
        var q2Label = new Label { Text = string.Join("\n", q2Lines), AutowrapMode = TextServer.AutowrapMode.Off };
        q2Label.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(q2Label);

        card.AddChild(new HSeparator());

        var q1Title = new Label { Text = "Q1 ELIMINADOS (PARRILLA P16–P20)" };
        q1Title.AddThemeFontSizeOverride("font_size", 12);
        q1Title.AddThemeColorOverride("font_color", _palette.Critical);
        card.AddChild(q1Title);
        var q1Lines = weekend.Q1Eliminated.Select((e, i) =>
            $"P{16 + i:00}  {e.Code}  {e.DriverName,-18}  {F1Session.FormatLapTime(e.LapTimeSec)}{(e.IsPlayer ? "  ◀ TÚ" : "")}");
        var q1Label = new Label { Text = string.Join("\n", q1Lines), AutowrapMode = TextServer.AutowrapMode.Off };
        q1Label.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(q1Label);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var goBtn = new Button { Text = "Largar Gran Premio con esta parrilla", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        goBtn.Pressed += () => { ClearAll(); onStartRace(); };
        var backBtn = new Button { Text = "Volver", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        backBtn.Pressed += Pop;
        row.AddChild(goBtn);
        row.AddChild(backBtn);
        card.AddChild(row);

        Push(backdrop, goBtn);
    }

    public void ShowQualifyingGrid(IReadOnlyList<QualifyingResult> results, string circuitName, Action onStartRace, Action onMainMenu)
    {
        var playerRes = results.FirstOrDefault(r => r.IsPlayer);
        string title = playerRes != null
            ? $"PARRILLA DE SALIDA — CLASIFICAS P{playerRes.GridPosition}"
            : "PARRILLA DE SALIDA — CLASIFICACIÓN";
        var (backdrop, card) = CreateModal(title, $"{circuitName} · Resultados de Clasificación a 1 vuelta");

        var lines = new List<string>(results.Count);
        foreach (var r in results)
        {
            string tag = r.IsPlayer ? "  ◀ TÚ" : "";
            lines.Add($"P{r.GridPosition:00}  {r.Code}  {r.DriverName,-18}  {F1Session.FormatLapTime(r.LapTimeSec)}{tag}");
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
        var goBtn = new Button { Text = "Largar Gran Premio (5 luces)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        goBtn.Pressed += () => { ClearAll(); onStartRace(); };
        var menuBtn = new Button { Text = "Menú principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        menuBtn.Pressed += onMainMenu;
        row.AddChild(goBtn);
        row.AddChild(menuBtn);
        card.AddChild(row);

        Push(backdrop, goBtn);
    }

    public void ShowSummary(RaceSummary summary, Action onRestart, Action onMainMenu, Action? onShowChampionship = null)
    {
        var (backdrop, card) = CreateModal(
            $"BANDERA A CUADROS — P{summary.PlayerPosition}",
            $"{summary.CircuitName} · {summary.TotalLaps} vueltas · Mejor Vuelta: {summary.FastestLapCode} ({F1Session.FormatLapTime(summary.FastestLapTime)})");

        int earnedPts = ChampionshipState.PointsForPosition(summary.PlayerPosition);
        string champBonus = summary.Mode == RaceMode.Campeonato ? $"  ·  Puntos GP: +{earnedPts}" : "";
        var stats = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text =
                $"Tu mejor vuelta: {F1Session.FormatLapTime(summary.PlayerBestLap)}\n" +
                $"Tiempo total: {F1Session.FormatLapTime(summary.PlayerTotalTime)}  ·  Paradas en boxes: {summary.PlayerPitStops}{champBonus}"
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

        if (onShowChampionship != null)
        {
            var champBtn = new Button { Text = "Ver Clasificación del Campeonato (24 GP)" };
            champBtn.Pressed += onShowChampionship;
            card.AddChild(champBtn);
        }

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
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        h.AddThemeFontSizeOverride("font_size", 18);
        card.AddChild(h);

        var sub = new Label
        {
            Text = subtitle,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0)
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
