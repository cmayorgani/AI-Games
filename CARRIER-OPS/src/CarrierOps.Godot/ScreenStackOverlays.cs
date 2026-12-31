using System;
using System.Collections.Generic;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace CarrierOps.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private readonly Stack<(Control Backdrop, bool IsInstructions)> _stack = new();
    private Control? _gameRoot;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _stack.Peek().IsInstructions;

    public override void _Ready() { SetAnchorsPreset(LayoutPreset.FullRect); MouseFilter = MouseFilterEnum.Ignore; Visible = false; }
    public void AttachGameRoot(Control root) => _gameRoot = root;
    public void ApplyPalette(CarrierPalette p) => _palette = p;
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
        Action<CarrierGameMode, CarrierClassId, MissionSpec?> onStart,
        Action<CarrierPaletteId> onPalette,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        var card = Card(600f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 9); card.AddChild(box);
        box.AddChild(Title("CARRIER OPS — PORTAAVIONES"));
        box.AddChild(new Label { Text = "v1.0.0 · Cubierta · Radar CATCC · LSO La Bola · CIC · SAM/CIWS", HorizontalAlignment = HorizontalAlignment.Center });

        CarrierGameMode mode = CarrierGameMode.Academia;
        CarrierClassId carrier = CarrierClassId.NimitzCvn68;
        int mIdx = 0;

        var modeOpt = new OptionButton();
        modeOpt.AddItem("Academia Naval (3 ejercicios)", 0);
        modeOpt.AddItem("Operaciones / Misiones (8)", 1);
        modeOpt.AddItem("Operaciones Libres (Sandbox)", 2);
        var misOpt = new OptionButton();
        var carOpt = new OptionButton { Visible = false };
        foreach (var c in CarrierCatalog.Carriers) carOpt.AddItem(c.Name, (int)c.Id);

        void Populate()
        {
            misOpt.Clear();
            var list = mode == CarrierGameMode.Academia ? CarrierCatalog.AcademyExercises : CarrierCatalog.Missions;
            foreach (var m in list) misOpt.AddItem(m.Title + (settings.CompletedMissions.Contains(m.Id) ? " [OK]" : ""));
            mIdx = 0;
            misOpt.Visible = mode != CarrierGameMode.Sandbox;
            carOpt.Visible = mode == CarrierGameMode.Sandbox;
        }
        modeOpt.ItemSelected += idx => { mode = (CarrierGameMode)(int)idx; Populate(); };
        misOpt.ItemSelected += idx => mIdx = (int)idx;
        carOpt.ItemSelected += idx => carrier = (CarrierClassId)(int)idx;
        Populate();

        box.AddChild(modeOpt); box.AddChild(misOpt); box.AddChild(carOpt);

        var palOpt = new OptionButton();
        palOpt.AddItem("Pri-Fly Nocturno", 0);
        palOpt.AddItem("Radar Naval P31", 1);
        palOpt.AddItem("Alto Contraste (Baja Visión)", 2);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPalette((CarrierPaletteId)(int)idx);
        box.AddChild(palOpt);

        var play = new Button { Text = "▶ Iniciar Operaciones", CustomMinimumSize = new GodotVec2(0, 44) };
        play.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 6, 8));
        play.AddThemeColorOverride("font_color", _palette.Bg);
        play.Pressed += () =>
        {
            MissionSpec? m = mode switch
            {
                CarrierGameMode.Academia => CarrierCatalog.AcademyExercises[Math.Clamp(mIdx, 0, CarrierCatalog.AcademyExercises.Count - 1)],
                CarrierGameMode.Misiones => CarrierCatalog.Missions[Math.Clamp(mIdx, 0, CarrierCatalog.Missions.Count - 1)],
                _ => null
            };
            onStart(mode, carrier, m);
        };
        box.AddChild(play);

        var bot = new HBoxContainer(); bot.AddThemeConstantOverride("separation", 8);
        var hBtn = new Button { Text = "Ayuda (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill }; hBtn.Pressed += onInstructions;
        var cBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill }; cBtn.Pressed += onCredits;
        var qBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill }; qBtn.Pressed += onQuit;
        bot.AddChild(hBtn); bot.AddChild(cBtn); bot.AddChild(qBtn); box.AddChild(bot);
        PushModal(card); play.GrabFocus();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;
        var card = Card(620f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title("Instrucciones — Carrier Ops"));
        box.AddChild(new Label
        {
            Text =
                "• 4 Estaciones (teclas 1/2/3/4): 1 Cubierta · 2 Radar CATCC · 3 LSO La Bola · 4 CIC Grupo de Combate.\n" +
                "• Ciclo de lanzamiento: ALVIENTO (WOD ≥ 22 kt) → SUBIR (hangar→cubierta) → CAT (posicionar) → LANZAR.\n" +
                "• Recuperación: RECUPERAR autoriza final → observa LSO (cable #3 = OK 3-WIRE; mal WOD o desvío = BOLTER; cubierta ocupada = WAVEOFF).\n" +
                "• Emergencias: CISTERNA reabastece con MQ-25 · BOMBEROS apaga incendio · DEFENSA dispara SAM/CIWS.\n" +
                "• Consola (/ o Enter): comandos compuestos como 'ALVIENTO SUBIR CAT LANZAR'. Zoom: Ctrl++/-/0 · F1: Ayuda.",
            AutowrapMode = TextServer.AutowrapMode.Word
        });
        var close = new Button { Text = "Cerrar (F1 / Esc)" }; close.Pressed += PopTop; box.AddChild(close);
        PushModal(card, isInstructions: true); close.GrabFocus();
    }

    public void ShowCredits()
    {
        var card = Card(500f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title("Créditos — Carrier Ops"));
        box.AddChild(new Label { Text = "Autor: Carlos Mayorga Hernández (@cmayorgani)\nSerie AI-Games (#18) · GNU GPL-3.0\nGodot 4.5 .NET · C# / .NET 8 · xUnit", HorizontalAlignment = HorizontalAlignment.Center });
        var close = new Button { Text = "Volver" }; close.Pressed += PopTop; box.AddChild(close);
        PushModal(card); close.GrabFocus();
    }

    public void ShowSummary(CarrierSummary sum, Action onRetry, Action onMenu)
    {
        ClearAll();
        var card = Card(520f);
        var box = new VBoxContainer(); box.AddThemeConstantOverride("separation", 10); card.AddChild(box);
        box.AddChild(Title(sum.Title));
        box.AddChild(new Label { Text = $"{sum.Reason}\nPortaaviones: {sum.CarrierName}\nLanz:{sum.LaunchesCompleted} · Recup:{sum.RecoveriesCompleted} · 3-Wire:{sum.Perfect3Wires}\nAmenazas:{sum.ThreatsDestroyed} · Puntos:{sum.Score:N0}", HorizontalAlignment = HorizontalAlignment.Center });
        var r = new Button { Text = "↻ Reintentar" }; r.Pressed += onRetry;
        var m = new Button { Text = "Menú Principal" }; m.Pressed += onMenu;
        box.AddChild(r); box.AddChild(m);
        PushModal(card); r.GrabFocus();
    }
}
