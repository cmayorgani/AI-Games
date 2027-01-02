using System;
using System.Collections.Generic;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public sealed partial class ScreenStackOverlays : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private readonly Stack<(Control Backdrop, bool IsInstructions)> _stack = new();
    private Control? _gameRoot;
    private float _uiScale = 1.0f;
    private Action? _refreshTop;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _stack.Peek().IsInstructions;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void AttachGameRoot(Control root) => _gameRoot = root;

    public void ApplyPalette(AirlinePalette p)
    {
        _palette = p;
        // Reconstruir suavemente el menú si es lo que está visible (para ver swatches y bordes en vivo)
        if (_stack.Count > 0 && !_stack.Peek().IsInstructions && _refreshTop != null)
        {
            _refreshTop.Invoke();
        }
    }

    public void ApplyUiScale(float scale)
    {
        _uiScale = scale;
        foreach (var entry in _stack)
        {
            FitBackdropCards(entry.Backdrop);
        }
    }

    private void FitBackdropCards(Control backdrop)
    {
        GodotVec2 vp = GetViewportRect().Size;
        float maxW = Math.Max(300f, vp.X - 48f);
        float maxH = Math.Max(240f, vp.Y - 40f);
        foreach (Node ch in backdrop.GetChildren())
        {
            if (ch is CenterContainer center)
            {
                foreach (Node cc in center.GetChildren())
                {
                    if (cc is PanelContainer card)
                    {
                        float targetW = Math.Min((float)card.GetMeta("target_w", 760f), maxW);
                        card.CustomMinimumSize = new GodotVec2(targetW, 0);
                        foreach (Node inner in card.GetChildren())
                        {
                            if (inner is ScrollContainer sc)
                                sc.CustomMinimumSize = new GodotVec2(targetW - 36f, Math.Min(maxH - 36f, (float)sc.GetMeta("target_h", 680f)));
                        }
                    }
                }
            }
        }
    }

    public void ClearAll()
    {
        _refreshTop = null;
        while (_stack.Count > 0) _stack.Pop().Backdrop.QueueFree();
        UpdateVis();
    }

    public void PopTop()
    {
        if (_stack.Count == 0) return;
        _stack.Pop().Backdrop.QueueFree();
        if (_stack.Count > 0) _stack.Peek().Backdrop.Visible = true;
        UpdateVis();
    }

    private void PushModal(Control card, bool isInstructions = false)
    {
        if (_stack.Count > 0) _stack.Peek().Backdrop.Visible = false;
        var bd = new ColorRect
        {
            Color = new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.80f),
            MouseFilter = MouseFilterEnum.Stop
        };
        bd.SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        bd.AddChild(center);
        center.AddChild(card);
        AddChild(bd);
        _stack.Push((bd, isInstructions));
        FitBackdropCards(bd);
        UpdateVis();
    }

    private void UpdateVis()
    {
        Visible = _stack.Count > 0;
        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (_gameRoot != null)
            _gameRoot.Modulate = Visible ? new Color(0.55f, 0.55f, 0.55f) : Colors.White;
    }

    private (PanelContainer Card, VBoxContainer Body) MakeScrollCard(float targetW, float targetH)
    {
        int bw = _palette.Id == AirlinePaletteId.AltoContraste ? 3 : 2;
        var p = new PanelContainer();
        p.SetMeta("target_w", targetW);
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Accent, bw, 12, 16, 14));

        var sc = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        sc.SetMeta("target_h", targetH);
        var body = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        body.AddThemeConstantOverride("separation", 10);
        sc.AddChild(body);
        p.AddChild(sc);
        return (p, body);
    }

    private Label Title(string txt, int size = 24)
    {
        var l = new Label
        {
            Text = txt,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        l.AddThemeFontSizeOverride("font_size", size);
        l.AddThemeColorOverride("font_color", _palette.Accent);
        return l;
    }

    private static Label WrapLabel(string txt, int size = 14, Color? color = null, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label
        {
            Text = txt,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalAlignment = align
        };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        return l;
    }

    public void ShowMainMenu(
        UserSettings settings,
        bool hasSave,
        Action<string, string, string, BusinessModel, AirlineGameMode, ScenarioSpec?> onStart,
        Action onContinueSave,
        Action<AirlinePaletteId> onPalette,
        Action<float> onZoom,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        // Guardar estado seleccionado para refrescos de paleta
        string curName = "Skyline Global";
        string curCode = "SK";
        AirlineGameMode curMode = AirlineGameMode.StartupGlobal;
        BusinessModel curModel = BusinessModel.FullService;
        string curHub = "MMMX";
        int curScenIdx = 0;

        void Render()
        {
            while (_stack.Count > 0) _stack.Pop().Backdrop.QueueFree();
            var (card, box) = MakeScrollCard(860f, 760f);

            // Cabecera con logo vectorial procedural
            var logo = new AirlineLogoView { CustomMinimumSize = new GodotVec2(120, 86), SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
            logo.ApplyPalette(_palette);
            box.AddChild(logo);

            box.AddChild(Title("SKYLINE CEO — GESTIÓN GLOBAL DE AEROLÍNEAS", 24));
            box.AddChild(WrapLabel(
                "v1.0.0 · 50 aeropuertos reales · 14 modelos vectoriales · Rutas geodésicas · 4 rivales IA · Guardado JSON",
                14, _palette.TextMuted, HorizontalAlignment.Center));

            if (hasSave)
            {
                var cont = new Button
                {
                    Text = "▶ Continuar partida guardada",
                    CustomMinimumSize = new GodotVec2(0, 44),
                    FocusMode = FocusModeEnum.None
                };
                cont.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Profit, _palette.Border, 2, 8, 12, 8));
                cont.AddThemeColorOverride("font_color", GameTheme.ContrastTextOn(_palette.Profit, _palette));
                cont.Pressed += onContinueSave;
                box.AddChild(cont);
            }

            // Identidad de la aerolínea
            var idRow = new HFlowContainer();
            idRow.AddThemeConstantOverride("h_separation", 8);
            idRow.AddThemeConstantOverride("v_separation", 6);
            var nameEdit = new LineEdit { Text = curName, PlaceholderText = "Nombre de aerolínea", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(220, 0) };
            var codeEdit = new LineEdit { Text = curCode, PlaceholderText = "IATA", CustomMinimumSize = new GodotVec2(90, 0), MaxLength = 3 };
            nameEdit.TextChanged += txt => curName = txt;
            codeEdit.TextChanged += txt => curCode = txt;
            idRow.AddChild(nameEdit);
            idRow.AddChild(codeEdit);
            box.AddChild(idRow);

            // Modo y modelo
            var modeRow = new HFlowContainer();
            modeRow.AddThemeConstantOverride("h_separation", 8);
            modeRow.AddThemeConstantOverride("v_separation", 6);
            var modeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(200, 0) };
            modeOpt.AddItem("Startup Global (Carrera)", 0);
            modeOpt.AddItem("Escenarios / Desafíos (9)", 1);
            modeOpt.AddItem("Sandbox ($900M)", 2);
            modeOpt.ClipText = true;
            modeOpt.Selected = (int)curMode;

            var modelOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(200, 0) };
            modelOpt.AddItem("Full-Service (5 Estrellas)", 0);
            modelOpt.AddItem("Low-Cost (Bajo Costo)", 1);
            modelOpt.AddItem("Carga / Mixta", 2);
            modelOpt.Selected = (int)curModel;
            modelOpt.ItemSelected += idx => curModel = (BusinessModel)(int)idx;

            var hubOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(220, 0) };
            string[] startHubs = { "MMMX", "MNMG", "KJFK", "LEMD", "EGKK", "EHAM", "OMDB", "SBGR", "SKBO", "RJTT", "WSSS", "YSSY" };
            int hubSel = 0;
            for (int i = 0; i < startHubs.Length; i++)
            {
                var a = WorldCatalog.FindAirport(startHubs[i]);
                hubOpt.AddItem($"{startHubs[i]} — {a?.City} ({a?.Country})");
                if (startHubs[i] == curHub) hubSel = i;
            }
            hubOpt.Selected = hubSel;
            hubOpt.ItemSelected += idx => curHub = startHubs[(int)idx];

            modeRow.AddChild(modeOpt);
            modeRow.AddChild(modelOpt);
            modeRow.AddChild(hubOpt);
            box.AddChild(modeRow);

            // Tarjetas de escenarios con badge de dificultad
            var scenContainer = new VBoxContainer { Visible = curMode == AirlineGameMode.Escenarios };
            scenContainer.AddThemeConstantOverride("separation", 6);
            scenContainer.AddChild(WrapLabel("SELECCIONA UN ESCENARIO:", 13, _palette.Accent));
            var scenGrid = new GridContainer { Columns = GetViewportRect().Size.X < 1050 ? 1 : 2 };
            scenGrid.AddThemeConstantOverride("h_separation", 8);
            scenGrid.AddThemeConstantOverride("v_separation", 8);
            scenContainer.AddChild(scenGrid);

            var scenarioCards = new List<PanelContainer>();
            for (int i = 0; i < WorldCatalog.Scenarios.Count; i++)
            {
                int idx = i;
                var sc = WorldCatalog.Scenarios[i];
                var (diffLabel, diffLevel) = WorldCatalog.GetScenarioDifficulty(sc);
                Color diffCol = diffLevel switch
                {
                    4 => _palette.Loss,
                    3 => _palette.Warn,
                    2 => _palette.Accent,
                    _ => _palette.Profit
                };

                var scCard = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
                bool selected = idx == curScenIdx;
                scCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(
                    selected ? _palette.SurfaceAlt : _palette.CardBg,
                    selected ? _palette.Accent : _palette.Border,
                    selected ? 2 : 1, 8, 10, 8));
                scenarioCards.Add(scCard);

                var sb = new VBoxContainer();
                sb.AddThemeConstantOverride("separation", 3);
                var head = new HBoxContainer();
                head.AddChild(WrapLabel(sc.Title, 14, _palette.Text));
                var badge = new Label { Text = $"{new string('★', diffLevel)} {diffLabel}" };
                badge.AddThemeFontSizeOverride("font_size", 12);
                badge.AddThemeColorOverride("font_color", diffCol);
                head.AddChild(badge);
                sb.AddChild(head);

                sb.AddChild(WrapLabel(sc.ObjectiveText, 12, _palette.TextMuted));
                sb.AddChild(WrapLabel($"Hub {sc.StartHubIcao} · ${sc.StartCashUsd / 1_000_000}M · {sc.MaxDays:0} días", 11, _palette.Accent));

                var pickBtn = new Button { Text = selected ? "✓ Seleccionado" : "Elegir escenario", FocusMode = FocusModeEnum.None };
                pickBtn.AddThemeFontSizeOverride("font_size", 12);
                pickBtn.Pressed += () =>
                {
                    curScenIdx = idx;
                    Render();
                };
                sb.AddChild(pickBtn);
                scCard.AddChild(sb);
                scenGrid.AddChild(scCard);
            }
            box.AddChild(scenContainer);

            modeOpt.ItemSelected += idx =>
            {
                curMode = (AirlineGameMode)(int)idx;
                scenContainer.Visible = curMode == AirlineGameMode.Escenarios;
            };

            // Paletas con vista previa de colores + zoom accesible
            var accRow = new HFlowContainer();
            accRow.AddThemeConstantOverride("h_separation", 8);
            accRow.AddThemeConstantOverride("v_separation", 6);

            foreach (var pid in new[] { AirlinePaletteId.EjecutivoNocturno, AirlinePaletteId.DiurnoCarta, AirlinePaletteId.AltoContraste })
            {
                var pal = GameTheme.Get(pid);
                bool active = settings.PaletteId == pid;
                var pb = new Button
                {
                    Text = pal.Id == AirlinePaletteId.AltoContraste ? "Alto Contraste" : pal.Name,
                    FocusMode = FocusModeEnum.None
                };
                pb.AddThemeFontSizeOverride("font_size", 13);
                pb.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(pal.Surface, active ? pal.Accent : pal.Border, active ? 3 : 1, 6, 10, 6));
                pb.AddThemeColorOverride("font_color", pal.Text);
                pb.Pressed += () => onPalette(pid);
                accRow.AddChild(pb);
            }

            var zoomOpt = new OptionButton { FocusMode = FocusModeEnum.None };
            foreach (float z in new[] { 1.0f, 1.25f, 1.5f, 1.75f, 2.0f })
                zoomOpt.AddItem($"Zoom UI {Mathf.RoundToInt(z * 100f)}%");
            zoomOpt.Selected = Math.Clamp(Mathf.RoundToInt((settings.UiScale - 1.0f) / 0.25f), 0, 4);
            zoomOpt.ItemSelected += idx => onZoom(1.0f + ((int)idx * 0.25f));
            accRow.AddChild(zoomOpt);
            box.AddChild(accRow);

            // Botón principal
            var play = new Button
            {
                Text = "▶ Fundar Aerolínea y Despegar",
                CustomMinimumSize = new GodotVec2(0, 48),
                FocusMode = FocusModeEnum.None
            };
            play.AddThemeFontSizeOverride("font_size", 18);
            play.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 14, 10));
            play.AddThemeColorOverride("font_color", GameTheme.ContrastTextOn(_palette.Accent, _palette));
            play.Pressed += () =>
            {
                var sc = curMode == AirlineGameMode.Escenarios ? WorldCatalog.Scenarios[curScenIdx] : null;
                onStart(curName, curCode, curHub, curModel, curMode, sc);
            };
            box.AddChild(play);

            var bot = new HFlowContainer();
            bot.AddThemeConstantOverride("h_separation", 8);
            bot.AddThemeConstantOverride("v_separation", 6);
            var hBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
            hBtn.Pressed += onInstructions;
            var cBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
            cBtn.Pressed += onCredits;
            var qBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill, FocusMode = FocusModeEnum.None };
            qBtn.Pressed += onQuit;
            bot.AddChild(hBtn);
            bot.AddChild(cBtn);
            bot.AddChild(qBtn);
            box.AddChild(bot);

            PushModal(card);
        }

        _refreshTop = Render;
        Render();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;
        var (card, box) = MakeScrollCard(700f, 640f);
        box.AddChild(Title("Instrucciones — Skyline CEO", 22));
        box.AddChild(WrapLabel(
            "MAPA MUNDIAL (Proyección Miller y geodésicas):\n" +
            "• Arrastra para moverte y usa la rueda del ratón (o los botones − / + / Reset) para hacer zoom centrado.\n" +
            "• Pasa el ratón sobre un aeropuerto para ver el tooltip con IATA/ICAO, pista, slots, demanda y cierres.\n" +
            "• Haz clic en un aeropuerto para abrir su tarjeta de detalle y fijar Origen, Destino o abrir un Hub.\n" +
            "• Activa o desactiva Día/Noche (terminador solar UTC), rutas de Rivales IA y Etiquetas inteligentes anti-solape.\n" +
            "• El grosor y color de cada arco reflejan ocupación y rentabilidad: verde (ganancias), ámbar (límite), rojo (pérdidas).\n\n" +
            "GESTIÓN Y GRÁFICAS:\n" +
            "• Siguiente paso recomendado: la tarjeta asesora te indica la prioridad actual y te lleva directo a la pestaña.\n" +
            "• Vista previa de ruta en el mapa: al elegir origen y destino verás el arco punteado con semáforo de rentabilidad, flota libre y botón '+ Abrir Ruta'.\n" +
            "• Rutas y Competencia: optimizador de tarifa 1-clic ('Optimizar tarifa' / 'Optimizar todas'), tarifa rival y cuota de mercado, bonificación de conectividad Hub (hasta +24%), y estacionalidad real según calendario 2026.\n" +
            "• Flota, Cabinas y Puntualidad: siluetas vectoriales, configuración de cabina por avión (Estándar / Alta Densidad / Premium / Enfoque Carga), nivel de servicio global (Básico / Estándar / Premium), auto-mantenimiento automático (<75%) y tasa de puntualidad.\n" +
            "• Alertas en mapa: '!' rojo en aeropuertos cerrados, '!' ámbar junto a aviones con condición <65% y '$' rojo en rutas con pérdidas.\n" +
            "• Finanzas: gráficas de caja, ingresos vs gastos, donut diario, proyección P&L mensual, Jet-A1 con cobertura y préstamos.\n" +
            "• Hubs y Alianzas: compra +4 slots ($12M) por aeropuerto, abre hubs ($28M), afronta 13 eventos globales y firma alianzas de códigos compartidos con rivales IA ($8M + $25K/d).\n" +
            "• 9 Escenarios disponibles incluyendo Medio Oriente (OMDB), Asia-Pacífico (RJTT) y Emperador Global (KJFK, $600M).\n\n" +
            "ACCESIBILIDAD Y ATAJOS:\n" +
            "• 3 paletas: Ejecutivo Nocturno, Carta Diurna (clara) y Alto Contraste (Baja Visión).\n" +
            "• Zoom global de interfaz 100%–200%: botones A- / Zoom / A+ o Ctrl + + / - / 0.\n" +
            "• F1: Ayuda · Esc: Cerrar ventana / Menú · Velocidad: Pausa / 1x / 5x / 20x / 60x.",
            14, _palette.Text));
        var close = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new GodotVec2(0, 40), FocusMode = FocusModeEnum.None };
        close.Pressed += PopTop;
        box.AddChild(close);
        PushModal(card, isInstructions: true);
    }

    public void ShowCredits()
    {
        var (card, box) = MakeScrollCard(540f, 360f);
        box.AddChild(Title("Créditos — Skyline CEO", 22));
        box.AddChild(WrapLabel(
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Serie AI-Games (#17) · Licencia GNU GPL-3.0\n\n" +
            "Motor: Godot 4.5 .NET · C# / .NET 8 · xUnit\n" +
            "Gráficos 100% procedurales vectoriales (sin assets externos).",
            15, _palette.Text, HorizontalAlignment.Center));
        var close = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(0, 40), FocusMode = FocusModeEnum.None };
        close.Pressed += PopTop;
        box.AddChild(close);
        PushModal(card);
    }

    public void ShowSummary(AirlineSummary sum, IReadOnlyList<DailyHistoryEntry> history, Action onMenu)
    {
        _refreshTop = null;
        ClearAll();
        bool victory = sum.Outcome == ScenarioOutcome.Victoria;
        var (card, box) = MakeScrollCard(660f, 600f);

        var emblem = new BadgeEmblemView { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        emblem.Configure(victory, _palette);
        box.AddChild(emblem);

        box.AddChild(Title(victory ? "¡Escenario Completado!" : "Fin de Gestión", 24));
        box.AddChild(WrapLabel(sum.Reason, 15, _palette.TextMuted, HorizontalAlignment.Center));

        var grid = new GridContainer { Columns = 2 };
        grid.AddThemeConstantOverride("h_separation", 8);
        grid.AddThemeConstantOverride("v_separation", 8);

        var kVal = new KpiCardView(KpiIconKind.Valuation, "Valoración final");
        kVal.UpdateData($"${sum.FinalValuationUsd / 1_000_000.0:0.0}M", _palette, _palette.Accent);
        var kCash = new KpiCardView(KpiIconKind.Cash, "Caja final");
        kCash.UpdateData($"${sum.FinalCashUsd / 1_000_000.0:0.0}M", _palette, sum.FinalCashUsd >= 0 ? _palette.Profit : _palette.Loss);
        var kFleet = new KpiCardView(KpiIconKind.Fleet, "Flota / Rutas");
        kFleet.UpdateData($"{sum.FleetSize} aviones / {sum.TotalRoutes} rutas", _palette, _palette.Text);
        var kRep = new KpiCardView(KpiIconKind.Reputation, "Reputación / Días");
        kRep.UpdateData($"{sum.FinalReputation:0.0} · D{sum.DaysElapsed:0}", _palette, _palette.HubGold);

        grid.AddChild(kVal);
        grid.AddChild(kCash);
        grid.AddChild(kFleet);
        grid.AddChild(kRep);
        box.AddChild(grid);

        if (history.Count >= 2)
        {
            var chart = new CashHistoryChart(showRevCost: false);
            chart.UpdateData(history, _palette);
            box.AddChild(chart);
        }

        var btn = new Button
        {
            Text = "Volver al Menú Principal",
            CustomMinimumSize = new GodotVec2(0, 44),
            FocusMode = FocusModeEnum.None
        };
        btn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 12, 8));
        btn.AddThemeColorOverride("font_color", GameTheme.ContrastTextOn(_palette.Accent, _palette));
        btn.Pressed += onMenu;
        box.AddChild(btn);
        PushModal(card);
    }
}
