using System;
using System.Collections.Generic;
using Dune2000.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Dune2000.GodotUi;

public sealed record MatchLaunchConfig(
    GameMode Mode,
    HouseId PlayerHouse,
    HouseId EnemyHouse,
    string MapId,
    Difficulty Difficulty,
    int MissionIndex,
    bool ThreeHouseSkirmish = false);

public sealed partial class ScreenStackOverlays : Control
{
    private static readonly int[] ZoomPresets = [100, 125, 150, 175, 200];

    public Action<MatchLaunchConfig>? OnStartMatch { get; set; }
    public Action? OnResume { get; set; }
    public Action? OnRestart { get; set; }
    public Action? OnReturnToMenu { get; set; }
    public Action<int>? OnNextCampaignMission { get; set; }
    public Action<int>? OnPaletteChanged { get; set; }
    public Action<int>? OnUiScaleChanged { get; set; }
    public Action<bool>? OnMuteChanged { get; set; }
    public Action<bool>? OnReducedMotionChanged { get; set; }

    private ColorRect _backdrop = null!;
    private Control _menuView = null!;
    private Control _pauseView = null!;
    private Control _helpView = null!;
    private Control _creditsView = null!;
    private Control _outcomeView = null!;
    private readonly List<(PanelContainer Panel, float MaxW, float MaxH)> _responsiveCards = new();
    private readonly List<(int Percent, Button Btn)> _menuZoomButtons = new();
    private readonly List<(int Percent, Button Btn)> _pauseZoomButtons = new();

    // Menu controls
    private OptionButton _houseOption = null!;
    private Label _houseDescLabel = null!;
    private OptionButton _enemyOption = null!;
    private OptionButton _modeOption = null!;
    private OptionButton _mapOption = null!;
    private Label _mapDescLabel = null!;
    private OptionButton _difficultyOption = null!;
    private CheckBox _threeHouseCheck = null!;
    private Label _campaignInfoLabel = null!;
    private Button _continueCampaignBtn = null!;
    private OptionButton _paletteOption = null!;
    private Label _zoomLabel = null!;
    private CheckBox _muteCheck = null!;
    private CheckBox _motionCheck = null!;

    // Pause controls
    private OptionButton _pausePaletteOption = null!;
    private Label _pauseZoomLabel = null!;
    private CheckBox _pauseMuteCheck = null!;
    private CheckBox _pauseMotionCheck = null!;

    // Outcome controls
    private Label _outcomeTitle = null!;
    private Label _outcomeBody = null!;
    private Button _nextMissionBtn = null!;

    private GamePalette _palette = GameTheme.Palettes[0];
    private CampaignProgress _campaign = new();
    private UserSettings _settings = new();
    private int _currentZoomPct = 100;
    private bool _hasActiveMatch;
    private int _currentMissionIndex;

    public bool IsAnyOpen => _menuView.Visible || _pauseView.Visible || _helpView.Visible || _creditsView.Visible || _outcomeView.Visible;
    public bool IsMenuOpen => _menuView.Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _backdrop = new ColorRect { Color = new Color(0.05f, 0.03f, 0.02f, 0.82f) };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        BuildMenuView();
        BuildPauseView();
        BuildHelpView();
        BuildCreditsView();
        BuildOutcomeView();

        Resized += UpdateCardSizes;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
        ShowMenu();
    }

    public void Initialize(UserSettings settings, CampaignProgress progress)
    {
        _settings = settings;
        _campaign = progress;

        _houseOption.Selected = (int)settings.LastHouse;
        UpdateHouseDescription();

        int mapIdx = 0;
        for (int i = 0; i < MapCatalog.Maps.Count; i++)
        {
            if (MapCatalog.Maps[i].Id == settings.LastMapId)
            {
                mapIdx = i;
                break;
            }
        }
        _mapOption.Selected = mapIdx;
        UpdateMapDescription();

        _difficultyOption.Selected = (int)settings.LastDifficulty;
        _paletteOption.Selected = settings.PaletteIndex;
        _pausePaletteOption.Selected = settings.PaletteIndex;
        SyncUiScale(settings.UiScalePercent);
        _muteCheck.ButtonPressed = settings.Muted;
        _pauseMuteCheck.ButtonPressed = settings.Muted;
        _motionCheck.ButtonPressed = settings.ReducedMotion;
        _pauseMotionCheck.ButtonPressed = settings.ReducedMotion;

        RefreshCampaignInfo();
        UpdateCardSizes();
    }

    public void SyncUiScale(int percent)
    {
        _currentZoomPct = Math.Clamp(percent, 100, 200);
        if (_zoomLabel != null)
        {
            _zoomLabel.Text = $"Zoom texto / UI: {_currentZoomPct} %";
        }
        if (_pauseZoomLabel != null)
        {
            _pauseZoomLabel.Text = $"Zoom texto / UI: {_currentZoomPct} %";
        }
        RefreshZoomButtonStyles(_menuZoomButtons);
        RefreshZoomButtonStyles(_pauseZoomButtons);
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void ApplyPalette(GamePalette p)
    {
        _palette = p;
        _backdrop.Color = new Color(p.BgWindow.R, p.BgWindow.G, p.BgWindow.B, 0.86f);
        foreach (var (panel, _, _) in _responsiveCards)
        {
            panel.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgPanel, p.Border, 2, 10, 16));
        }
        RefreshZoomButtonStyles(_menuZoomButtons);
        RefreshZoomButtonStyles(_pauseZoomButtons);
    }

    public void UpdateCampaignProgress(CampaignProgress progress)
    {
        _campaign = progress;
        RefreshCampaignInfo();
    }

    public void ShowMenu()
    {
        HideAll();
        Visible = true;
        _menuView.Visible = true;
        RefreshCampaignInfo();
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void ShowPause(bool hasActiveMatch)
    {
        _hasActiveMatch = hasActiveMatch;
        HideAll();
        Visible = true;
        _pauseView.Visible = true;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void ShowHelp()
    {
        HideAll();
        Visible = true;
        _helpView.Visible = true;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void ShowCredits()
    {
        HideAll();
        Visible = true;
        _creditsView.Visible = true;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void ShowOutcome(DuneSession session)
    {
        _currentMissionIndex = session.CurrentMission?.Index ?? 0;
        HideAll();
        Visible = true;
        _outcomeView.Visible = true;

        bool victory = session.Outcome == GameOutcome.Victory;
        _outcomeTitle.Text = victory ? "¡VICTORIA EN ARRAKIS!" : "DERROTA — BASE CAÍDA";
        var pf = session.PlayerFaction;
        _outcomeBody.Text = $"{session.OutcomeReason}\n\n" +
                            $"Tiempo: {(int)(session.ElapsedSeconds / 60)}m {(int)(session.ElapsedSeconds % 60)}s\n" +
                            $"Especia cosechada: {(int)pf.SpiceHarvested} Solaris\n" +
                            $"Unidades entrenadas: {pf.UnitsTrained} · perdidas: {pf.UnitsLost}\n" +
                            $"Edificios construidos: {pf.BuildingsBuilt} · perdidos: {pf.BuildingsLost}\n" +
                            $"Pérdidas por silos llenos: {pf.SpiceOverflowLost} Solaris";

        _nextMissionBtn.Visible = victory && session.Mode == GameMode.Campaign &&
                                  _currentMissionIndex + 1 < CampaignCatalog.Missions.Count;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void HideOverlay()
    {
        HideAll();
        Visible = false;
    }

    private void HideAll()
    {
        _menuView.Visible = false;
        _pauseView.Visible = false;
        _helpView.Visible = false;
        _creditsView.Visible = false;
        _outcomeView.Visible = false;
    }

    private void UpdateCardSizes()
    {
        var vp = GetViewportRect().Size;
        if (vp.X <= 1f || vp.Y <= 1f)
        {
            vp = new GodotVec2(1920f, 1080f);
        }
        foreach (var (panel, maxW, maxH) in _responsiveCards)
        {
            float w = Mathf.Min(maxW, Mathf.Max(320f, vp.X - 48f));
            float h = Mathf.Min(maxH, Mathf.Max(260f, vp.Y - 48f));
            panel.CustomMinimumSize = new GodotVec2(w, h);
        }
    }

    private void BuildMenuView()
    {
        var (wrapper, panel) = MakeCenteredCard(920f, 740f);
        _menuView = wrapper;
        AddChild(wrapper);

        var (scroll, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("DUNE 2000 — GUERRA POR LA ESPECIA");
        title.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var sub = MakeWrapLabel("AI-Games Series #19 · GPL-3.0 · 20 mapas grandes (80×60 a 104×76) · Campaña de 6 misiones");
        sub.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(sub);

        // Mode
        var modeRow = MakeRow("Modo de juego:");
        _modeOption = MakeOptionButton();
        _modeOption.AddItem("Escaramuza libre", 0);
        _modeOption.AddItem("Campaña de Arrakis (6 misiones)", 1);
        _modeOption.ItemSelected += _ => UpdateModeVisibility();
        modeRow.AddChild(_modeOption);
        vb.AddChild(modeRow);

        // House
        var houseRow = MakeRow("Tu Gran Casa:");
        _houseOption = MakeOptionButton();
        foreach (var h in HouseCatalog.Houses) _houseOption.AddItem($"{h.Name} — {h.ShortName}", (int)h.Id);
        _houseOption.ItemSelected += _ => UpdateHouseDescription();
        houseRow.AddChild(_houseOption);
        vb.AddChild(houseRow);

        _houseDescLabel = MakeWrapLabel("");
        _houseDescLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_houseDescLabel);

        // Enemy House
        var enemyRow = MakeRow("Casa enemiga:");
        _enemyOption = MakeOptionButton();
        foreach (var h in HouseCatalog.Houses) _enemyOption.AddItem(h.Name, (int)h.Id);
        _enemyOption.Selected = 1;
        enemyRow.AddChild(_enemyOption);
        vb.AddChild(enemyRow);

        // Map selector (ALL 20 large maps!)
        var mapRow = MakeRow("Mapa (20 sectores):");
        _mapOption = MakeOptionButton();
        for (int i = 0; i < MapCatalog.Maps.Count; i++)
        {
            var m = MapCatalog.Maps[i];
            _mapOption.AddItem($"{i + 1:D2}. {m.Name} ({m.Width}×{m.Height})", i);
        }
        _mapOption.ItemSelected += _ => UpdateMapDescription();
        mapRow.AddChild(_mapOption);
        vb.AddChild(mapRow);

        _mapDescLabel = MakeWrapLabel("");
        _mapDescLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_mapDescLabel);

        // Difficulty
        var diffRow = MakeRow("Dificultad IA:");
        _difficultyOption = MakeOptionButton();
        _difficultyOption.AddItem("Iniciado (Prep. 3m30 · Economía justa)", 0);
        _difficultyOption.AddItem("Comandante (Prep. 2m35 · Clásico Dune 2000)", 1);
        _difficultyOption.AddItem("Emperador (Prep. 1m50 · Desafío experto)", 2);
        diffRow.AddChild(_difficultyOption);
        vb.AddChild(diffRow);

        _threeHouseCheck = new CheckBox
        {
            Text = "Escaramuza 3 Casas (Atreides vs Harkonnen vs Ordos)",
            FocusMode = FocusModeEnum.None
        };
        vb.AddChild(_threeHouseCheck);

        _campaignInfoLabel = MakeWrapLabel("");
        _campaignInfoLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_campaignInfoLabel);

        // Accessibility inline
        var palRow = MakeRow("Paleta visual:");
        _paletteOption = MakeOptionButton();
        for (int i = 0; i < GameTheme.Palettes.Length; i++) _paletteOption.AddItem(GameTheme.Palettes[i].DisplayName, i);
        _paletteOption.ItemSelected += idx =>
        {
            _pausePaletteOption.Selected = (int)idx;
            OnPaletteChanged?.Invoke((int)idx);
        };
        palRow.AddChild(_paletteOption);
        vb.AddChild(palRow);

        vb.AddChild(BuildZoomControls(out _zoomLabel, _menuZoomButtons));

        var toggles = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        toggles.AddThemeConstantOverride("h_separation", 16);
        toggles.AddThemeConstantOverride("v_separation", 8);
        _muteCheck = new CheckBox { Text = "Silenciar audio" };
        _muteCheck.Toggled += pressed =>
        {
            _pauseMuteCheck.ButtonPressed = pressed;
            OnMuteChanged?.Invoke(pressed);
        };
        _motionCheck = new CheckBox { Text = "Movimiento reducido" };
        _motionCheck.Toggled += pressed =>
        {
            _pauseMotionCheck.ButtonPressed = pressed;
            OnReducedMotionChanged?.Invoke(pressed);
        };
        toggles.AddChild(_muteCheck);
        toggles.AddChild(_motionCheck);
        vb.AddChild(toggles);

        // Action buttons
        var btns = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        btns.AddThemeConstantOverride("h_separation", 10);
        btns.AddThemeConstantOverride("v_separation", 8);
        var playBtn = new Button
        {
            Text = "INICIAR ESCARAMUZA / NUEVA CAMPAÑA",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(220, 48)
        };
        playBtn.Pressed += () => LaunchSelectedMatch(continueCampaign: false);
        btns.AddChild(playBtn);

        _continueCampaignBtn = new Button
        {
            Text = "CONTINUAR CAMPAÑA",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(180, 48)
        };
        _continueCampaignBtn.Pressed += () => LaunchSelectedMatch(continueCampaign: true);
        btns.AddChild(_continueCampaignBtn);
        vb.AddChild(btns);

        var footer = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        footer.AddThemeConstantOverride("h_separation", 10);
        footer.AddThemeConstantOverride("v_separation", 8);
        var helpBtn = new Button { Text = "Ayuda (F1)", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(120, 40) };
        helpBtn.Pressed += ShowHelp;
        var creditsBtn = new Button { Text = "Créditos GPL-3.0", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(150, 40) };
        creditsBtn.Pressed += ShowCredits;
        var quitBtn = new Button { Text = "Salir", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(100, 40) };
        quitBtn.Pressed += () => GetTree().Quit();
        footer.AddChild(helpBtn);
        footer.AddChild(creditsBtn);
        footer.AddChild(quitBtn);
        vb.AddChild(footer);

        _ = scroll;
    }

    private void BuildPauseView()
    {
        var (wrapper, panel) = MakeCenteredCard(640f, 520f);
        _pauseView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("PAUSA Y AJUSTES");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var palRow = MakeRow("Paleta:");
        _pausePaletteOption = MakeOptionButton();
        for (int i = 0; i < GameTheme.Palettes.Length; i++) _pausePaletteOption.AddItem(GameTheme.Palettes[i].DisplayName, i);
        _pausePaletteOption.ItemSelected += idx =>
        {
            _paletteOption.Selected = (int)idx;
            OnPaletteChanged?.Invoke((int)idx);
        };
        palRow.AddChild(_pausePaletteOption);
        vb.AddChild(palRow);

        vb.AddChild(BuildZoomControls(out _pauseZoomLabel, _pauseZoomButtons));

        _pauseMuteCheck = new CheckBox { Text = "Silenciar audio" };
        _pauseMuteCheck.Toggled += pressed =>
        {
            _muteCheck.ButtonPressed = pressed;
            OnMuteChanged?.Invoke(pressed);
        };
        vb.AddChild(_pauseMuteCheck);

        _pauseMotionCheck = new CheckBox { Text = "Movimiento reducido" };
        _pauseMotionCheck.Toggled += pressed =>
        {
            _motionCheck.ButtonPressed = pressed;
            OnReducedMotionChanged?.Invoke(pressed);
        };
        vb.AddChild(_pauseMotionCheck);

        var resumeBtn = new Button { Text = "Reanudar partida (P / Esc)", CustomMinimumSize = new GodotVec2(10, 44) };
        resumeBtn.Pressed += () => OnResume?.Invoke();
        var restartBtn = new Button { Text = "Reiniciar batalla", CustomMinimumSize = new GodotVec2(10, 42) };
        restartBtn.Pressed += () => OnRestart?.Invoke();
        var helpBtn = new Button { Text = "Ayuda completa (F1)", CustomMinimumSize = new GodotVec2(10, 42) };
        helpBtn.Pressed += ShowHelp;
        var menuBtn = new Button { Text = "Volver al menú principal", CustomMinimumSize = new GodotVec2(10, 42) };
        menuBtn.Pressed += () => OnReturnToMenu?.Invoke();

        vb.AddChild(resumeBtn);
        vb.AddChild(restartBtn);
        vb.AddChild(helpBtn);
        vb.AddChild(menuBtn);
    }

    private void BuildHelpView()
    {
        var (wrapper, panel) = MakeCenteredCard(860f, 680f);
        _helpView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 8);

        var title = MakeWrapLabel("AYUDA TÁCTICA — DUNE 2000 (F1)");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        vb.AddChild(title);

        vb.AddChild(MakeWrapLabel(
            "CONTROLES:\n" +
            "• Clic izquierdo / arrastrar: seleccionar unidad, edificio o escuadra.\n" +
            "• Clic derecho inteligente: mover, atacar enemigo, cosechar especia, capturar (Ingeniero) o sabotear (Saboteador).\n" +
            "• Cámara: WASD, Flechas, arrastre con botón central o clic en el minimapa radar. Zoom del mapa con rueda (0.5×–2.2×).\n" +
            "• Zoom texto/interfaz (baja visión): botones A- / Zoom % / A+ en la barra superior o menú, o Ctrl++ / Ctrl+- / Ctrl+0 (100 %–200 %).\n" +
            "• Atajos: H (base), K (detener), E (desplegar MCV), X (autodestruir Devastator), P (pausa), Esc (cancelar/pausa), F1 (ayuda)."));

        vb.AddChild(MakeWrapLabel(
            "MECÁNICAS CLÁSICAS DE DUNE 2000:\n" +
            "• Losas de Hormigón: coloca losas antes de construir. En roca pelada el edificio nace al 50 % HP y sufre erosión hasta reparar o cubrir.\n" +
            "• Energía y Radar: si Consumo > Generación hay déficit (50 % velocidad y radar apagado; energía crítica < 50 % baja al 33 %).\n" +
            "• Refinería y Silos: cada Refinería entrega una Cosechadora gratis (+1000 Solaris de capacidad). Cada Cosechadora carga 700 Solaris (original 1998).\n" +
            "• Fábricas múltiples y velocidad: 2 fábricas aceleran el entrenamiento 1.5× (3+ aceleran 2.0×). Controla la velocidad del juego (0.75× / 1.0× / 1.35×) en la barra superior.\n" +
            "• Ritmo de IA (fiel a Dune 2000): sin ingresos tramposos en Iniciado/Comandante; periodo de preparación antes de la 1ª oleada: 3m30 (Iniciado), 2m35 (Comandante) y 1m50 (Emperador).\n" +
            "• Gusano de Arena (Shai-Hulud): patrulla arena abierta (evita roca, hormigón y acantilados), detecta vibraciones y engulle tropas y cosechadoras.\n" +
            "• Carryall y Starport CHOAM: rescata cosechadoras cuando acecha un gusano y entrega refuerzos aéreos comprados en el Starport."));

        vb.AddChild(MakeWrapLabel(
            "GRANDES CASAS:\n" +
            "• Atreides: Sonic Tank (haz penetrante con fuego amigo REAL), infantería Fremen sigilosa, ataque aéreo Ornitóptero y Escuadra Fremen de Palacio.\n" +
            "• Harkonnen: +10 % HP en tanques, Devastator (doble plasma + autodestrucción manual/crítica de área) y Death Hand Missile con dispersión balística.\n" +
            "• Ordos: Stealth Raider en lugar de Trike, Deviator (gas nervioso que convierte temporalmente vehículos enemigos) y Saboteador (destruye edificios al instante)."));

        var closeBtn = new Button { Text = "Cerrar ayuda", CustomMinimumSize = new GodotVec2(10, 44) };
        closeBtn.Pressed += () =>
        {
            if (_hasActiveMatch) OnResume?.Invoke();
            else ShowMenu();
        };
        vb.AddChild(closeBtn);
    }

    private void BuildCreditsView()
    {
        var (wrapper, panel) = MakeCenteredCard(660f, 440f);
        _creditsView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("CRÉDITOS Y LICENCIA");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        vb.AddChild(title);

        vb.AddChild(MakeWrapLabel(
            "Dune 2000 — Guerra por la Especia (v1.0.0)\n" +
            "AI-Games Series #19\n" +
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
            "Licencia: GNU General Public License v3.0 (GPL-3.0)\n\n" +
            "Motor: Godot Engine 4.5 .NET / C# .NET 8 / xUnit.\n" +
            "Todos los mapas (20 sectores de 80×60 a 104×76), gráficos vectoriales y efectos de sonido son 100 % procedurales e inspirados en el clásico de Westwood Studios (1998)."));

        var backBtn = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(10, 42) };
        backBtn.Pressed += ShowMenu;
        vb.AddChild(backBtn);
    }

    private void BuildOutcomeView()
    {
        var (wrapper, panel) = MakeCenteredCard(680f, 460f);
        _outcomeView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 12);

        _outcomeTitle = MakeWrapLabel("RESULTADO");
        _outcomeTitle.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize - 6);
        _outcomeTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_outcomeTitle);

        _outcomeBody = MakeWrapLabel("");
        vb.AddChild(_outcomeBody);

        _nextMissionBtn = new Button { Text = "Siguiente misión de Campaña", CustomMinimumSize = new GodotVec2(10, 46) };
        _nextMissionBtn.Pressed += () => OnNextCampaignMission?.Invoke(_currentMissionIndex + 1);
        vb.AddChild(_nextMissionBtn);

        var retryBtn = new Button { Text = "Jugar de nuevo", CustomMinimumSize = new GodotVec2(10, 42) };
        retryBtn.Pressed += () => OnRestart?.Invoke();
        var menuBtn = new Button { Text = "Menú principal", CustomMinimumSize = new GodotVec2(10, 42) };
        menuBtn.Pressed += () => OnReturnToMenu?.Invoke();

        vb.AddChild(retryBtn);
        vb.AddChild(menuBtn);
    }

    private Control BuildZoomControls(out Label zoomLabel, List<(int Percent, Button Btn)> buttonList)
    {
        var box = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        box.AddThemeConstantOverride("separation", 6);

        zoomLabel = MakeWrapLabel($"Zoom texto / UI: {_currentZoomPct} %");
        box.AddChild(zoomLabel);

        var flow = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 6);

        var minusBtn = new Button { Text = "A-", CustomMinimumSize = new GodotVec2(56, 36) };
        minusBtn.Pressed += () => ApplyZoomPreset(Math.Clamp(_currentZoomPct - 25, 100, 200));
        flow.AddChild(minusBtn);

        foreach (int pct in ZoomPresets)
        {
            int captured = pct;
            var btn = new Button { Text = $"{pct}%", CustomMinimumSize = new GodotVec2(72, 36) };
            btn.Pressed += () => ApplyZoomPreset(captured);
            flow.AddChild(btn);
            buttonList.Add((pct, btn));
        }

        var plusBtn = new Button { Text = "A+", CustomMinimumSize = new GodotVec2(56, 36) };
        plusBtn.Pressed += () => ApplyZoomPreset(Math.Clamp(_currentZoomPct + 25, 100, 200));
        flow.AddChild(plusBtn);

        box.AddChild(flow);
        return box;
    }

    private void ApplyZoomPreset(int percent)
    {
        int clamped = Math.Clamp(percent, 100, 200);
        SyncUiScale(clamped);
        OnUiScaleChanged?.Invoke(clamped);
    }

    private void RefreshZoomButtonStyles(List<(int Percent, Button Btn)> buttonList)
    {
        foreach (var (pct, btn) in buttonList)
        {
            if (pct == _currentZoomPct)
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(_palette.Accent, _palette.TextPrimary, 2, 6, 8));
                btn.AddThemeStyleboxOverride("hover", GameTheme.MakePanelStyle(_palette.Accent.Lightened(0.1f), _palette.TextPrimary, 2, 6, 8));
                btn.AddThemeColorOverride("font_color", _palette.BgWindow);
                btn.AddThemeColorOverride("font_hover_color", _palette.BgWindow);
                btn.AddThemeColorOverride("font_focus_color", _palette.BgWindow);
            }
            else
            {
                btn.RemoveThemeStyleboxOverride("normal");
                btn.RemoveThemeStyleboxOverride("hover");
                btn.RemoveThemeColorOverride("font_color");
                btn.RemoveThemeColorOverride("font_hover_color");
                btn.RemoveThemeColorOverride("font_focus_color");
            }
        }
    }

    private void LaunchSelectedMatch(bool continueCampaign)
    {
        var mode = continueCampaign || _modeOption.Selected == 1 ? GameMode.Campaign : GameMode.Skirmish;
        var playerHouse = (HouseId)_houseOption.Selected;
        var enemyHouse = (HouseId)_enemyOption.Selected;
        if (mode == GameMode.Skirmish && enemyHouse == playerHouse)
        {
            enemyHouse = CampaignCatalog.ResolveEnemyHouse(playerHouse, enemyHouse);
        }

        string mapId = MapCatalog.Maps[Math.Clamp(_mapOption.Selected, 0, MapCatalog.Maps.Count - 1)].Id;
        var difficulty = (Difficulty)_difficultyOption.Selected;
        int missionIdx = continueCampaign
            ? Math.Clamp(_campaign.CurrentMissionIndex, 0, CampaignCatalog.Missions.Count - 1)
            : 0;

        if (continueCampaign)
        {
            playerHouse = _campaign.House;
        }

        OnStartMatch?.Invoke(new MatchLaunchConfig(
            mode,
            playerHouse,
            enemyHouse,
            mapId,
            difficulty,
            missionIdx,
            ThreeHouseSkirmish: mode == GameMode.Skirmish && _threeHouseCheck.ButtonPressed));
    }

    private void UpdateHouseDescription()
    {
        var h = HouseCatalog.HousesById[(HouseId)Math.Clamp(_houseOption.Selected, 0, 2)];
        _houseDescLabel.Text = $"«{h.Motto}» — {h.Description} Especial: {h.SpecialUnitLabel} · Palacio: {h.SuperweaponLabel}.";
    }

    private void UpdateMapDescription()
    {
        var m = MapCatalog.Maps[Math.Clamp(_mapOption.Selected, 0, MapCatalog.Maps.Count - 1)];
        _mapDescLabel.Text = $"Sector {m.Width}×{m.Height} · {m.InitialWormCount} gusano(s) · {m.Subtitle}";
    }

    private void UpdateModeVisibility()
    {
        bool isCampaign = _modeOption.Selected == 1;
        _enemyOption.Disabled = isCampaign;
        _mapOption.Disabled = isCampaign;
        _difficultyOption.Disabled = isCampaign;
        _threeHouseCheck.Disabled = isCampaign;
    }

    private void RefreshCampaignInfo()
    {
        int done = _campaign.CompletedMissions.Count;
        _continueCampaignBtn.Disabled = done == 0 && _campaign.CurrentMissionIndex == 0;
        _campaignInfoLabel.Text = done > 0
            ? $"Campaña guardada ({HouseCatalog.HousesById[_campaign.House].ShortName}): {done}/6 misiones completadas · Siguiente: Misión {_campaign.CurrentMissionIndex + 1}."
            : "Campaña de Arrakis: 6 misiones encadenadas con guardado automático JSON.";
    }

    private (Control Wrapper, PanelContainer Panel) MakeCenteredCard(float maxWidth, float maxHeight)
    {
        var margin = new MarginContainer();
        margin.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        margin.AddThemeConstantOverride("margin_left", 24);
        margin.AddThemeConstantOverride("margin_right", 24);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_bottom", 24);

        var center = new CenterContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        margin.AddChild(center);

        var panel = new PanelContainer
        {
            ClipContents = true
        };
        center.AddChild(panel);
        _responsiveCards.Add((panel, maxWidth, maxHeight));
        return (margin, panel);
    }

    private static (ScrollContainer Scroll, VBoxContainer Content) MakeScrollBody(PanelContainer panel, int separation)
    {
        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        panel.AddChild(scroll);

        var pad = new MarginContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        pad.AddThemeConstantOverride("margin_left", 8);
        pad.AddThemeConstantOverride("margin_right", 8);
        pad.AddThemeConstantOverride("margin_top", 8);
        pad.AddThemeConstantOverride("margin_bottom", 8);
        scroll.AddChild(pad);

        var vb = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vb.AddThemeConstantOverride("separation", separation);
        pad.AddChild(vb);

        return (scroll, vb);
    }

    private static OptionButton MakeOptionButton() => new()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill,
        ClipText = true,
        CustomMinimumSize = new GodotVec2(120, 38)
    };

    private static HBoxContainer MakeRow(string labelText)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        var lbl = new Label
        {
            Text = labelText,
            CustomMinimumSize = new GodotVec2(170, 0),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            VerticalAlignment = VerticalAlignment.Center
        };
        row.AddChild(lbl);
        return row;
    }

    private static Label MakeWrapLabel(string text) => new()
    {
        Text = text,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new GodotVec2(10, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill
    };
}
