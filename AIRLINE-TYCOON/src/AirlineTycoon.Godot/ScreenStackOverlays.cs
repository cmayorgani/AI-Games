using System;
using System.Collections.Generic;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private readonly Stack<(Control Backdrop, bool IsInstructions)> _stack = new();
    private Control? _gameRoot;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _stack.Peek().IsInstructions;

    public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Visible = false; }
    public void AttachGameRoot(Control root) => _gameRoot = root;
    public void ApplyPalette(AirlinePalette p) => _palette = p;
    public void ClearAll() { while (_stack.Count > 0) _stack.Pop().Backdrop.QueueFree(); UpdateVis(); }
    public void PopTop() { if (_stack.Count == 0) return; _stack.Pop().Backdrop.QueueFree(); if (_stack.Count > 0) _stack.Peek().Backdrop.Visible = true; UpdateVis(); }

    private void PushModal(Control card, bool isInstructions = false)
    {
        if (_stack.Count > 0) _stack.Peek().Backdrop.Visible = false;
        var bd = new ColorRect { Color = new Color(0, 0, 0, 0.76f), MouseFilter = MouseFilterEnum.Stop };
        bd.SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer(); center.SetAnchorsPreset(LayoutPreset.FullRect);
        bd.AddChild(center); center.AddChild(card); AddChild(bd);
        _stack.Push((bd, isInstructions)); UpdateVis();
    }

    private void UpdateVis()
    {
        Visible = _stack.Count > 0;
        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (_gameRoot != null) _gameRoot.Modulate = Visible ? new Color(0.55f, 0.55f, 0.55f) : Colors.White;
    }

    private PanelContainer Card(float w)
    {
        var p = new PanelContainer { CustomMinimumSize = new GodotVec2(w, 0) };
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 18));
        return p;
    }

    private Label Title(string txt)
    {
        var l = new Label { Text = txt, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", 22); l.AddThemeColorOverride("font_color", _palette.Accent);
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
        ClearAll();
        var card = Card(620f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 8); card.AddChild(box);
        box.AddChild(Title("SKYLINE CEO — GESTIÓN DE AEROLÍNEAS"));
        box.AddChild(new Label { Text = "v1.0.0 · 50 aeropuertos reales · 14 modelos · 4 rivales IA · Guardado JSON", HorizontalAlignment = HorizontalAlignment.Center });

        if (hasSave)
        {
            var cont = new Button { Text = "▶ Continuar partida guardada", CustomMinimumSize = new GodotVec2(0, 40) };
            cont.Pressed += onContinueSave;
            box.AddChild(cont);
        }

        var nameEdit = new LineEdit { Text = "Skyline Global", PlaceholderText = "Nombre de aerolínea" };
        var codeEdit = new LineEdit { Text = "SK", PlaceholderText = "IATA" };
        var idRow = new HBoxContainer(); idRow.AddThemeConstantOverride("separation", 8);
        nameEdit.SizeFlagsHorizontal = SizeFlags.ExpandFill; codeEdit.CustomMinimumSize = new GodotVec2(80, 0);
        idRow.AddChild(nameEdit); idRow.AddChild(codeEdit);
        box.AddChild(idRow);

        AirlineGameMode mode = AirlineGameMode.StartupGlobal;
        BusinessModel model = BusinessModel.FullService;
        string hub = "MMMX";
        int scenIdx = 0;

        var modeOpt = new OptionButton();
        modeOpt.AddItem("Startup Global (Carrera)", 0);
        modeOpt.AddItem("Escenarios / Desafíos (6)", 1);
        modeOpt.AddItem("Sandbox ($900M)", 2);
        var scenOpt = new OptionButton { Visible = false };
        foreach (var sc in WorldCatalog.Scenarios) scenOpt.AddItem(sc.Title);
        modeOpt.ItemSelected += idx => { mode = (AirlineGameMode)(int)idx; scenOpt.Visible = mode == AirlineGameMode.Escenarios; };
        scenOpt.ItemSelected += idx => scenIdx = (int)idx;
        box.AddChild(modeOpt); box.AddChild(scenOpt);

        var modelOpt = new OptionButton();
        modelOpt.AddItem("Full-Service (5 Estrellas)", 0);
        modelOpt.AddItem("Low-Cost (Bajo Costo)", 1);
        modelOpt.AddItem("Carga / Mixta", 2);
        modelOpt.ItemSelected += idx => model = (BusinessModel)(int)idx;
        box.AddChild(modelOpt);

        var hubOpt = new OptionButton();
        string[] startHubs = { "MMMX", "MNMG", "KJFK", "LEMD", "EGKK", "EHAM", "OMDB", "SBGR", "SKBO", "RJTT", "WSSS", "YSSY" };
        foreach (var h in startHubs)
        {
            var a = WorldCatalog.FindAirport(h);
            hubOpt.AddItem($"{h} — {a?.City} ({a?.Country})");
        }
        hubOpt.ItemSelected += idx => hub = startHubs[(int)idx];
        box.AddChild(hubOpt);

        var palOpt = new OptionButton();
        palOpt.AddItem("Ejecutivo Nocturno", 0);
        palOpt.AddItem("Radar Aviación P31", 1);
        palOpt.AddItem("Alto Contraste (Baja Visión)", 2);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPalette((AirlinePaletteId)(int)idx);
        box.AddChild(palOpt);

        var play = new Button { Text = "▶ Fundar Aerolínea", CustomMinimumSize = new GodotVec2(0, 44) };
        play.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 6, 8));
        play.AddThemeColorOverride("font_color", _palette.Bg);
        play.Pressed += () =>
        {
            var sc = mode == AirlineGameMode.Escenarios ? WorldCatalog.Scenarios[scenIdx] : null;
            onStart(nameEdit.Text, codeEdit.Text, hub, model, mode, sc);
        };
        box.AddChild(play);

        var bot = new HBoxContainer(); bot.AddThemeConstantOverride("separation", 8);
        var hBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill }; hBtn.Pressed += onInstructions;
        var cBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill }; cBtn.Pressed += onCredits;
        var qBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill }; qBtn.Pressed += onQuit;
        bot.AddChild(hBtn); bot.AddChild(cBtn); bot.AddChild(qBtn);
        box.AddChild(bot);

        PushModal(card); play.GrabFocus();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;
        var card = Card(640f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title("Instrucciones — Skyline CEO"));
        var body = new Label
        {
            Text =
                "• Clic en aeropuertos del mapa para seleccionar Origen y Destino; rueda del ratón para zoom, arrastrar para mover y doble clic para recentrar.\n" +
                "• Pestaña Rutas: abre nuevas rutas (calcula distancia Haversine real), asigna aviones libres y cierra rutas poco rentables.\n" +
                "• Pestaña Flota: haz leasing o compra cualquiera de los 14 modelos reales (ATR 72 hasta A380 y 777F) y realiza mantenimiento Check.\n" +
                "• Pestaña Finanzas: gestiona préstamos, cobertura Jet-A1 (hedging), marketing y guardado de partida en JSON.\n" +
                "• Velocidad: Pausa / 1x / 5x / 20x / 60x · Zoom global: Ctrl++/-/0 (100%–200%) · F1: Ayuda · Esc: Pausa/Menú.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        box.AddChild(body);
        var close = new Button { Text = "Cerrar (F1 / Esc)" }; close.Pressed += PopTop; box.AddChild(close);
        PushModal(card, isInstructions: true); close.GrabFocus();
    }

    public void ShowCredits()
    {
        var card = Card(520f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title("Créditos — Skyline CEO"));
        box.AddChild(new Label
        {
            Text = "Autor: Carlos Mayorga Hernández (@cmayorgani)\nSerie AI-Games (#17) · Licencia GNU GPL-3.0\nGodot 4.5 .NET · C# / .NET 8 · xUnit · Google Antigravity",
            HorizontalAlignment = HorizontalAlignment.Center
        });
        var close = new Button { Text = "Volver" }; close.Pressed += PopTop; box.AddChild(close);
        PushModal(card); close.GrabFocus();
    }

    public void ShowSummary(AirlineSummary sum, Action onMenu)
    {
        ClearAll();
        var card = Card(520f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title(sum.Outcome == ScenarioOutcome.Victoria ? "¡Escenario Completado!" : "Fin de Gestión"));
        box.AddChild(new Label
        {
            Text = $"{sum.Reason}\nValoración: ${sum.FinalValuationUsd:N0}\nEfectivo: ${sum.FinalCashUsd:N0}\nRutas: {sum.TotalRoutes} · Flota: {sum.FleetSize} · Días: {sum.DaysElapsed:0}",
            HorizontalAlignment = HorizontalAlignment.Center
        });
        var btn = new Button { Text = "Menú Principal" }; btn.Pressed += onMenu; box.AddChild(btn);
        PushModal(card); btn.GrabFocus();
    }
}
