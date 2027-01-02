using System;
using System.Collections.Generic;
using Godot;
using RailDispatch.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RailDispatch.GodotUi;

public sealed record DispatchLaunchConfig(GameMode Mode, string NetworkId);

public sealed partial class ScreenStackOverlays : Control
{
    private static readonly int[] ZoomPresets = [100, 125, 150, 175, 200];

    public Action<DispatchLaunchConfig>? OnStartMatch { get; set; }
    public Action? OnResume { get; set; }
    public Action? OnRestart { get; set; }
    public Action? OnReturnToMenu { get; set; }
    public Action<int>? OnNextNetwork { get; set; }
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

    private OptionButton _modeOption = null!;
    private OptionButton _networkOption = null!;
    private Label _networkDescLabel = null!;
    private Label _campaignInfoLabel = null!;
    private Button _continueCampaignBtn = null!;
    private OptionButton _paletteOption = null!;
    private Label _zoomLabel = null!;
    private CheckBox _muteCheck = null!;
    private CheckBox _motionCheck = null!;

    private OptionButton _pausePaletteOption = null!;
    private Label _pauseZoomLabel = null!;
    private CheckBox _pauseMuteCheck = null!;
    private CheckBox _pauseMotionCheck = null!;

    private Label _outcomeTitle = null!;
    private Label _outcomeBody = null!;
    private Button _nextNetworkBtn = null!;

    private GamePalette _palette = GameTheme.Palettes[0];
    private CampaignProgress _progress = new();
    private int _currentZoomPct = 100;
    private bool _hasActiveMatch;
    private int _currentNetworkIndex;

    public bool IsAnyOpen => _menuView.Visible || _pauseView.Visible || _helpView.Visible || _creditsView.Visible || _outcomeView.Visible;
    public bool IsMenuOpen => _menuView.Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _backdrop = new ColorRect { Color = new Color(0.05f, 0.08f, 0.12f, 0.84f) };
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
        _progress = progress;
        _modeOption.Selected = settings.LastMode == GameMode.Endless ? 1 : 0;
        _networkOption.Selected = NetworkCatalog.GetIndexById(settings.LastNetworkId);
        UpdateNetworkDescription();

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
            ? new Color(p.BgWindow.R, p.BgWindow.G, p.BgWindow.B, 0.86f)
            : new Color(0.12f, 0.14f, 0.18f, 0.56f);
        foreach (var (panel, _, _) in _responsiveCards)
        {
            panel.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgPanel, p.Border, 2, 10, 16));
        }
        RefreshZoomButtonStyles(_menuZoomButtons);
        RefreshZoomButtonStyles(_pauseZoomButtons);
    }

    public void UpdateCampaignProgress(CampaignProgress progress)
    {
        _progress = progress;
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

    public void ShowOutcome(RailSession session)
    {
        _currentNetworkIndex = NetworkCatalog.GetIndexById(session.Network.Id);
        HideAll();
        Visible = true;
        _outcomeView.Visible = true;

        bool victory = session.Outcome == GameOutcome.Victory;
        _outcomeTitle.Text = victory ? "¡RED COMPLETADA!" : "SERVICIO INTERRUMPIDO";
        _outcomeTitle.AddThemeColorOverride("font_color", victory ? _palette.Success : _palette.Danger);

        _outcomeBody.Text = $"{session.OutcomeReason}\n\n" +
                            $"Red: {session.Network.Name}\n" +
                            $"Tiempo: {(int)(session.ElapsedSeconds / 60)}m {(int)(session.ElapsedSeconds % 60)}s\n" +
                            $"Trenes entregados: {session.DeliveredCount} (a tiempo: {session.OnTimeCount})\n" +
                            $"Puntualidad: {session.PunctualityPercent}%\n" +
                            $"Colisiones: {session.CollisionCount}/{session.Network.MaxCollisions}\n" +
                            $"Créditos restantes: ${session.Credits}\n" +
                            $"Puntuación final: {session.Score}";

        _nextNetworkBtn.Visible = victory && session.Mode == GameMode.Campaign &&
                                  _currentNetworkIndex + 1 < NetworkCatalog.Networks.Count;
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
        if (vp.X <= 1f || vp.Y <= 1f) vp = new GodotVec2(1920f, 1080f);
        foreach (var (panel, maxW, maxH) in _responsiveCards)
        {
            float w = Mathf.Min(maxW, Mathf.Max(320f, vp.X - 48f));
            float h = Mathf.Min(maxH, Mathf.Max(260f, vp.Y - 48f));
            panel.CustomMinimumSize = new GodotVec2(w, h);
        }
    }

    private void BuildMenuView()
    {
        var (wrapper, panel) = MakeCenteredCard(900f, 700f);
        _menuView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 10);

        var title = MakeWrapLabel("RAIL DISPATCH — RED FERROVIARIA");
        title.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize);
        title.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(title);

        var sub = MakeWrapLabel("AI-Games Series #20 · GPL-3.0 · 8 redes regionales + Modo Infinito · Señales ABS y trenes articulados");
        sub.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        sub.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(sub);

        var modeRow = MakeRow("Modo de juego:");
        _modeOption = MakeOptionButton();
        _modeOption.AddItem("Campaña (8 redes regionales)", 0);
        _modeOption.AddItem("Modo Infinito (tráfico continuo)", 1);
        modeRow.AddChild(_modeOption);
        vb.AddChild(modeRow);

        var netRow = MakeRow("Red ferroviaria:");
        _networkOption = MakeOptionButton();
        for (int i = 0; i < NetworkCatalog.Networks.Count; i++)
        {
            var n = NetworkCatalog.Networks[i];
            string stars = new('★', n.DifficultyStars);
            _networkOption.AddItem($"{i + 1}. {n.Name} ({stars})", i);
        }
        _networkOption.ItemSelected += _ => UpdateNetworkDescription();
        netRow.AddChild(_networkOption);
        vb.AddChild(netRow);

        _networkDescLabel = MakeWrapLabel("");
        _networkDescLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_networkDescLabel);

        _campaignInfoLabel = MakeWrapLabel("");
        _campaignInfoLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        vb.AddChild(_campaignInfoLabel);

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

        var btns = new HFlowContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        btns.AddThemeConstantOverride("h_separation", 10);
        btns.AddThemeConstantOverride("v_separation", 8);

        var playBtn = new Button
        {
            Text = "INICIAR DESPACHO",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(220, 48)
        };
        playBtn.Pressed += () =>
        {
            var mode = _modeOption.Selected == 1 ? GameMode.Endless : GameMode.Campaign;
            string netId = NetworkCatalog.Networks[Math.Clamp(_networkOption.Selected, 0, NetworkCatalog.Networks.Count - 1)].Id;
            OnStartMatch?.Invoke(new DispatchLaunchConfig(mode, netId));
        };
        btns.AddChild(playBtn);

        _continueCampaignBtn = new Button
        {
            Text = "CONTINUAR CAMPAÑA",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(180, 48)
        };
        _continueCampaignBtn.Pressed += () =>
        {
            int idx = Math.Clamp(_progress.CurrentNetworkIndex, 0, NetworkCatalog.Networks.Count - 1);
            OnStartMatch?.Invoke(new DispatchLaunchConfig(GameMode.Campaign, NetworkCatalog.Networks[idx].Id));
        };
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

        var resumeBtn = new Button { Text = "Reanudar despacho (P / Esc)", CustomMinimumSize = new GodotVec2(10, 44) };
        resumeBtn.Pressed += () => OnResume?.Invoke();
        var restartBtn = new Button { Text = "Reiniciar red", CustomMinimumSize = new GodotVec2(10, 42) };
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

        var (_, vb) = MakeScrollBody(panel, 8);

        var title = MakeWrapLabel("AYUDA DE DESPACHO — RAIL DISPATCH (F1)");
        title.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        vb.AddChild(title);

        vb.AddChild(MakeWrapLabel(
            "CONTROLES:\n" +
            "• Clic izquierdo en una aguja (nodo naranja): alterna la vía activa en la bifurcación.\n" +
            "• Clic izquierdo en un semáforo: cicla Verde → Amarillo (precaución 52%) → Rojo (alto). En señales ABS alterna retención roja.\n" +
            "• Espacio o botón Freno de Emergencia: detiene/reanuda todos los trenes al instante.\n" +
            "• Cámara: WASD, Flechas, arrastre con botón derecho o central, rueda para zoom (0.55×–2.6×), doble clic izquierdo para restablecer.\n" +
            "• Zoom texto/interfaz: A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100 %–200 %).\n" +
            "• Atajos: P (pausa), Esc (pausa/reanudar), F1 (ayuda)."));

        vb.AddChild(MakeWrapLabel(
            "TIPOS DE TRENES Y MECÁNICAS:\n" +
            "• Cercanías (CER, azul): 3 coches, realiza paradas en estaciones regionales y recoge pasajeros.\n" +
            "• Carga Pesada (CRG, ámbar): 5 vagones, velocidad moderada y gran pago al entregar.\n" +
            "• Alta Velocidad (EXP, rojo): 4 coches aerodinámicos, omite paradas menores y premia la puntualidad.\n" +
            "• Puentes metálicos y túneles: observa el tráfico en los tramos compartidos y separa trenes lentos de Express.\n" +
            "• Mejoras de red: abre vías de bypass bloqueadas, instala Bloqueo Automático (ABS), aumenta +20% la velocidad o amplía andenes."));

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
            "Rail Dispatch — Despacho y Red Ferroviaria (v1.0.0)\n" +
            "AI-Games Series #20\n" +
            "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
            "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
            "Licencia: GNU General Public License v3.0 (GPL-3.0)\n\n" +
            "Motor: Godot Engine 4.5 .NET / C# .NET 8 / xUnit.\n" +
            "Gráficos topográficos, vías, puentes, túneles, trenes articulados y audio 100 % procedurales e originales."));

        var backBtn = new Button { Text = "Volver", CustomMinimumSize = new GodotVec2(10, 42) };
        backBtn.Pressed += ShowMenu;
        vb.AddChild(backBtn);
    }

    private void BuildOutcomeView()
    {
        var (wrapper, panel) = MakeCenteredCard(660f, 470f);
        _outcomeView = wrapper;
        AddChild(wrapper);

        var (_, vb) = MakeScrollBody(panel, 12);

        _outcomeTitle = MakeWrapLabel("RESULTADO");
        _outcomeTitle.AddThemeFontSizeOverride("font_size", GameTheme.TitleFontSize - 6);
        _outcomeTitle.HorizontalAlignment = HorizontalAlignment.Center;
        vb.AddChild(_outcomeTitle);

        _outcomeBody = MakeWrapLabel("");
        vb.AddChild(_outcomeBody);

        _nextNetworkBtn = new Button { Text = "Siguiente red de Campaña", CustomMinimumSize = new GodotVec2(10, 46) };
        _nextNetworkBtn.Pressed += () => OnNextNetwork?.Invoke(_currentNetworkIndex + 1);
        vb.AddChild(_nextNetworkBtn);

        var retryBtn = new Button { Text = "Reintentar red", CustomMinimumSize = new GodotVec2(10, 42) };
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

    private void UpdateNetworkDescription()
    {
        var n = NetworkCatalog.Networks[Math.Clamp(_networkOption.Selected, 0, NetworkCatalog.Networks.Count - 1)];
        string doneMark = _progress.CompletedNetworkIds.Contains(n.Id) ? " · ✓ Completada" : "";
        _networkDescLabel.Text = $"{n.Region} · Objetivo: {n.TargetDeliveries} trenes · {n.Subtitle}{doneMark}";
    }

    private void RefreshCampaignInfo()
    {
        int done = _progress.CompletedNetworkIds.Count;
        _continueCampaignBtn.Disabled = done == 0 && _progress.CurrentNetworkIndex == 0;
        _campaignInfoLabel.Text = done > 0
            ? $"Campaña guardada: {done}/{NetworkCatalog.Networks.Count} redes completadas · Total despachados: {_progress.TotalDelivered}."
            : "Campaña de 8 redes progresivas con guardado automático JSON.";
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
