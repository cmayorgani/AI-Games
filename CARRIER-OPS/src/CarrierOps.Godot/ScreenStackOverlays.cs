using System;
using System.Collections.Generic;
using System.Linq;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace CarrierOps.GodotUi;

public partial class ScreenStackOverlays : Control
{
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private readonly Stack<(Control Backdrop, PanelContainer Card, float DesiredW, bool IsInstructions)> _stack = new();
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

    public void ApplyPalette(CarrierPalette p)
    {
        _palette = p;
        foreach (var entry in _stack)
        {
            entry.Card.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(p.Surface, p.Border, 2, 10, 14));
        }
    }

    public void RefreshSizing()
    {
        GodotVec2 vp = GetViewportRect().Size;
        if (vp.X <= 1f || vp.Y <= 1f) return;
        foreach (var entry in _stack)
        {
            float w = Math.Min(entry.DesiredW, vp.X * 0.90f);
            entry.Card.CustomMinimumSize = new GodotVec2(Math.Max(280f, w), 0);
            if (entry.Card.GetChildCount() > 0 && entry.Card.GetChild(0) is ScrollContainer sc)
            {
                sc.CustomMinimumSize = new GodotVec2(0, Math.Min(vp.Y * 0.78f, 560f));
            }
        }
    }

    public void ClearAll()
    {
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

    private void PushModal(PanelContainer card, float desiredW, bool isInstructions = false)
    {
        if (_stack.Count > 0) _stack.Peek().Backdrop.Visible = false;
        var bd = new ColorRect { Color = new Color(0, 0, 0, 0.78f), MouseFilter = MouseFilterEnum.Stop };
        bd.SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);
        bd.AddChild(center);
        center.AddChild(card);
        AddChild(bd);
        _stack.Push((bd, card, desiredW, isInstructions));
        RefreshSizing();
        UpdateVis();
    }

    private void UpdateVis()
    {
        Visible = _stack.Count > 0;
        MouseFilter = Visible ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore;
        if (_gameRoot != null) _gameRoot.Modulate = Visible ? new Color(0.55f, 0.55f, 0.55f) : Colors.White;
    }

    private (PanelContainer Card, VBoxContainer Box) MakeScrollCard(float desiredW)
    {
        GodotVec2 vp = GetViewportRect().Size;
        float w = vp.X > 1f ? Math.Min(desiredW, vp.X * 0.90f) : desiredW;
        var p = new PanelContainer { CustomMinimumSize = new GodotVec2(Math.Max(280f, w), 0) };
        p.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 14));

        var sc = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            CustomMinimumSize = new GodotVec2(0, vp.Y > 1f ? Math.Min(vp.Y * 0.78f, 520f) : 420f)
        };
        p.AddChild(sc);

        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 8);
        sc.AddChild(box);
        return (p, box);
    }

    private Label Title(string txt)
    {
        var l = new Label
        {
            Text = txt,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        l.AddThemeFontSizeOverride("font_size", 20);
        l.AddThemeColorOverride("font_color", _palette.Accent);
        return l;
    }

    private static Label WrapText(string txt, HorizontalAlignment align = HorizontalAlignment.Left, int fontSize = 13)
    {
        var l = new Label
        {
            Text = txt,
            HorizontalAlignment = align,
            AutowrapMode = TextServer.AutowrapMode.Word,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        l.AddThemeFontSizeOverride("font_size", fontSize);
        return l;
    }

    public void ShowMainMenu(
        UserSettings settings,
        CampaignProgress campaign,
        bool hasSavedCampaign,
        Action<CarrierGameMode, CarrierClassId, MissionSpec?, Difficulty> onStart,
        Action<bool, Difficulty> onStartCampaign,
        Action<CarrierPaletteId> onPalette,
        Action<bool> onReducedMotion,
        Action<bool> onMuted,
        Action onInstructions,
        Action onCredits,
        Action onQuit)
    {
        ClearAll();
        var (card, box) = MakeScrollCard(620f);
        box.AddChild(Title("CARRIER OPS — PORTAAVIONES"));
        box.AddChild(WrapText("v1.0.0 · 5 portaaviones · 13 aeronaves · Campaña 24h · Cubierta · CATCC · LSO · CIC", HorizontalAlignment.Center, 12));

        CarrierGameMode mode = CarrierGameMode.Academia;
        CarrierClassId carrier = CarrierClassId.NimitzCvn68;
        Difficulty diff = settings.Difficulty;
        int mIdx = 0;

        var modeOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        modeOpt.AddItem("Academia Naval (3 ejercicios)", 0);
        modeOpt.AddItem("Operaciones / Misiones (8)", 1);
        modeOpt.AddItem("Operaciones Libres (Sandbox)", 2);
        modeOpt.AddItem("Modo Campaña (8 encadenadas, guardado JSON)", 3);

        var misOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        var carOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true, Visible = false };
        foreach (var c in CarrierCatalog.Carriers) carOpt.AddItem($"{c.Name} [{c.System}]", (int)c.Id);

        var campInfo = WrapText("", HorizontalAlignment.Center, 12);
        campInfo.Visible = false;
        campInfo.AddThemeColorOverride("font_color", _palette.Warn);

        var diffOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        diffOpt.AddItem("Dificultad: Cadete (asistida)", 0);
        diffOpt.AddItem("Dificultad: Aviador (realista)", 1);
        diffOpt.AddItem("Dificultad: Almirante (intensa)", 2);
        diffOpt.Selected = (int)diff;
        diffOpt.ItemSelected += idx => { diff = (Difficulty)(int)idx; settings.Difficulty = diff; settings.Save(); };

        var campBtnRow = new HBoxContainer { Visible = false, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        campBtnRow.AddThemeConstantOverride("separation", 6);
        var contBtn = new Button { Text = "Continuar Campaña", SizeFlagsHorizontal = SizeFlags.ExpandFill, Disabled = !hasSavedCampaign };
        var newCampBtn = new Button { Text = "Nueva Campaña", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        contBtn.Pressed += () => onStartCampaign(false, diff);
        newCampBtn.Pressed += () => onStartCampaign(true, diff);
        campBtnRow.AddChild(contBtn);
        campBtnRow.AddChild(newCampBtn);

        var play = new Button { Text = "▶ Iniciar Operaciones", CustomMinimumSize = new GodotVec2(0, 42), SizeFlagsHorizontal = SizeFlags.ExpandFill };
        play.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 6, 8));
        play.AddThemeColorOverride("font_color", _palette.Bg);

        void Populate()
        {
            misOpt.Clear();
            bool isCamp = mode == CarrierGameMode.Campana;
            if (isCamp)
            {
                string nextTitle = campaign.CurrentMission?.Title ?? "Campaña completada";
                campInfo.Text = $"Progreso: {campaign.CompletedMissionIds.Count}/{CarrierCatalog.Campaign.Count} · Siguiente: {nextTitle}\nPuntos acum.: {campaign.TotalScore:N0} · Mejor LSO: {campaign.BestLsoAverage:0.00}/5.0";
            }
            else if (mode != CarrierGameMode.Sandbox)
            {
                var list = mode == CarrierGameMode.Academia ? CarrierCatalog.AcademyExercises : CarrierCatalog.Missions;
                foreach (var m in list) misOpt.AddItem(m.Title + (settings.CompletedMissions.Contains(m.Id) ? " [OK]" : ""));
            }
            mIdx = 0;
            misOpt.Visible = mode is CarrierGameMode.Academia or CarrierGameMode.Misiones;
            carOpt.Visible = mode == CarrierGameMode.Sandbox;
            campInfo.Visible = isCamp;
            campBtnRow.Visible = isCamp;
            play.Visible = !isCamp;
        }
        modeOpt.ItemSelected += idx => { mode = (CarrierGameMode)(int)idx; Populate(); };
        misOpt.ItemSelected += idx => mIdx = (int)idx;
        carOpt.ItemSelected += idx => carrier = (CarrierClassId)(int)idx;
        Populate();

        box.AddChild(modeOpt);
        box.AddChild(misOpt);
        box.AddChild(carOpt);
        box.AddChild(campInfo);
        box.AddChild(campBtnRow);
        box.AddChild(diffOpt);

        var palOpt = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true };
        palOpt.AddItem("Paleta: Pri-Fly Nocturno", 0);
        palOpt.AddItem("Paleta: Radar Naval P31", 1);
        palOpt.AddItem("Paleta: Alto Contraste (Baja Visión)", 2);
        palOpt.Selected = (int)settings.PaletteId;
        palOpt.ItemSelected += idx => onPalette((CarrierPaletteId)(int)idx);
        box.AddChild(palOpt);

        var optRow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        optRow.AddThemeConstantOverride("h_separation", 12);
        var rmChk = new CheckBox { Text = "Reducir animaciones", ButtonPressed = settings.ReducedMotion };
        rmChk.Toggled += pressed => onReducedMotion(pressed);
        var muteChk = new CheckBox { Text = "Silenciar audio", ButtonPressed = settings.Muted };
        muteChk.Toggled += pressed => onMuted(pressed);
        optRow.AddChild(rmChk);
        optRow.AddChild(muteChk);
        box.AddChild(optRow);

        play.Pressed += () =>
        {
            MissionSpec? m = mode switch
            {
                CarrierGameMode.Academia => CarrierCatalog.AcademyExercises[Math.Clamp(mIdx, 0, CarrierCatalog.AcademyExercises.Count - 1)],
                CarrierGameMode.Misiones => CarrierCatalog.Missions[Math.Clamp(mIdx, 0, CarrierCatalog.Missions.Count - 1)],
                _ => null
            };
            onStart(mode, carrier, m, diff);
        };
        box.AddChild(play);

        var bot = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        bot.AddThemeConstantOverride("h_separation", 6);
        bot.AddThemeConstantOverride("v_separation", 4);
        var hBtn = new Button { Text = "Ayuda (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill }; hBtn.Pressed += onInstructions;
        var cBtn = new Button { Text = "Créditos", SizeFlagsHorizontal = SizeFlags.ExpandFill }; cBtn.Pressed += onCredits;
        var qBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill }; qBtn.Pressed += onQuit;
        bot.AddChild(hBtn); bot.AddChild(cBtn); bot.AddChild(qBtn);
        box.AddChild(bot);

        PushModal(card, 620f);
        play.GrabFocus();
    }

    public void ShowInstructions()
    {
        if (IsInstructionsOnTop) return;
        var (card, box) = MakeScrollCard(680f);
        box.AddChild(Title("Ayuda y Comandos — Carrier Ops"));
        box.AddChild(WrapText(
            "ESTACIONES (Teclas 1 / 2 / 3 / 4):\n" +
            "• 1 Cubierta de Vuelo: catapultas C1–C4 clicables (vacía = posicionar aeronave; cargada = lanzar si WOD OK), cable en V al aterrizar, servicio/rearme en cubierta (12 s), elevadores, isla, vapor y personal por colores.\n" +
            "• 2 Radar CATCC: barrido PPI, anillos 3/6/9/12 MN, trazas, cono final, estado CASE I/II/III y ciclo de vuelo.\n" +
            "• 3 LSO La Bola (IFLOLS): lente Fresnel, flecha de corrección hacia el 3-Wire y llamadas en vivo (botones o flechas ↑/↓/←/→ y Espacio=Wave-Off).\n" +
            "• 4 CIC Grupo de Combate: proyectiles SAM/CIWS/AAM en vuelo, vector de intercepción CAP, barra de integridad de casco, órbita MQ-25, radar AWACS y cronograma 24h.\n\n" +
            "FLOTA Y AERONAVES:\n" +
            "• 5 Portaaviones: Nimitz (CVN-68), Ford (CVN-78 EMALS), Queen Elizabeth (R08 STOVL), Charles de Gaulle (R91), Liaoning (CV-16 STOBAR).\n" +
            "• 13 Aeronaves: F/A-18E/F, F-35C/B, EA-18G Growler (EW), E-2D Hawkeye (AWACS), C-2A Greyhound (COD), MQ-25 Stingray, MH-60R/S, Rafale M, Su-33/J-15 y MiG-29K.\n\n" +
            "CONSOLA DE TEXTO (pulsa / o Enter; admite órdenes compuestas):\n" +
            "• R <0..360> (alias HDG/RUMBO): rumbo objetivo del buque.\n" +
            "• V <nudos> (alias SPD/VEL): velocidad objetivo.\n" +
            "• ALVIENTO (WIND): gira proa al viento para lograr WOD ≥ 22 kt.\n" +
            "• SUBIR [id] (ELEV): sube aeronave del hangar a cubierta.\n" +
            "• CAT [id] [cat]: posiciona aeronave en catapulta / rampa.\n" +
            "• LANZAR [cat] (LAUNCH): lanza aeronave si WOD OK y sin fuego.\n" +
            "• RECUPERAR [id] (RECOVER): autoriza aproximación final.\n" +
            "• WAVEOFF (ABORTAR): aborta aterrizaje final.\n" +
            "• POWER / REDUCIR / IZQ / DER: llamadas LSO en vivo (subir/bajar senda, babor/estribor).\n" +
            "• CARGA [id] <CAP|ATAQUE|RECON>: configura misión (CAP x2 intercepción, Ataque objetivos, Recon +15 MN radar).\n" +
            "• CISTERNA (REFUEL): reabastece con MQ-25 en vuelo.\n" +
            "• DEFENSA (SAM/CIWS): intercepta misil/avión hostil.\n" +
            "• INTERCEPTAR [id] (CAP): vectoriza caza en vuelo contra la amenaza aérea más cercana.\n" +
            "• ASW (TORPEDO/SUB): lanza torpedo desde MH-60R contra submarino.\n" +
            "• BOMBEROS (FIRE): extingue incendio en cubierta.\n" +
            "• CASO <I|II|III|1|2|3> (CASE): fija procedimiento según clima.\n" +
            "• CLIMA <visMN> <techoFt> <mar0-9> (WEATHER): ajusta meteorología.\n" +
            "• HORA <0..24> (TIME): ajusta reloj 24h (día/noche).\n" +
            "• DIFICULTAD <CADETE|AVIADOR|ALMIRANTE> (DIFF): ajusta dificultad.\n" +
            "• EMERGENCIA [id] <HIDR|FUEGO|FUEL|DANO> (MAYDAY): declara emergencia.\n" +
            "• VELSIM <1..8> (SPEED): velocidad de simulación.\n" +
            "• PAUSA / CONTINUAR: pausa o reanuda la operación.\n" +
            "• HORARIO (SCHEDULE): muestra ciclo actual y Charlie time.\n" +
            "• LSO: historial de notas (OK 3-Wire, OK, Fair, NG, Cut, Bolter, WaveOff).\n" +
            "• ESTADO (STATUS): resumen táctico del buque.\n" +
            "• AYUDA (HELP): lista compacta de comandos.\n\n" +
            "ATAJOS Y ACCESIBILIDAD:\n" +
            "• Zoom global 100%-200%: Ctrl++ / Ctrl+- / Ctrl+0 o botones A- / Zoom / A+.\n" +
            "• Pausa: P · Silenciar: M · Ayuda: F1 · Cerrar ventana: Esc.\n" +
            "• 3 paletas (incluyendo Alto Contraste para baja visión) y opción Reducir animaciones.\n" +
            "• Modo Campaña: 8 misiones encadenadas con guardado/carga JSON automático.",
            HorizontalAlignment.Left, 12));
        var close = new Button { Text = "Cerrar (F1 / Esc)", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        close.Pressed += PopTop;
        box.AddChild(close);
        PushModal(card, 680f, isInstructions: true);
        close.GrabFocus();
    }

    public void ShowCredits()
    {
        var (card, box) = MakeScrollCard(520f);
        box.AddChild(Title("Créditos — Carrier Ops"));
        box.AddChild(WrapText(
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Serie AI-Games (#18) · GNU GPL-3.0\n" +
            "Motor: Godot 4.5 .NET · C# / .NET 8 · xUnit\n" +
            "Accesibilidad: zoom global 100%-200%, Alto Contraste y modo de animaciones reducidas.",
            HorizontalAlignment.Center, 13));
        var close = new Button { Text = "Volver", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        close.Pressed += PopTop;
        box.AddChild(close);
        PushModal(card, 520f);
        close.GrabFocus();
    }

    public void ShowSummary(
        CarrierSummary sum,
        bool isCampaign,
        bool hasNextCampaignMission,
        IReadOnlyList<LsoLogEntry>? lsoLog,
        Action? onNextCampaign,
        Action onRetry,
        Action onMenu)
    {
        ClearAll();
        var (card, box) = MakeScrollCard(560f);
        box.AddChild(Title(sum.Title));
        string lsoDetail = lsoLog == null || lsoLog.Count == 0
            ? "Sin aterrizajes evaluados."
            : string.Join(" · ", lsoLog.TakeLast(6).Select(e => $"{e.Callsign}: {e.Grade}{(e.Wire.HasValue ? $" #{e.Wire}" : "")}"));
        box.AddChild(WrapText(
            $"{sum.Reason}\n\n" +
            $"Portaaviones: {sum.CarrierName}\n" +
            $"Duración: {(int)sum.ElapsedSeconds / 60:00}:{(int)sum.ElapsedSeconds % 60:00}\n" +
            $"Lanzamientos: {sum.LaunchesCompleted} · Recuperaciones: {sum.RecoveriesCompleted} · 3-Wire: {sum.Perfect3Wires}\n" +
            $"Bolters: {sum.BoltersCount} · Amenazas destruidas: {sum.ThreatsDestroyed} · Pérdidas: {sum.AircraftLost}\n" +
            $"Promedio LSO: {sum.LsoAverage:0.00}/5.0\n" +
            $"Registro LSO: {lsoDetail}\n\n" +
            $"PUNTUACIÓN: {sum.Score:N0}" +
            (isCampaign && sum.Outcome == CarrierOutcome.Victoria ? "\n[Campaña guardada en JSON]" : ""),
            HorizontalAlignment.Center, 13));

        if (isCampaign && sum.Outcome == CarrierOutcome.Victoria && hasNextCampaignMission && onNextCampaign != null)
        {
            var nextBtn = new Button { Text = "▶ Siguiente Misión de Campaña", CustomMinimumSize = new GodotVec2(0, 40), SizeFlagsHorizontal = SizeFlags.ExpandFill };
            nextBtn.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(_palette.Accent, _palette.Text, 2, 6, 8));
            nextBtn.AddThemeColorOverride("font_color", _palette.Bg);
            nextBtn.Pressed += onNextCampaign;
            box.AddChild(nextBtn);
        }

        var r = new Button { Text = "↻ Reintentar", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        r.Pressed += onRetry;
        var m = new Button { Text = "Menú Principal", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        m.Pressed += onMenu;
        box.AddChild(r);
        box.AddChild(m);
        PushModal(card, 560f);
        r.GrabFocus();
    }
}
