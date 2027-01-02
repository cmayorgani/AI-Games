using System;
using System.Collections.Generic;
using Godot;
using MiniMetro.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace MiniMetro.GodotUi;

public sealed record MetroLaunchConfig(string CityId, GameMode Mode);

public sealed partial class ScreenStackOverlays : Control
{
    private static readonly int[] ZoomPresets = [100, 125, 150, 175, 200];

    public Action<MetroLaunchConfig>? OnStartGame { get; set; }
    public Action? OnResume { get; set; }
    public Action? OnRestart { get; set; }
    public Action? OnReturnToMenu { get; set; }
    public Action<WeeklyUpgradeType>? OnUpgradeChosen { get; set; }
    public Action<int>? OnPaletteChanged { get; set; }
    public Action<int>? OnUiScaleChanged { get; set; }
    public Action<bool>? OnMuteChanged { get; set; }
    public Action<bool>? OnReducedMotionChanged { get; set; }
    public Action<bool>? OnConfirmRestartChanged { get; set; }

    private ColorRect _backdrop = null!;
    private Control _menuView = null!;
    private Control _pauseView = null!;
    private Control _helpView = null!;
    private Control _creditsView = null!;
    private Control _upgradeView = null!;
    private Control _confirmView = null!;
    private Control _outcomeView = null!;

    private readonly List<(PanelContainer Panel, float MaxW, float MaxH)> _responsiveCards = new();
    private readonly List<(int Percent, Button Btn)> _menuZoomButtons = new();
    private readonly List<(int Percent, Button Btn)> _pauseZoomButtons = new();

    private OptionButton _cityOption = null!;
    private OptionButton _modeOption = null!;
    private Label _cityDescLabel = null!;
    private Label _recordLabel = null!;
    private OptionButton _paletteOption = null!;
    private Label _zoomLabel = null!;
    private CheckBox _muteCheck = null!;
    private CheckBox _motionCheck = null!;
    private CheckBox _confirmCheck = null!;

    private OptionButton _pausePaletteOption = null!;
    private Label _pauseZoomLabel = null!;
    private CheckBox _pauseMuteCheck = null!;
    private CheckBox _pauseMotionCheck = null!;
    private CheckBox _pauseConfirmCheck = null!;

    private Label _upgradeTitle = null!;
    private Button _upgradeBtnA = null!;
    private Button _upgradeBtnB = null!;
    private WeeklyUpgradeOffer? _pendingOffer;

    private Label _confirmTitle = null!;
    private Label _confirmBody = null!;
    private Action? _pendingConfirmAction;

    private Label _outcomeTitle = null!;
    private Label _outcomeBody = null!;

    private GamePalette _palette = GameTheme.Palettes[0];
    private MetroScoreStore _scores = new();
    private int _currentZoomPct = 100;
    private bool _hasActiveMatch;

    public bool IsAnyOpen =>
        _menuView.Visible || _pauseView.Visible || _helpView.Visible ||
        _creditsView.Visible || _upgradeView.Visible || _confirmView.Visible || _outcomeView.Visible;

    public bool IsMenuOpen => _menuView.Visible;
    public bool IsUpgradeOpen => _upgradeView.Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _backdrop = new ColorRect { Color = new Color(0.08f, 0.10f, 0.14f, 0.72f) };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        BuildMenuView();
        BuildPauseView();
        BuildHelpView();
        BuildCreditsView();
        BuildUpgradeView();
        BuildConfirmView();
        BuildOutcomeView();

        Resized += UpdateCardSizes;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
        ShowMenu();
    }

    public void Initialize(UserSettings settings, MetroScoreStore scores)
    {
        _scores = scores;
        _cityOption.Selected = CityCatalog.GetIndexById(settings.LastCityId);
        _modeOption.Selected = (int)settings.LastMode;
        UpdateCityInfo();

        _paletteOption.Selected = settings.PaletteIndex;
        _pausePaletteOption.Selected = settings.PaletteIndex;
        SyncUiScale(settings.UiScalePercent);

        _muteCheck.ButtonPressed = settings.Muted;
        _pauseMuteCheck.ButtonPressed = settings.Muted;
        _motionCheck.ButtonPressed = settings.ReducedMotion;
        _pauseMotionCheck.ButtonPressed = settings.ReducedMotion;
        _confirmCheck.ButtonPressed = settings.ConfirmOnRestart;
        _pauseConfirmCheck.ButtonPressed = settings.ConfirmOnRestart;

        UpdateCardSizes();
    }

    public void SyncScores(MetroScoreStore scores)
    {
        _scores = scores;
        UpdateCityInfo();
    }

    public void SyncUiScale(int percent)
    {
        _currentZoomPct = Math.Clamp(percent, 100, 200);
        if (_zoomLabel != null) _zoomLabel.Text = $"Zoom texto / UI: {_currentZoomPct} %";
        if (_pauseZoomLabel != null) _pauseZoomLabel.Text = $"Zoom texto / UI: {_currentZoomPct} %";
        RefreshZoomButtonStyles(_menuZoomButtons);
        RefreshZoomButtonStyles(_pauseZoomButtons);
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
    }

    public void SyncPaletteSelection(int index)
    {
        int clamped = Math.Clamp(index, 0, GameTheme.Palettes.Length - 1);
        if (_paletteOption != null) _paletteOption.Selected = clamped;
        if (_pausePaletteOption != null) _pausePaletteOption.Selected = clamped;
    }

    public void ApplyPalette(GamePalette p)
    {
        _palette = p;
        _backdrop.Color = p.IsDark
            ? new Color(p.UiWindow.R, p.UiWindow.G, p.UiWindow.B, 0.84f)
            : new Color(0.12f, 0.14f, 0.18f, 0.56f);

        foreach (var (panel, _, _) in _responsiveCards)
        {
            panel.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.UiPanel, p.UiBorder, 2, 12, 18));
        }
        RefreshZoomButtonStyles(_menuZoomButtons);
        RefreshZoomButtonStyles(_pauseZoomButtons);
    }

    public void ShowMenu()
    {
        HideAll();
        Visible = true;
        _menuView.Visible = true;
        UpdateCityInfo();
        UpdateCardSizes();
    }

    public void ShowPause(bool hasActiveMatch)
    {
        _hasActiveMatch = hasActiveMatch;
        HideAll();
        Visible = true;
        _pauseView.Visible = true;
        UpdateCardSizes();
    }

    public void ShowHelp()
    {
        HideAll();
        Visible = true;
        _helpView.Visible = true;
        UpdateCardSizes();
    }

    public void ShowCredits()
    {
        HideAll();
        Visible = true;
        _creditsView.Visible = true;
        UpdateCardSizes();
    }

    public void ShowWeeklyUpgrade(WeeklyUpgradeOffer offer)
    {
        _pendingOffer = offer;
        HideAll();
        Visible = true;
        _upgradeView.Visible = true;

        _upgradeTitle.Text = $"SEMANA {offer.WeekNumber} — DOMINGO DE MEJORAS";
        _upgradeBtnA.Text = $"{offer.OptionA.ToDisplayTitle()}\n{offer.OptionA.ToDescription()}";
        _upgradeBtnB.Text = $"{offer.OptionB.ToDisplayTitle()}\n{offer.OptionB.ToDescription()}";
        UpdateCardSizes();
    }

    public void ShowConfirm(string title, string body, Action onConfirm)
    {
        _pendingConfirmAction = onConfirm;
        _confirmTitle.Text = title;
        _confirmBody.Text = body;
        HideAll();
        Visible = true;
        _confirmView.Visible = true;
        UpdateCardSizes();
    }

    public void ShowOutcome(MetroSession session, bool isNewRecord)
    {
        HideAll();
        Visible = true;
        _outcomeView.Visible = true;

        _outcomeTitle.Text = isNewRecord ? "¡NUEVO RÉCORD!" : "RED SATURADA";
        _outcomeTitle.AddThemeColorOverride("font_color", isNewRecord ? _palette.Success : _palette.Danger);

        var rec = _scores.GetEntry(session.City.Id, session.Mode);
        _outcomeBody.Text =
            $"{session.GameOverReason}\n\n" +
            $"Ciudad: {session.City.Name} ({session.City.Country})\n" +
            $"Modo: {session.Mode.ToDisplayName()}\n" +
            $"Pasajeros entregados: {session.DeliveredCount}\n" +
            $"Tiempo operado: Semana {session.WeekNumber} · {session.DayOfWeekName}\n" +
            $"Estaciones activas: {session.Stations.Count}\n" +
            $"Récord guardado: {rec.BestDelivered} pasajeros ({rec.GamesPlayed} partidas)";
        UpdateCardSizes();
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
        _upgradeView.Visible = false;
        _confirmView.Visible = false;
        _outcomeView.Visible = false;
    }

    private void UpdateCardSizes()
    {
        var vp = GetViewportRect().Size;
        if (vp.X <= 1f || vp.Y <= 1f) vp = new GodotVec2(1920f, 1080f);
        foreach (var (panel, maxW, maxH) in _responsiveCards)
        {
            float w = MathF.Min(maxW, MathF.Max(320f, vp.X - 48f));
            float h = MathF.Min(maxH, MathF.Max(260f, vp.Y - 48f));
            panel.CustomMinimumSize = new GodotVec2(w, h);
        }
    }

    private void BuildMenuView()
    {
        var (wrapper, panel) = MakeCenteredCard(900f, 720f);
        _menuView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("MINI METRO+ — RED DE METRO");
        title.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var sub = MakeWrapLabel("AI-Games Series #23 · GPL-3.0 · 20 ciudades del mundo · Enrutamiento BFS y Shinkansen");
        sub.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(sub);

        var cityRow = MakeRow("Ciudad:");
        _cityOption = MakeOptionButton();
        for (int i = 0; i < CityCatalog.Cities.Count; i++)
        {
            var c = CityCatalog.Cities[i];
            string extra = c.HasShinkansen ? " · Shinkansen" : "";
            _cityOption.AddItem($"{i + 1}. {c.Name} ({c.Country}){extra}", i);
        }
        _cityOption.ItemSelected += _ => UpdateCityInfo();
        cityRow.AddChild(_cityOption);
        vb.AddChild(cityRow);

        var modeRow = MakeRow("Modo de juego:");
        _modeOption = MakeOptionButton();
        _modeOption.AddItem("Normal (clásico, sobrecarga 45 s)", (int)GameMode.Normal);
        _modeOption.AddItem("Sin Fin / Zen (sin Game Over)", (int)GameMode.Endless);
        _modeOption.AddItem("Extremo (líneas inmutables)", (int)GameMode.Extreme);
        _modeOption.AddItem("Creativo (sandbox libre)", (int)GameMode.Creative);
        _modeOption.ItemSelected += _ => UpdateCityInfo();
        modeRow.AddChild(_modeOption);
        vb.AddChild(modeRow);

        _cityDescLabel = MakeWrapLabel("");
        _cityDescLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_cityDescLabel);

        _recordLabel = MakeWrapLabel("");
        _recordLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_recordLabel);

        var palRow = MakeRow("Tema visual:");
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
        toggles.AddThemeConstantOverride("h_separation", 14);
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
        _confirmCheck = new CheckBox { Text = "Confirmar al reiniciar" };
        _confirmCheck.Toggled += pressed =>
        {
            _pauseConfirmCheck.ButtonPressed = pressed;
            OnConfirmRestartChanged?.Invoke(pressed);
        };
        toggles.AddChild(_muteCheck);
        toggles.AddChild(_motionCheck);
        toggles.AddChild(_confirmCheck);
        vb.AddChild(toggles);

        var playBtn = new Button
        {
            Text = "DISEÑAR RED",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(240, 50)
        };
        playBtn.Pressed += () =>
        {
            var city = CityCatalog.Cities[Math.Clamp(_cityOption.Selected, 0, CityCatalog.Cities.Count - 1)];
            var mode = (GameMode)Math.Clamp(_modeOption.Selected, 0, 3);
            OnStartGame?.Invoke(new MetroLaunchConfig(city.Id, mode));
        };
        vb.AddChild(playBtn);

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
    }

    private void BuildPauseView()
    {
        var (wrapper, panel) = MakeCenteredCard(640f, 540f);
        _pauseView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("PAUSA Y AJUSTES");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var palRow = MakeRow("Tema:");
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

        _pauseConfirmCheck = new CheckBox { Text = "Confirmar al reiniciar o salir" };
        _pauseConfirmCheck.Toggled += pressed =>
        {
            _confirmCheck.ButtonPressed = pressed;
            OnConfirmRestartChanged?.Invoke(pressed);
        };
        vb.AddChild(_pauseConfirmCheck);

        var resumeBtn = new Button { Text = "Reanudar (P / Esc)", CustomMinimumSize = new GodotVec2(10, 44) };
        resumeBtn.Pressed += () => OnResume?.Invoke();
        var restartBtn = new Button { Text = "Reiniciar ciudad", CustomMinimumSize = new GodotVec2(10, 42) };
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
        var (wrapper, panel) = MakeCenteredCard(860f, 650f);
        _helpView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("AYUDA — MINI METRO+ (F1)");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        vb.AddChild(title);

        vb.AddChild(MakeWrapLabel(
            "CONSTRUCCIÓN Y EDICIÓN (funciona incluso en Pausa):\n" +
            "• Arrastrar estación → estación: crea, extiende o cierra en bucle la línea seleccionada (L1..L8).\n" +
            "• Arrastrar segmento → estación: inserta una estación intermedia en la línea.\n" +
            "• Clic derecho en un tramo o extremo: desconecta y reembolsa túneles (deshabilitado en modo Extremo).\n" +
            "• Ctrl+Z: deshacer hasta 20 cambios de topología (deshabilitado en Extremo).\n" +
            "• Cámara: rueda para zoom, botón central para arrastrar, doble clic izquierdo para recentrar."));

        vb.AddChild(MakeWrapLabel(
            "ENRUTAMIENTO, TRENES Y MEJORAS:\n" +
            "• 8 formas de estación: Círculo, Triángulo, Cuadrado (comunes) y Estrella, Cruz, Pentágono, Rombo, Gema (raras).\n" +
            "• Transbordos BFS automáticos: conecta líneas entre sí para que los pasajeros lleguen a estaciones únicas.\n" +
            "• Cada domingo se pausa la partida y recibes +1 Locomotora base + 1 mejora a elegir:\n" +
            "  Nueva Línea, Vagón Extra (+6 plazas), Túneles (+2), Intercambiador (6→12), o Tren Exprés Shinkansen (1.65×).\n" +
            "• Exprés / Bypass: marca estaciones intermedias con EXP para que los trenes bala las sobrepasen a máxima velocidad.\n" +
            "• Atajos: P (pausa), Esc (pausa/reanudar), F1 (ayuda), 1–8 (seleccionar línea), Ctrl++/-/0 (zoom UI)."));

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
        var (wrapper, panel) = MakeCenteredCard(660f, 430f);
        _creditsView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("CRÉDITOS Y LICENCIA");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        vb.AddChild(title);

        vb.AddChild(MakeWrapLabel(
            "Mini Metro+ — Red de Metro (v1.0.0)\n" +
            "AI-Games Series #23\n" +
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
            "Licencia: GNU General Public License v3.0 (GPL-3.0)\n\n" +
            "Motor: Godot Engine 4.5 .NET / C# .NET 8 / xUnit.\n" +
            "Mapas esquemáticos octilineales, 20 ciudades, trenes multi-vagón, Shinkansen y audio pentatónico 100 % procedurales."));

        var backBtn = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(10, 42) };
        backBtn.Pressed += ShowMenu;
        vb.AddChild(backBtn);
    }

    private void BuildUpgradeView()
    {
        var (wrapper, panel) = MakeCenteredCard(700f, 420f);
        _upgradeView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 14);

        _upgradeTitle = MakeWrapLabel("DOMINGO DE MEJORAS");
        _upgradeTitle.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize + 2);
        _upgradeTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_upgradeTitle);

        var baseLbl = MakeWrapLabel("Incluye automáticamente: +1 Locomotora nueva.\nElige una bonificación adicional para la siguiente semana:");
        baseLbl.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(baseLbl);

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 14);

        _upgradeBtnA = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(220, 120),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _upgradeBtnA.Pressed += () =>
        {
            if (_pendingOffer != null)
            {
                var choice = _pendingOffer.OptionA;
                _pendingOffer = null;
                HideOverlay();
                OnUpgradeChosen?.Invoke(choice);
            }
        };

        _upgradeBtnB = new Button
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(220, 120),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        _upgradeBtnB.Pressed += () =>
        {
            if (_pendingOffer != null)
            {
                var choice = _pendingOffer.OptionB;
                _pendingOffer = null;
                HideOverlay();
                OnUpgradeChosen?.Invoke(choice);
            }
        };

        row.AddChild(_upgradeBtnA);
        row.AddChild(_upgradeBtnB);
        vb.AddChild(row);
    }

    private void BuildConfirmView()
    {
        var (wrapper, panel) = MakeCenteredCard(520f, 270f);
        _confirmView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 12);

        _confirmTitle = MakeWrapLabel("CONFIRMAR");
        _confirmTitle.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        _confirmTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_confirmTitle);

        _confirmBody = MakeWrapLabel("");
        _confirmBody.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_confirmBody);

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 12);
        var cancelBtn = new Button { Text = "Cancelar", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(120, 44) };
        cancelBtn.Pressed += () =>
        {
            _pendingConfirmAction = null;
            OnResume?.Invoke();
        };
        var okBtn = new Button { Text = "Confirmar", SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(120, 44) };
        okBtn.Pressed += () =>
        {
            var act = _pendingConfirmAction;
            _pendingConfirmAction = null;
            act?.Invoke();
        };
        row.AddChild(cancelBtn);
        row.AddChild(okBtn);
        vb.AddChild(row);
    }

    private void BuildOutcomeView()
    {
        var (wrapper, panel) = MakeCenteredCard(640f, 450f);
        _outcomeView = wrapper;
        AddChild(wrapper);
        var (_, vb) = MakeScrollBody(panel, 12);

        _outcomeTitle = MakeWrapLabel("RESULTADO");
        _outcomeTitle.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize - 4);
        _outcomeTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_outcomeTitle);

        _outcomeBody = MakeWrapLabel("");
        vb.AddChild(_outcomeBody);

        var retryBtn = new Button { Text = "Reintentar ciudad", CustomMinimumSize = new GodotVec2(10, 46) };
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
                Color fg = _palette.IsDark ? _palette.UiWindow : new Color("#FFFFFF");
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(_palette.Accent, _palette.Ink, 2, 6, 8));
                btn.AddThemeStyleboxOverride("hover", GameTheme.MakePanelStyle(_palette.Accent.Lightened(0.1f), _palette.Ink, 2, 6, 8));
                btn.AddThemeColorOverride("font_color", fg);
                btn.AddThemeColorOverride("font_hover_color", fg);
                btn.AddThemeColorOverride("font_focus_color", fg);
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

    private void UpdateCityInfo()
    {
        var city = CityCatalog.Cities[Math.Clamp(_cityOption.Selected, 0, CityCatalog.Cities.Count - 1)];
        var mode = (GameMode)Math.Clamp(_modeOption.Selected, 0, 3);
        _cityDescLabel.Text =
            $"{city.Subtitle} · Líneas iniciales: {city.InitialLines}/{city.MaxLines} · Túneles: {city.InitialTunnels} · Locomotoras: {city.InitialLocomotives}.";

        var rec = _scores.GetEntry(city.Id, mode);
        _recordLabel.Text = rec.GamesPlayed > 0
            ? $"Récord ({city.Name} · {mode.ToDisplayName()}): {rec.BestDelivered} entregados · {rec.GamesPlayed} partidas jugadas."
            : $"Sin récord previo en {city.Name} ({mode.ToDisplayName()}).";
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

        var panel = new PanelContainer { ClipContents = true };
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

        var pad = new MarginContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        pad.AddThemeConstantOverride("margin_left", 10);
        pad.AddThemeConstantOverride("margin_right", 10);
        pad.AddThemeConstantOverride("margin_top", 10);
        pad.AddThemeConstantOverride("margin_bottom", 10);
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
        FitToLongestItem = false,
        CustomMinimumSize = new GodotVec2(140, 38)
    };

    private static HBoxContainer MakeRow(string labelText)
    {
        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 10);
        var lbl = new Label
        {
            Text = labelText,
            CustomMinimumSize = new GodotVec2(150, 0),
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
