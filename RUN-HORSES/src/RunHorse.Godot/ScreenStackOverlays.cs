using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

public sealed record RaceLaunchConfig(
    RaceMode Mode,
    TournamentFormat Format,
    TrackConfig Track,
    int LaneCount,
    IReadOnlyList<LocalPlayerEntry> Players,
    IReadOnlyDictionary<string, string> CustomHorseNames);

/// <summary>
/// Pila de modales con ScrollContainer y trampa de foco/ratón para menú principal, pausa/ajustes,
/// instrucciones (F1), créditos y resumen Foto-Finish.
/// </summary>
public partial class ScreenStackOverlays : Control
{
    private readonly Stack<Control> _stack = new();
    private Control? _instructionsOverlay;
    private Control? _gameRoot;
    private GamePalette _palette = GameTheme.HipodromoClasico;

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
        float currentUiScale,
        Action<float> onUiScaleChanged,
        Action<RaceLaunchConfig> onStart,
        Action onShowInstructions,
        Action onShowCredits)
    {
        ClearAll();
        var (backdrop, card) = CreateModal(
            "RUN HORSE — HIPÓDROMO TÁCTICO  v1.0.0",
            "Sorteo Justo CSPRNG · Grand Prix Táctico · Foto-Finish 0.5x");

        card.AddChild(CreateZoomRow(currentUiScale, onUiScaleChanged));
        card.AddChild(new HSeparator());

        // Modo de juego
        var modeSelect = new OptionButton();
        modeSelect.AddItem("Sorteo Justo (100% equiprobable CSPRNG)");
        modeSelect.AddItem("Grand Prix Táctico (resistencia, rebufo y sprint)");
        card.AddChild(new Label { Text = "Modo de carrera:" });
        card.AddChild(modeSelect);

        // Formato de torneo
        var formatSelect = new OptionButton();
        formatSelect.AddItem("Carrera única (1)");
        formatSelect.AddItem("Copa 3 carreras (10-6-4-2-1)");
        formatSelect.AddItem("Copa 5 carreras (10-6-4-2-1)");
        card.AddChild(new Label { Text = "Formato:" });
        card.AddChild(formatSelect);

        // Carriles 4-8
        var lanesSpin = new SpinBox { MinValue = 4, MaxValue = 8, Step = 1, Value = 6 };
        card.AddChild(new Label { Text = "Cantidad de carriles (4 a 8):" });
        card.AddChild(lanesSpin);

        // Superficie, condición y distancia
        var trackRow = new HBoxContainer();
        trackRow.AddThemeConstantOverride("separation", 8);
        var surfSelect = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        surfSelect.AddItem("Césped");
        surfSelect.AddItem("Arena");
        surfSelect.AddItem("Sintética");
        trackRow.AddChild(surfSelect);

        var condSelect = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        condSelect.AddItem("Seco");
        condSelect.AddItem("Húmedo");
        condSelect.AddItem("Barro");
        trackRow.AddChild(condSelect);

        var distSelect = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        distSelect.AddItem("1000 m");
        distSelect.AddItem("1600 m");
        distSelect.AddItem("2400 m");
        distSelect.Select(1);
        trackRow.AddChild(distSelect);

        card.AddChild(new Label { Text = "Pista (superficie / clima / distancia):" });
        card.AddChild(trackRow);

        // Modo fiesta local opcional (1 a 6 jugadores)
        var playersSpin = new SpinBox { MinValue = 0, MaxValue = 6, Step = 1, Value = 0 };
        var playersHint = new Label
        {
            Text = "Jugadores locales (0 = solo espectador / caballos, 1–6 = nombres y elección):",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        card.AddChild(playersHint);
        card.AddChild(playersSpin);

        var playerRowsBox = new VBoxContainer();
        playerRowsBox.AddThemeConstantOverride("separation", 4);
        card.AddChild(playerRowsBox);

        var playerInputs = new List<(LineEdit NameEdit, OptionButton HorseSelect, OptionButton PaceSelect)>();

        void RebuildPlayerRows(int count)
        {
            foreach (var child in playerRowsBox.GetChildren())
            {
                child.QueueFree();
            }
            playerInputs.Clear();

            for (int i = 0; i < count; i++)
            {
                var row = new HBoxContainer();
                row.AddThemeConstantOverride("separation", 6);
                var nameEdit = new LineEdit
                {
                    PlaceholderText = $"Jugador {i + 1}",
                    Text = $"Jugador {i + 1}",
                    SizeFlagsHorizontal = SizeFlags.ExpandFill
                };
                var horseOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                foreach (var h in HorseCatalog.All)
                {
                    horseOpt.AddItem($"{h.NumberCode} · {h.Name}");
                }
                horseOpt.Select(i % HorseCatalog.All.Count);

                var paceOpt = new OptionButton();
                paceOpt.AddItem("Punta");
                paceOpt.AddItem("Acecho");
                paceOpt.AddItem("Remate");
                paceOpt.Select(1);

                row.AddChild(nameEdit);
                row.AddChild(horseOpt);
                row.AddChild(paceOpt);
                playerRowsBox.AddChild(row);
                playerInputs.Add((nameEdit, horseOpt, paceOpt));
            }
        }

        playersSpin.ValueChanged += val => RebuildPlayerRows((int)val);

        var startBtn = new Button
        {
            Text = "🏁 INICIAR CARRERA",
            CustomMinimumSize = new GodotVec2(0, 44)
        };
        startBtn.Pressed += () =>
        {
            var mode = modeSelect.Selected == 1 ? RaceMode.GrandPrixTactico : RaceMode.SorteoJusto;
            var format = formatSelect.Selected switch
            {
                1 => TournamentFormat.Cup3,
                2 => TournamentFormat.Cup5,
                _ => TournamentFormat.SingleRace
            };
            var surface = surfSelect.Selected switch
            {
                1 => TrackSurface.Arena,
                2 => TrackSurface.Sintetica,
                _ => TrackSurface.Cesped
            };
            var condition = condSelect.Selected switch
            {
                1 => TrackCondition.Humedo,
                2 => TrackCondition.Barro,
                _ => TrackCondition.Seco
            };
            var distance = distSelect.Selected switch
            {
                0 => RaceDistance.Sprint1000,
                2 => RaceDistance.Classic2400,
                _ => RaceDistance.Mile1600
            };

            var players = new List<LocalPlayerEntry>();
            foreach (var (nameEdit, horseOpt, paceOpt) in playerInputs)
            {
                var horse = HorseCatalog.All[Math.Clamp(horseOpt.Selected, 0, HorseCatalog.All.Count - 1)];
                var pace = paceOpt.Selected switch
                {
                    0 => PaceStyle.Punta,
                    2 => PaceStyle.Remate,
                    _ => PaceStyle.Acecho
                };
                string name = string.IsNullOrWhiteSpace(nameEdit.Text) ? $"Jugador {players.Count + 1}" : nameEdit.Text.Trim();
                players.Add(new LocalPlayerEntry(name, horse.Id, pace));
            }

            int lanes = Math.Max((int)lanesSpin.Value, Math.Min(8, Math.Max(4, players.Count)));
            var config = new RaceLaunchConfig(
                mode,
                format,
                new TrackConfig(surface, condition, distance),
                lanes,
                players,
                new Dictionary<string, string>());

            ClearAll();
            onStart(config);
        };
        card.AddChild(startBtn);

        var helpBtn = new Button { Text = "Instrucciones (F1)" };
        helpBtn.Pressed += onShowInstructions;
        card.AddChild(helpBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onShowCredits;
        card.AddChild(creditsBtn);

        var footer = new Label
        {
            Text = "AI-Games Series v1.0.0 · Carlos Mayorga Hernández (@cmayorgani)\nGodot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        card.AddChild(footer);

        Push(backdrop, startBtn);
    }

    public void ShowPauseSettings(
        GamePaletteId paletteId,
        float uiScale,
        bool reducedMotion,
        bool muted,
        Action<GamePaletteId> onPaletteChanged,
        Action<float> onUiScaleChanged,
        Action<bool> onReducedMotionChanged,
        Action<bool> onMutedChanged,
        Action onResume,
        Action onRestartRace,
        Action onShowInstructions,
        Action onShowCredits,
        Action onMainMenu)
    {
        var (backdrop, card) = CreateModal("PAUSA Y AJUSTES", "Accesibilidad visual, audio y control de sesión");

        card.AddChild(CreateZoomRow(uiScale, onUiScaleChanged));

        var paletteSelect = new OptionButton();
        paletteSelect.AddItem("Hipódromo Clásico");
        paletteSelect.AddItem("Nocturno Táctico");
        paletteSelect.AddItem("Alto Contraste (Baja Visión)");
        paletteSelect.Select((int)paletteId);
        paletteSelect.ItemSelected += idx => onPaletteChanged((GamePaletteId)(int)idx);
        card.AddChild(new Label { Text = "Paleta visual:" });
        card.AddChild(paletteSelect);

        var reducedCheck = new CheckBox
        {
            Text = "Movimiento reducido (desactiva partículas, lluvia y bordes animados)",
            ButtonPressed = reducedMotion
        };
        reducedCheck.Toggled += pressed => onReducedMotionChanged(pressed);
        card.AddChild(reducedCheck);

        var muteCheck = new CheckBox
        {
            Text = "Silenciar audio procedural",
            ButtonPressed = muted
        };
        muteCheck.Toggled += pressed => onMutedChanged(pressed);
        card.AddChild(muteCheck);

        card.AddChild(new HSeparator());

        var resumeBtn = new Button { Text = "Reanudar (P / Esc)", CustomMinimumSize = new GodotVec2(0, 38) };
        resumeBtn.Pressed += () => { Pop(); onResume(); };
        card.AddChild(resumeBtn);

        var restartBtn = new Button { Text = "Nueva carrera (R)" };
        restartBtn.Pressed += () => { Pop(); onRestartRace(); };
        card.AddChild(restartBtn);

        var helpBtn = new Button { Text = "Instrucciones (F1)" };
        helpBtn.Pressed += onShowInstructions;
        card.AddChild(helpBtn);

        var creditsBtn = new Button { Text = "Créditos y Herramientas" };
        creditsBtn.Pressed += onShowCredits;
        card.AddChild(creditsBtn);

        var menuBtn = new Button { Text = "Volver al menú principal" };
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

        var (backdrop, card) = CreateModal("INSTRUCCIONES · RUN HORSE v1.0.0", "Guía completa de juego y accesibilidad");

        var text = new RichTextLabel
        {
            CustomMinimumSize = new GodotVec2(0, 380),
            BbcodeEnabled = true,
            FitContent = false
        };
        text.AddThemeFontSizeOverride("normal_font_size", 14);
        text.Text =
            "[b]1. Modos de carrera[/b]\n" +
            "• [b]Sorteo Justo (CSPRNG):[/b] 100% equiprobable usando [i]RandomNumberGenerator.GetInt32[/i] y mezcla Fisher-Yates. Sin favoritos ocultos ni sesgo de carril.\n" +
            "• [b]Grand Prix Táctico:[/b] cada caballo gestiona resistencia (stamina), estilo de ritmo ([b]Punta[/b], [b]Acecho[/b], [b]Remate[/b]), rebufo ([i]drafting[/i]) detrás del pelotón para ahorrar energía, penalización por agotamiento ([i]bonk[/i]) si llega a 0 y [b]Sprint[/b] interactivo.\n\n" +
            "[b]2. Controles y atajos de teclado[/b]\n" +
            "• [b]Espacio:[/b] Iniciar carrera (en espera) o activar [b]Sprint[/b] (en Grand Prix Táctico).\n" +
            "• [b]Clic en carril o tarjeta:[/b] Seleccionar el caballo a seguir (resaltado con borde punteado animado).\n" +
            "• [b]Pasar el ratón sobre una tarjeta:[/b] Lupa flotante al >= 200% sin alterar el zoom global.\n" +
            "• [b]R:[/b] Nueva carrera / Siguiente carrera de Copa.\n" +
            "• [b]P / Esc:[/b] Pausa y Ajustes.\n" +
            "• [b]F1:[/b] Abrir o cerrar estas Instrucciones.\n" +
            "• [b]Ctrl++ / Ctrl+- / Ctrl+0:[/b] Zoom global accesible (100%–200%).\n\n" +
            "[b]3. Formatos y puntuación[/b]\n" +
            "• Carrera única, Copa 3 o Copa 5 con tabla clásica [b]10 - 6 - 4 - 2 - 1[/b].\n" +
            "• Al finalizar cualquier carrera puedes pulsar [b]Foto-Finish 0.5x[/b] para repetir la recta final en cámara lenta.\n\n" +
            "[b]4. Accesibilidad[/b]\n" +
            "• 3 paletas visuales incluyendo [b]Alto Contraste (Baja Visión)[/b].\n" +
            "• Chaquetillas con 6 patrones geométricos distintos para distinguir caballos sin depender solo del color.\n" +
            "• Modo de [b]Movimiento reducido[/b] y zoom global persistentes en [i]user://run_horse_settings.cfg[/i].";
        card.AddChild(text);

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        _instructionsOverlay = backdrop;
        Push(backdrop, closeBtn);
    }

    public void ShowCredits()
    {
        var (backdrop, card) = CreateModal("CRÉDITOS Y HERRAMIENTAS", "AI-Games Series · Licencia MIT");

        var label = new Label
        {
            Text =
                "Run Horse — Hipódromo Táctico v1.0.0\n\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: MIT\n" +
                "Copyright (c) 2026 Carlos Mayorga Hernández — AI-Games Series (MIT)\n\n" +
                "Herramientas y tecnologías:\n" +
                "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity / Google Gemini\n\n" +
                "Audio procedural generado en tiempo real con AudioStreamGenerator (sin archivos externos).\n" +
                "Aleatoriedad justa respaldada por System.Security.Cryptography.RandomNumberGenerator.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        card.AddChild(label);

        var closeBtn = new Button { Text = "Cerrar", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += Pop;
        card.AddChild(closeBtn);

        Push(backdrop, closeBtn);
    }

    public void ShowSummary(
        SessionSummary summary,
        Action onReplayPhotoFinish,
        Action onNextOrRestart,
        Action onMainMenu)
    {
        string subtitle = summary.IsCupComplete
            ? $"¡Copa finalizada! Campeón: {summary.ChampionLabel}"
            : $"Carrera {summary.RaceNumber} de {summary.TotalRaces} · {summary.Track.DisplaySummary}";
        var (backdrop, card) = CreateModal("RESULTADOS · FOTO-FINISH", subtitle);

        var podiumBox = new VBoxContainer();
        podiumBox.AddThemeConstantOverride("separation", 4);
        card.AddChild(podiumBox);

        foreach (var r in summary.LastRaceResults)
        {
            string gap = r.Rank == 1 ? "GANADOR" : $"+{r.GapMs} ms ({r.BodiesBehind:0.00} cpos)";
            int pts = RunHorseSession.PointsForRank(r.Rank);
            var row = new Label
            {
                Text = $"#{r.Rank}  {r.DisplayName} (C{r.Lane + 1})  ·  {r.FinishTimeMs / 1000.0:0.000} s  ·  {gap}  ·  +{pts} pts",
                AutowrapMode = TextServer.AutowrapMode.Word
            };
            row.AddThemeColorOverride("font_color", r.Rank == 1 ? _palette.Accent : _palette.TextPrimary);
            podiumBox.AddChild(row);
        }

        if (summary.TotalRaces > 1 && summary.Standings.Count > 0)
        {
            card.AddChild(new HSeparator());
            var stTitle = new Label { Text = "CLASIFICACIÓN ACUMULADA DE COPA" };
            stTitle.AddThemeColorOverride("font_color", _palette.Selected);
            card.AddChild(stTitle);

            for (int i = 0; i < Math.Min(6, summary.Standings.Count); i++)
            {
                var st = summary.Standings[i];
                card.AddChild(new Label
                {
                    Text = $"{i + 1}. {st.Label} — {st.Points} pts ({st.Wins} victorias, {st.Podiums} podios)"
                });
            }
        }

        card.AddChild(new HSeparator());

        var replayBtn = new Button { Text = "🎞 Ver Foto-Finish 0.5x en pista", CustomMinimumSize = new GodotVec2(0, 40) };
        replayBtn.Pressed += () => { ClearAll(); onReplayPhotoFinish(); };
        card.AddChild(replayBtn);

        string nextLabel = summary.IsCupComplete
            ? "🏁 Nueva Copa / Carrera (R)"
            : $"🏁 Siguiente Carrera ({summary.RaceNumber + 1}/{summary.TotalRaces})";
        var nextBtn = new Button { Text = nextLabel, CustomMinimumSize = new GodotVec2(0, 40) };
        nextBtn.Pressed += () => { ClearAll(); onNextOrRestart(); };
        card.AddChild(nextBtn);

        var menuBtn = new Button { Text = "Menú principal" };
        menuBtn.Pressed += onMainMenu;
        card.AddChild(menuBtn);

        Push(backdrop, nextBtn);
    }

    private HBoxContainer CreateZoomRow(float currentUiScale, Action<float> onUiScaleChanged)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 6);
        row.AddChild(new Label { Text = "Zoom pantalla:", SizeFlagsHorizontal = SizeFlags.ExpandFill });

        foreach (float level in UserSettings.ZoomLevels)
        {
            float z = level;
            var btn = new Button
            {
                Text = $"{(int)MathF.Round(z * 100f)}%",
                ToggleMode = true,
                ButtonPressed = MathF.Abs(currentUiScale - z) < 0.05f
            };
            btn.Pressed += () => onUiScaleChanged(z);
            row.AddChild(btn);
        }

        return row;
    }

    private (Control Backdrop, VBoxContainer Card) CreateModal(string title, string subtitle)
    {
        var backdrop = new ColorRect
        {
            Color = new Color(0f, 0f, 0f, 0.72f),
            MouseFilter = MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        var scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            MouseFilter = MouseFilterEnum.Stop
        };
        scroll.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(scroll);

        var center = new CenterContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        scroll.AddChild(center);

        var panel = new PanelContainer
        {
            CustomMinimumSize = new GodotVec2(660, 0)
        };
        panel.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.SurfaceElevated, _palette.Accent, 2, 10, 22));
        center.AddChild(panel);

        var card = new VBoxContainer();
        card.AddThemeConstantOverride("separation", 10);
        panel.AddChild(card);

        var titleLbl = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        titleLbl.AddThemeFontSizeOverride("font_size", 22);
        titleLbl.AddThemeColorOverride("font_color", _palette.Accent);
        card.AddChild(titleLbl);

        var subLbl = new Label
        {
            Text = subtitle,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        subLbl.AddThemeFontSizeOverride("font_size", 13);
        subLbl.AddThemeColorOverride("font_color", _palette.TextMuted);
        card.AddChild(subLbl);

        return (backdrop, card);
    }

    private void Push(Control backdrop, Control initialFocus)
    {
        if (_stack.Count > 0)
        {
            SetSubtreeInteractive(_stack.Peek(), false);
        }
        else if (_gameRoot != null)
        {
            SetSubtreeInteractive(_gameRoot, false);
        }

        MouseFilter = MouseFilterEnum.Stop;
        AddChild(backdrop);
        _stack.Push(backdrop);
        initialFocus.CallDeferred(Control.MethodName.GrabFocus);
    }

    private static void SetSubtreeInteractive(Node node, bool interactive)
    {
        if (node is Control ctrl)
        {
            ctrl.FocusMode = interactive ? FocusModeEnum.All : FocusModeEnum.None;
            if (!interactive && ctrl.HasFocus())
            {
                ctrl.ReleaseFocus();
            }
        }
        foreach (Node child in node.GetChildren())
        {
            SetSubtreeInteractive(child, interactive);
        }
    }
}
