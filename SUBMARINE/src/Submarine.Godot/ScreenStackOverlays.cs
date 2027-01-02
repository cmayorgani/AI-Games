using System;
using System.Collections.Generic;
using Godot;
using Submarine.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Submarine.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private SubPalette _palette = GameTheme.SonarP31;
    private readonly Stack<(Control Backdrop, bool IsInstructions)> _stack = new();
    private Control? _gameRoot;

    public bool HasActiveOverlay => _stack.Count > 0;
    public bool IsInstructionsOnTop => _stack.Count > 0 && _stack.Peek().IsInstructions;

    public override void _Ready()
    {
        SetAnchorsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;
        Visible = false;
    }

    public void AttachGameRoot(Control root) => _gameRoot = root;
    public void ApplyPalette(SubPalette palette) => _palette = palette;

    public void ClearAll()
    {
        while (_stack.Count > 0)
        {
            _stack.Pop().Backdrop.QueueFree();
        }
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
        var backdrop = new ColorRect { Color = new Color(0f, 0f, 0f, 0.76f), MouseFilter = MouseFilterEnum.Stop };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        backdrop.AddChild(center);
        center.AddChild(card);
        AddChild(backdrop);
        _stack.Push((backdrop, isInstructions));
        UpdateVis();
    }

    private void UpdateVis()
    {
        Visible = _stack.Count > 0;
        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (_gameRoot != null) _gameRoot.Modulate = Visible ? new Color(0.55f, 0.55f, 0.55f) : Colors.White;
    }

    private PanelContainer CreateCard(float width)
    {
        var p = new PanelContainer { CustomMinimumSize = new GodotVec2(width, 0) };
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 18));
        return p;
    }

    private Label CreateTitle(string text)
    {
        var l = new Label { Text = text, HorizontalAlignment = HorizontalAlignment.Center };
        l.AddThemeFontSizeOverride("font_size", 22);
        l.AddThemeColorOverride("font_color", _palette.Primary);
        return l;
    }

    public void ShowMainMenu(
        UserSettings settings,
        Action<SubGameMode, SubClassId, TheaterId, MissionSpec?> onStart,
        Action<SubPaletteId> onPalette,
        Action<float> onZoom,
        Action<RealismLevel> onRealism,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        var card = CreateCard(640f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 9);
        card.AddChild(box);

        box.AddChild(CreateTitle("SUBMARINE — SILENCIO EN LAS PROFUNDIDADES"));
        box.AddChild(new Label { Text = "v1.0.0 · Acústica real · Termoclina · TMA · Periscopio · Torpedos filoguiados", HorizontalAlignment = HorizontalAlignment.Center });

        SubGameMode mode = SubGameMode.Academia;
        SubClassId subClass = SubClassId.TypeViiC;
        TheaterId theater = TheaterId.GiukGap;
        int missionIdx = 0;

        var modeOpt = new OptionButton();
        modeOpt.AddItem("Academia (3 ejercicios guiados)", 0);
        modeOpt.AddItem("Misiones Tácticas (8 misiones)", 1);
        modeOpt.AddItem("Patrulla Libre (escaramuza)", 2);
        var missionOpt = new OptionButton();
        var subOpt = new OptionButton { ClipText = true };
        foreach (var c in SubCatalog.Classes) subOpt.AddItem(c.Name, (int)c.Id);
        var theaterOpt = new OptionButton { ClipText = true };
        foreach (var t in SubCatalog.Theaters) theaterOpt.AddItem(t.Name, (int)t.Id);

        void PopulateMissions()
        {
            missionOpt.Clear();
            var list = mode == SubGameMode.Academia ? SubCatalog.AcademyExercises : SubCatalog.TacticalMissions;
            foreach (var m in list)
            {
                string done = settings.CompletedMissions.Contains(m.Id) ? " [OK]" : "";
                missionOpt.AddItem(m.Title + done);
            }
            missionIdx = 0;
            missionOpt.Visible = mode != SubGameMode.PatrullaLibre;
            subOpt.Visible = mode == SubGameMode.PatrullaLibre;
            theaterOpt.Visible = mode == SubGameMode.PatrullaLibre;
        }
        modeOpt.ItemSelected += idx => { mode = (SubGameMode)(int)idx; PopulateMissions(); };
        missionOpt.ItemSelected += idx => missionIdx = (int)idx;
        subOpt.ItemSelected += idx => subClass = (SubClassId)(int)idx;
        theaterOpt.ItemSelected += idx => theater = (TheaterId)(int)idx;
        PopulateMissions();

        box.AddChild(new Label { Text = "Modo de juego:" });
        box.AddChild(modeOpt);
        box.AddChild(missionOpt);
        box.AddChild(subOpt);
        box.AddChild(theaterOpt);

        var realOpt = new OptionButton();
        realOpt.AddItem("Simulación Realista (batería/O₂/inundación)", 0);
        realOpt.AddItem("Arcade Táctico (consumo reducido)", 1);
        realOpt.Selected = (int)settings.Realism;
        realOpt.ItemSelected += idx => onRealism((RealismLevel)(int)idx);
        box.AddChild(realOpt);

        var palOpt = new OptionButton();
        palOpt.AddItem("Sonar Verde P31", 0);
        palOpt.AddItem("CIC Ámbar Nocturno", 1);
        palOpt.AddItem("Alto Contraste (Baja Visión)", 2);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPalette((SubPaletteId)(int)idx);
        box.AddChild(palOpt);

        float scale = settings.UiScale;
        var zoomRow = new HBoxContainer();
        zoomRow.AddChild(new Label { Text = "Zoom UI:", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        var zLbl = new Label { Text = $"{Mathf.RoundToInt(scale * 100f)}%", CustomMinimumSize = new GodotVec2(56, 0) };
        var zDown = new Button { Text = "A-" };
        zDown.Pressed += () => { scale = Mathf.Clamp(scale - 0.25f, 1.0f, 2.0f); zLbl.Text = $"{Mathf.RoundToInt(scale * 100f)}%"; onZoom(scale); };
        var zUp = new Button { Text = "A+" };
        zUp.Pressed += () => { scale = Mathf.Clamp(scale + 0.25f, 1.0f, 2.0f); zLbl.Text = $"{Mathf.RoundToInt(scale * 100f)}%"; onZoom(scale); };
        zoomRow.AddChild(zDown); zoomRow.AddChild(zLbl); zoomRow.AddChild(zUp);
        box.AddChild(zoomRow);

        var playBtn = new Button { Text = "▶ Zarpar", CustomMinimumSize = new GodotVec2(0, 44) };
        playBtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Primary, _palette.Text, 2, 6, 8));
        playBtn.AddThemeColorOverride("font_color", _palette.Bg);
        playBtn.Pressed += () =>
        {
            MissionSpec? chosen = mode switch
            {
                SubGameMode.Academia => SubCatalog.AcademyExercises[Math.Clamp(missionIdx, 0, SubCatalog.AcademyExercises.Count - 1)],
                SubGameMode.Misiones => SubCatalog.TacticalMissions[Math.Clamp(missionIdx, 0, SubCatalog.TacticalMissions.Count - 1)],
                _ => null
            };
            onStart(mode, subClass, theater, chosen);
        };
        box.AddChild(playBtn);

        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 8);
        var helpBtn = new Button { Text = "Instrucciones (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        helpBtn.Pressed += onInstructions;
        var credBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        credBtn.Pressed += onCredits;
        var quitBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        quitBtn.Pressed += onQuit;
        bottom.AddChild(helpBtn); bottom.AddChild(credBtn); bottom.AddChild(quitBtn);
        box.AddChild(bottom);

        PushModal(card);
        playBtn.GrabFocus();
    }

    public void ShowPauseSettings(
        UserSettings settings,
        Action<SubPaletteId> onPalette,
        Action<float> onZoom,
        Action<bool> onReduced,
        Action<bool> onMuted,
        Action onResume,
        Action onRestart,
        Action onInstructions,
        Action onMenu)
    {
        var card = CreateCard(520f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 9);
        card.AddChild(box);
        box.AddChild(CreateTitle("Pausa y Ajustes"));

        var palOpt = new OptionButton();
        palOpt.AddItem("Sonar Verde P31", 0);
        palOpt.AddItem("CIC Ámbar Nocturno", 1);
        palOpt.AddItem("Alto Contraste (Baja Visión)", 2);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPalette((SubPaletteId)(int)idx);
        box.AddChild(palOpt);

        var redChk = new CheckBox { Text = "Movimiento reducido", ButtonPressed = settings.ReducedMotion };
        redChk.Toggled += pressed => onReduced(pressed);
        box.AddChild(redChk);

        var muteChk = new CheckBox { Text = "Silenciar audio (M)", ButtonPressed = settings.Muted };
        muteChk.Toggled += pressed => onMuted(pressed);
        box.AddChild(muteChk);

        var resumeBtn = new Button { Text = "Continuar", CustomMinimumSize = new GodotVec2(0, 40) };
        resumeBtn.Pressed += onResume;
        box.AddChild(resumeBtn);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        var hBtn = new Button { Text = "Ayuda (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill }; hBtn.Pressed += onInstructions;
        var rBtn = new Button { Text = "Reiniciar", SizeFlagsHorizontal = SizeFlags.ExpandFill }; rBtn.Pressed += onRestart;
        var mBtn = new Button { Text = "Menú", SizeFlagsHorizontal = SizeFlags.ExpandFill }; mBtn.Pressed += onMenu;
        row.AddChild(hBtn); row.AddChild(rBtn); row.AddChild(mBtn);
        box.AddChild(row);

        PushModal(card);
        resumeBtn.GrabFocus();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;
        var card = CreateCard(660f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);
        box.AddChild(CreateTitle("Instrucciones — Submarine"));

        var scroll = new ScrollContainer { CustomMinimumSize = new GodotVec2(600, 340) };
        var body = new Label
        {
            Text =
                "ESTACIONES DE LA CONSOLA\n" +
                "• Mapa CIC: vista táctica centrada, rueda del ratón para zoom, clic izquierdo para seleccionar contacto y clic derecho arrastrar para regla RBL.\n" +
                "• Cascada Sonar: trazas de sonido pasivo en 0°–360° (últimos 120 s) con clasificador acústico LOFAR/DEMON (palas, RPM y clase estimada: mercante 4P bajas RPM, escolta 5P altas RPM, submarino 7P bajas RPM).\n" +
                "• Periscopio giratorio independiente: disponible a ≤ 18 m (comando PERI). Gíralo sin cambiar el rumbo del casco con las teclas ←/→ o con VER <grados|+d|-d>; muestra lectura estadimétrica de distancia y AOB.\n" +
                "• Perfil Vertical: muestra superficie, cota periscópica, TERMOCLINA, cota de prueba/colapso y fondo marino.\n\n" +
                "ACÚSTICA, TERMOCLINA Y TMA\n" +
                "• Mantenerte debajo de la capa térmica atenúa drásticamente la detección enemiga (13–22 dB).\n" +
                "• El ruido propio sube con la velocidad y la cavitación (+18 dB). Usa SILENCIO para ocultarte.\n" +
                "• PING activo da TMA 100% al instante, pero alerta a escoltas cercanos.\n\n" +
                "COMANDOS DE PUENTE POR TEXTO (/ o Enter)\n" +
                "Puedes encadenar varios en una línea (ej: R 270 P 140 V 1/3 SILENCIO):\n" +
                "• Rumbo: R 270 · R +15 · IZQ 30 · DER 20\n" +
                "• Profundidad y periscopio: P 140 · SUP · PERI · BAJARPERI · VER 090 · VER +15 · TERMO · CRASH\n" +
                "• Telégrafo: V ALTO · V 1/3 · V 2/3 · V EST · V FLANCO\n" +
                "• Sistemas: SILENCIO · PING · SNORKEL · BOMBAS\n" +
                "• Armamento: FUEGO [tubo] [contacto|rumbo] · SEÑUELO · GUIAR <id> <rumbo> [prof]\n\n" +
                "Atajos: 1/2/3 cambiar vista (CIC/Sonar/Periscopio) · ←/→ girar periscopio (en vista 3) · Ctrl++/-/0 zoom 100%–200% · M silenciar · F1 ayuda · Esc pausa.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(580, 0)
        };
        scroll.AddChild(body);
        box.AddChild(scroll);

        var closeBtn = new Button { Text = "Cerrar (F1 / Esc)", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += PopTop;
        box.AddChild(closeBtn);
        PushModal(card, isInstructions: true);
        closeBtn.GrabFocus();
    }

    public void ShowCredits()
    {
        var card = CreateCard(540f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);
        box.AddChild(CreateTitle("Créditos y Herramientas"));
        box.AddChild(new Label
        {
            Text =
                "Submarine — Silencio en las Profundidades v1.0.0\n" +
                "Serie AI-Games (#16)\n\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: GNU GPLv3 (GPL-3.0)\n\n" +
                "Godot 4.5 .NET · C# .NET 8 · xUnit · Google Antigravity\n\n" +
                "Solo simulación de entretenimiento.",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var closeBtn = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(0, 40) };
        closeBtn.Pressed += PopTop;
        box.AddChild(closeBtn);
        PushModal(card);
        closeBtn.GrabFocus();
    }

    public void ShowSummary(SubmarineSummary summary, Action onRetry, Action onMenu)
    {
        ClearAll();
        var card = CreateCard(540f);
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 10);
        card.AddChild(box);
        box.AddChild(CreateTitle(summary.Title));
        box.AddChild(new Label
        {
            Text =
                $"{summary.Reason}\n" +
                $"Submarino: {summary.SubClassName} · Teatro: {summary.TheaterName}\n" +
                $"Puntuación: {summary.Score:N0} · Tiempo: {summary.ElapsedSeconds:0}s\n" +
                $"Hundidos: {summary.EnemyKills} · Neutrales: {summary.NeutralsSunk} · Torpedos: {summary.TorpedoesHit}/{summary.TorpedoesFired}\n" +
                $"Señuelos: {summary.DecoysDeployed} · Pings: {summary.PingsEmitted} · Casco final: {summary.FinalHullIntegrity:0}%",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        });
        var retry = new Button { Text = "↻ Reintentar", CustomMinimumSize = new GodotVec2(0, 42) };
        retry.Pressed += onRetry;
        var menu = new Button { Text = "Menú Principal", CustomMinimumSize = new GodotVec2(0, 40) };
        menu.Pressed += onMenu;
        box.AddChild(retry); box.AddChild(menu);
        PushModal(card);
        retry.GrabFocus();
    }
}
