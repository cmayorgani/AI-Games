using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ScorchedTanks.Simulation;
using GodotVec2 = Godot.Vector2;

namespace ScorchedTanks.GodotUi;

public sealed partial class ScreenStackOverlays : Control
{
    private static readonly int[] ZoomPresets = [100, 125, 150, 175, 200];

    public Action<MatchConfig>? OnStartMatch { get; set; }
    public Action? OnResume { get; set; }
    public Action? OnRestart { get; set; }
    public Action? OnReturnToMenu { get; set; }
    public Action? OnNextRound { get; set; }
    public Action<int>? OnPaletteChanged { get; set; }
    public Action<int>? OnUiScaleChanged { get; set; }
    public Action<bool>? OnMuteChanged { get; set; }
    public Action<bool>? OnReducedMotionChanged { get; set; }
    public Action<GameEventKind>? OnPlaySfx { get; set; }
    public Action<string>? OnStatusMessage { get; set; }

    private ColorRect _backdrop = null!;
    private Control _menuView = null!;
    private Control _pauseView = null!;
    private Control _helpView = null!;
    private Control _creditsView = null!;
    private Control _shopView = null!;
    private Control _summaryView = null!;
    private readonly List<(PanelContainer Panel, float MaxW, float MaxH)> _cards = new();
    private readonly List<(int Percent, Button Btn)> _menuZoomButtons = new();
    private readonly List<(int Percent, Button Btn)> _pauseZoomButtons = new();

    // Menu widgets
    private OptionButton _modeOption = null!;
    private OptionButton _biomeOption = null!;
    private Label _biomeDescLabel = null!;
    private OptionButton _roundsOption = null!;
    private OptionButton _difficultyOption = null!;
    private OptionButton _paletteOption = null!;
    private Label _zoomLabel = null!;
    private CheckBox _muteCheck = null!;
    private CheckBox _motionCheck = null!;

    // Pause widgets
    private OptionButton _pausePaletteOption = null!;
    private Label _pauseZoomLabel = null!;
    private CheckBox _pauseMuteCheck = null!;
    private CheckBox _pauseMotionCheck = null!;

    // Shop widgets
    private Label _shopTitle = null!;
    private Label _shopRoundInfo = null!;
    private HFlowContainer _shopPlayerTabs = null!;
    private Label _shopWalletLabel = null!;
    private Label _shopFeedbackLabel = null!;
    private GridContainer _shopGrid = null!;
    private ScorchedSession? _activeSession;
    private int _selectedShopTankId;

    // Match summary widgets
    private Label _summaryTitle = null!;
    private VBoxContainer _summaryList = null!;

    private UserSettings _settings = new();
    private GamePalette _palette = GameTheme.Palettes[0];
    private int _currentZoomPct = 100;

    public bool IsAnyOpen => _menuView.Visible || _pauseView.Visible || _helpView.Visible ||
                             _creditsView.Visible || _shopView.Visible || _summaryView.Visible;
    public bool IsMenuOpen => _menuView.Visible;
    public bool IsShopOpen => _shopView.Visible;

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Stop;

        _backdrop = new ColorRect { Color = new Color(0.03f, 0.05f, 0.09f, 0.84f) };
        _backdrop.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(_backdrop);

        BuildMenuView();
        BuildPauseView();
        BuildHelpView();
        BuildCreditsView();
        BuildShopView();
        BuildSummaryView();

        Resized += UpdateCardSizes;
        UpdateCardSizes();
        CallDeferred(nameof(UpdateCardSizes));
        ShowMenu();
    }

    public void Initialize(UserSettings settings)
    {
        _settings = settings;

        int modeIdx = settings.LastMode == GameMode.VsAi ? 0 : settings.LastPlayerCount - 1;
        _modeOption.Selected = Math.Clamp(modeIdx, 0, _modeOption.ItemCount - 1);

        int biomeIdx = 0;
        for (int i = 0; i < BiomeCatalog.Biomes.Count; i++)
        {
            if (BiomeCatalog.Biomes[i].Id == settings.LastBiomeId)
            {
                biomeIdx = i;
                break;
            }
        }
        _biomeOption.Selected = biomeIdx;
        UpdateBiomeDesc();

        _roundsOption.Selected = settings.LastRounds switch
        {
            5 => 1,
            10 => 2,
            _ => 0
        };
        _difficultyOption.Selected = (int)settings.LastDifficulty;
        _paletteOption.Selected = settings.PaletteIndex;
        _pausePaletteOption.Selected = settings.PaletteIndex;
        _muteCheck.ButtonPressed = settings.Muted;
        _pauseMuteCheck.ButtonPressed = settings.Muted;
        _motionCheck.ButtonPressed = settings.ReducedMotion;
        _pauseMotionCheck.ButtonPressed = settings.ReducedMotion;
        SyncUiScale(settings.UiScalePercent);
    }

    public void ApplyPalette(GamePalette p)
    {
        _palette = p;
        _backdrop.Color = p.HighContrastMode
            ? new Color(0f, 0f, 0f, 0.90f)
            : new Color(0.03f, 0.05f, 0.09f, 0.82f);

        foreach (var (panel, _, _) in _cards)
        {
            panel.AddThemeStyleboxOverride("panel",
                GameTheme.MakePanelStyle(p.BgPanel, p.Border, p.HighContrastMode ? 3 : 2, 10, 16));
        }
        SyncZoomButtons();
    }

    public void SyncUiScale(int percent)
    {
        _currentZoomPct = percent;
        if (_zoomLabel != null) _zoomLabel.Text = $"Zoom UI: {percent}%";
        if (_pauseZoomLabel != null) _pauseZoomLabel.Text = $"Zoom UI: {percent}%";
        SyncZoomButtons();
        UpdateCardSizes();
    }

    private void SyncZoomButtons()
    {
        foreach (var (pct, btn) in _menuZoomButtons.Concat(_pauseZoomButtons))
        {
            bool active = pct == _currentZoomPct;
            btn.AddThemeStyleboxOverride("normal",
                GameTheme.MakePanelStyle(active ? _palette.Accent : _palette.BgCard,
                    active ? _palette.TextPrimary : _palette.Border, active ? 2 : 1, 5, 5));
            btn.AddThemeColorOverride("font_color", active ? _palette.BgWindow : _palette.TextPrimary);
        }
    }

    public void ShowMenu()
    {
        HideAllViews();
        _menuView.Visible = true;
        Visible = true;
        UpdateCardSizes();
    }

    public void ShowPause()
    {
        HideAllViews();
        _pauseView.Visible = true;
        Visible = true;
        UpdateCardSizes();
    }

    public void ShowHelp()
    {
        HideAllViews();
        _helpView.Visible = true;
        Visible = true;
        UpdateCardSizes();
    }

    public void ShowCredits()
    {
        HideAllViews();
        _creditsView.Visible = true;
        Visible = true;
        UpdateCardSizes();
    }

    public void ShowShop(ScorchedSession session)
    {
        _activeSession = session;
        HideAllViews();
        _shopView.Visible = true;
        Visible = true;

        var firstHuman = session.Tanks.FirstOrDefault(t => !t.IsAi) ?? session.Tanks[0];
        _selectedShopTankId = firstHuman.Id;
        _shopFeedbackLabel.Text = "";
        RebuildShopContents();
        UpdateCardSizes();
    }

    public void ShowSummary(ScorchedSession session)
    {
        _activeSession = session;
        HideAllViews();
        _summaryView.Visible = true;
        Visible = true;

        foreach (Node child in _summaryList.GetChildren()) child.QueueFree();
        var summary = session.FinalSummary;
        if (summary != null)
        {
            _summaryTitle.Text = $"🏆 Campeón: {summary.WinnerName}";
            foreach (var st in summary.Standings)
            {
                var row = new PanelContainer();
                row.AddThemeStyleboxOverride("panel",
                    GameTheme.MakePanelStyle(_palette.BgCard, new Color(st.ColorHex), 2, 6, 8));
                var lbl = new Label
                {
                    Text = $"#{st.Rank}  {GameTheme.GetEmblemGlyph(st.Emblem)} {st.Name}  ·  " +
                           $"Rondas: {st.RoundWins}/{summary.TotalRounds}  ·  Puntos: {st.Score}  ·  " +
                           $"Bajas: {st.Kills}  ·  Daño: {st.TotalDamage}  ·  ${st.Credits}"
                };
                lbl.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize - 1);
                row.AddChild(lbl);
                _summaryList.AddChild(row);
            }
        }
        UpdateCardSizes();
    }

    public void HideOverlay()
    {
        HideAllViews();
        Visible = false;
    }

    private void HideAllViews()
    {
        _menuView.Visible = false;
        _pauseView.Visible = false;
        _helpView.Visible = false;
        _creditsView.Visible = false;
        _shopView.Visible = false;
        _summaryView.Visible = false;
    }

    private void UpdateCardSizes()
    {
        GodotVec2 vp = Size;
        foreach (var (panel, maxW, maxH) in _cards)
        {
            float w = Math.Min(maxW, Math.Max(280f, vp.X - 32f));
            float h = Math.Min(maxH, Math.Max(220f, vp.Y - 32f));
            panel.CustomMinimumSize = new GodotVec2(w, h);
            panel.Size = new GodotVec2(w, h);
            panel.Position = new GodotVec2((vp.X - w) * 0.5f, (vp.Y - h) * 0.5f);
        }
    }

    private (Control Container, VBoxContainer Body) MakeModalCard(string title, float maxW, float maxH)
    {
        var holder = new Control();
        holder.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        AddChild(holder);

        var card = new PanelContainer();
        holder.AddChild(card);
        _cards.Add((card, maxW, maxH));

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        card.AddChild(scroll);

        var body = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        body.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(body);

        var titleLbl = new Label { Text = title, HorizontalAlignment = HorizontalAlignment.Center };
        titleLbl.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize + 4);
        body.AddChild(titleLbl);

        return (holder, body);
    }

    private void BuildMenuView()
    {
        var (holder, body) = MakeModalCard("SCORCHED TANKS — Artillería Balística", 760f, 680f);
        _menuView = holder;

        var subtitle = new Label
        {
            Text = "Terreno destructible 2.5D · 8 biomas · 12 armas y utilidades · Tienda entre rondas",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        subtitle.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        body.AddChild(subtitle);

        var form = new GridContainer { Columns = 2 };
        form.AddThemeConstantOverride("h_separation", 14);
        form.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(form);

        form.AddChild(MakeLabel("Modo de juego:"));
        _modeOption = MakeOption(["1P vs IA (2 tanques)", "2P Local (Hotseat)", "3P Local (Hotseat)", "4P Local (Hotseat)"]);
        form.AddChild(_modeOption);

        form.AddChild(MakeLabel("Bioma:"));
        _biomeOption = MakeOption(BiomeCatalog.Biomes.Select(b => $"{b.Name} (g={b.GravityMultiplier:0.00}×)").ToArray());
        _biomeOption.ItemSelected += _ => UpdateBiomeDesc();
        form.AddChild(_biomeOption);

        form.AddChild(new Control());
        _biomeDescLabel = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart };
        _biomeDescLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        form.AddChild(_biomeDescLabel);

        form.AddChild(MakeLabel("Rondas:"));
        _roundsOption = MakeOption(["3 rondas", "5 rondas", "10 rondas"]);
        form.AddChild(_roundsOption);

        form.AddChild(MakeLabel("Dificultad IA:"));
        _difficultyOption = MakeOption(["Iniciado", "Artillero", "Balístico"]);
        form.AddChild(_difficultyOption);

        form.AddChild(MakeLabel("Paleta accesible:"));
        _paletteOption = MakeOption(GameTheme.Palettes.Select(p => p.DisplayName).ToArray());
        _paletteOption.ItemSelected += idx =>
        {
            _pausePaletteOption.Selected = (int)idx;
            OnPaletteChanged?.Invoke((int)idx);
        };
        form.AddChild(_paletteOption);

        // Zoom presets row
        var zoomRow = new HFlowContainer();
        zoomRow.AddThemeConstantOverride("h_separation", 6);
        _zoomLabel = new Label { Text = "Zoom UI: 100%", VerticalAlignment = VerticalAlignment.Center };
        zoomRow.AddChild(_zoomLabel);
        foreach (int pct in ZoomPresets)
        {
            var btn = new Button
            {
                Text = $"{pct}%",
                FocusMode = FocusModeEnum.None
            };
            btn.Pressed += () => OnUiScaleChanged?.Invoke(pct);
            _menuZoomButtons.Add((pct, btn));
            zoomRow.AddChild(btn);
        }
        body.AddChild(zoomRow);

        var togglesRow = new HFlowContainer();
        togglesRow.AddThemeConstantOverride("h_separation", 18);
        _muteCheck = new CheckBox { Text = "Silenciar audio", FocusMode = FocusModeEnum.None };
        _muteCheck.Toggled += v =>
        {
            _pauseMuteCheck.ButtonPressed = v;
            OnMuteChanged?.Invoke(v);
        };
        _motionCheck = new CheckBox { Text = "Movimiento reducido", FocusMode = FocusModeEnum.None };
        _motionCheck.Toggled += v =>
        {
            _pauseMotionCheck.ButtonPressed = v;
            OnReducedMotionChanged?.Invoke(v);
        };
        togglesRow.AddChild(_muteCheck);
        togglesRow.AddChild(_motionCheck);
        body.AddChild(togglesRow);

        var startBtn = new Button
        {
            Text = "¡Iniciar Batalla!",
            CustomMinimumSize = new GodotVec2(240, 44),
            FocusMode = FocusModeEnum.None
        };
        startBtn.Pressed += LaunchMatchFromMenu;
        body.AddChild(startBtn);

        var linksRow = new HFlowContainer();
        linksRow.AddThemeConstantOverride("h_separation", 10);
        linksRow.AddChild(MakeMenuButton("Ayuda (F1)", ShowHelp));
        linksRow.AddChild(MakeMenuButton("Créditos (GPL-3.0)", ShowCredits));
        linksRow.AddChild(MakeMenuButton("Salir", () => GetTree().Quit()));
        body.AddChild(linksRow);
    }

    private void UpdateBiomeDesc()
    {
        int idx = Math.Clamp(_biomeOption.Selected, 0, BiomeCatalog.Biomes.Count - 1);
        var b = BiomeCatalog.Biomes[idx];
        _biomeDescLabel.Text = $"{b.Description} Viento máx: ±{b.MaxWind:0}.";
    }

    private void LaunchMatchFromMenu()
    {
        int modeIdx = _modeOption.Selected;
        GameMode mode = modeIdx == 0 ? GameMode.VsAi : GameMode.Hotseat;
        int playerCount = modeIdx switch
        {
            1 => 2,
            2 => 3,
            3 => 4,
            _ => 2
        };
        int biomeIdx = Math.Clamp(_biomeOption.Selected, 0, BiomeCatalog.Biomes.Count - 1);
        string biomeId = BiomeCatalog.Biomes[biomeIdx].Id;
        int rounds = _roundsOption.Selected switch
        {
            1 => 5,
            2 => 10,
            _ => 3
        };
        var diff = (AiDifficulty)Math.Clamp(_difficultyOption.Selected, 0, 2);

        _settings.LastMode = mode;
        _settings.LastPlayerCount = playerCount;
        _settings.LastBiomeId = biomeId;
        _settings.LastRounds = rounds;
        _settings.LastDifficulty = diff;
        _settings.Save();

        var cfg = new MatchConfig(
            Mode: mode,
            PlayerCount: playerCount,
            BiomeId: biomeId,
            TotalRounds: rounds,
            Difficulty: diff,
            Seed: System.Environment.TickCount);
        OnStartMatch?.Invoke(cfg);
    }

    private void BuildPauseView()
    {
        var (holder, body) = MakeModalCard("Partida en Pausa", 520f, 440f);
        _pauseView = holder;

        body.AddChild(MakeMenuButton("Continuar (Esc / P)", () => OnResume?.Invoke()));
        body.AddChild(MakeMenuButton("Reiniciar Partida", () => OnRestart?.Invoke()));
        body.AddChild(MakeMenuButton("Ayuda (F1)", ShowHelp));

        var palRow = new HBoxContainer();
        palRow.AddChild(MakeLabel("Paleta: "));
        _pausePaletteOption = MakeOption(GameTheme.Palettes.Select(p => p.DisplayName).ToArray());
        _pausePaletteOption.ItemSelected += idx =>
        {
            _paletteOption.Selected = (int)idx;
            OnPaletteChanged?.Invoke((int)idx);
        };
        palRow.AddChild(_pausePaletteOption);
        body.AddChild(palRow);

        var zoomRow = new HFlowContainer();
        zoomRow.AddThemeConstantOverride("h_separation", 6);
        _pauseZoomLabel = new Label { Text = "Zoom UI: 100%", VerticalAlignment = VerticalAlignment.Center };
        zoomRow.AddChild(_pauseZoomLabel);
        foreach (int pct in ZoomPresets)
        {
            var btn = new Button { Text = $"{pct}%", FocusMode = FocusModeEnum.None };
            btn.Pressed += () => OnUiScaleChanged?.Invoke(pct);
            _pauseZoomButtons.Add((pct, btn));
            zoomRow.AddChild(btn);
        }
        body.AddChild(zoomRow);

        _pauseMuteCheck = new CheckBox { Text = "Silenciar audio", FocusMode = FocusModeEnum.None };
        _pauseMuteCheck.Toggled += v =>
        {
            _muteCheck.ButtonPressed = v;
            OnMuteChanged?.Invoke(v);
        };
        _pauseMotionCheck = new CheckBox { Text = "Movimiento reducido", FocusMode = FocusModeEnum.None };
        _pauseMotionCheck.Toggled += v =>
        {
            _motionCheck.ButtonPressed = v;
            OnReducedMotionChanged?.Invoke(v);
        };
        body.AddChild(_pauseMuteCheck);
        body.AddChild(_pauseMotionCheck);

        body.AddChild(MakeMenuButton("Volver al Menú Principal", () => OnReturnToMenu?.Invoke()));
    }

    private void BuildHelpView()
    {
        var (holder, body) = MakeModalCard("Ayuda y Controles (F1)", 660f, 540f);
        _helpView = holder;

        var helpText = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text =
                "• Ratón: Haz clic y arrastra desde cualquier zona del campo para apuntar ángulo y potencia.\n" +
                "• Teclado: ← / → ajusta ángulo · ↑ / ↓ ajusta potencia · Q / E cambia arma · A / D mueve el tanque.\n" +
                "• Disparo: Espacio o Enter (o botón FUEGO).\n" +
                "• Utilidades: Escudo Deflector absorbe hasta 50 de daño · Paracaídas se despliega solo al caer · " +
                "Teletransporte te reubica haciendo clic en una columna.\n" +
                "• Accesibilidad: A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 escalan la interfaz de 100% a 200%. " +
                "Incluye paleta Alto Contraste y modo Movimiento Reducido.\n" +
                "• Economía: Ganas créditos por daño, bajas y victorias de ronda para equiparte en la Tienda entre rondas.\n" +
                "• Pausa: P o Esc."
        };
        body.AddChild(helpText);
        body.AddChild(MakeMenuButton("Cerrar", () =>
        {
            if (_activeSession != null && _activeSession.Phase != TurnPhase.RoundOver && _activeSession.Phase != TurnPhase.MatchOver)
                OnResume?.Invoke();
            else
                ShowMenu();
        }));
    }

    private void BuildCreditsView()
    {
        var (holder, body) = MakeModalCard("Créditos — GPL-3.0", 560f, 380f);
        _creditsView = holder;

        var text = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            Text =
                "Scorched Tanks — Artillería Balística v1.0.0\n" +
                "Serie: AI-Games Series #21\n" +
                "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
                "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
                "Licencia: GNU General Public License v3.0 (GPL-3.0)\n" +
                "Motor: Godot Engine 4.5 .NET / C# .NET 8 / xUnit\n\n" +
                "Todo el código, física balística, generación de terreno destructible, gráficos y audio son 100 % procedurales."
        };
        body.AddChild(text);
        body.AddChild(MakeMenuButton("Volver al Menú", ShowMenu));
    }

    private void BuildShopView()
    {
        var (holder, body) = MakeModalCard("Tienda Táctica — Entre Rondas", 880f, 640f);
        _shopView = holder;

        _shopTitle = new Label { Text = "Resumen de Ronda", HorizontalAlignment = HorizontalAlignment.Center };
        _shopTitle.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize);
        body.AddChild(_shopTitle);

        _shopRoundInfo = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _shopRoundInfo.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        body.AddChild(_shopRoundInfo);

        _shopPlayerTabs = new HFlowContainer();
        _shopPlayerTabs.AddThemeConstantOverride("h_separation", 8);
        body.AddChild(_shopPlayerTabs);

        _shopWalletLabel = new Label();
        _shopWalletLabel.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize);
        body.AddChild(_shopWalletLabel);

        _shopFeedbackLabel = new Label();
        _shopFeedbackLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        body.AddChild(_shopFeedbackLabel);

        _shopGrid = new GridContainer { Columns = 3 };
        _shopGrid.AddThemeConstantOverride("h_separation", 8);
        _shopGrid.AddThemeConstantOverride("v_separation", 8);
        body.AddChild(_shopGrid);

        var nextBtn = new Button
        {
            Text = "Siguiente Ronda →",
            CustomMinimumSize = new GodotVec2(240, 42),
            FocusMode = FocusModeEnum.None
        };
        nextBtn.Pressed += () => OnNextRound?.Invoke();
        body.AddChild(nextBtn);
    }

    private void RebuildShopContents()
    {
        if (_activeSession == null) return;
        var summary = _activeSession.LastRoundSummary;
        if (summary != null)
        {
            _shopTitle.Text = summary.IsDraw
                ? $"Ronda {summary.RoundNumber} — Empate"
                : $"Ronda {summary.RoundNumber} — Ganador: {summary.WinnerName}";
            _shopRoundInfo.Text = string.Join("  |  ",
                summary.Awards.Select(a => $"{a.Name}: +${a.CreditsEarned} ({a.DamageThisRound} daño, {a.KillsThisRound} baja)"));
        }

        foreach (Node ch in _shopPlayerTabs.GetChildren()) ch.QueueFree();
        foreach (var t in _activeSession.Tanks.Where(t => !t.IsAi))
        {
            int tid = t.Id;
            var tab = new Button
            {
                Text = $"{GameTheme.GetEmblemGlyph(t.Emblem)} {t.Name} (${t.Credits})",
                FocusMode = FocusModeEnum.None
            };
            bool active = tid == _selectedShopTankId;
            tab.AddThemeStyleboxOverride("normal",
                GameTheme.MakePanelStyle(active ? _palette.Accent : _palette.BgCard, _palette.Border, active ? 2 : 1, 5, 6));
            tab.AddThemeColorOverride("font_color", active ? _palette.BgWindow : _palette.TextPrimary);
            tab.Pressed += () =>
            {
                _selectedShopTankId = tid;
                RebuildShopContents();
            };
            _shopPlayerTabs.AddChild(tab);
        }

        var buyer = _activeSession.Tanks[Math.Clamp(_selectedShopTankId, 0, _activeSession.Tanks.Count - 1)];
        _shopWalletLabel.Text = $"Comprando para: {buyer.Name}  ·  Saldo: ${buyer.Credits}  ·  Blindaje máx: {buyer.MaxHp} HP";

        foreach (Node ch in _shopGrid.GetChildren()) ch.QueueFree();

        foreach (var w in WeaponCatalog.Weapons.Where(w => !w.Unlimited))
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel",
                GameTheme.MakePanelStyle(_palette.BgCard, _palette.Border, 1, 6, 8));
            var vb = new VBoxContainer();
            vb.AddThemeConstantOverride("separation", 4);

            var title = new Label { Text = $"{w.Name}" };
            title.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize + 1);
            var desc = new Label
            {
                Text = w.Description,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new GodotVec2(210, 42)
            };
            desc.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 2);
            var meta = new Label { Text = $"Pack +{w.PackSize} · Tienes: {buyer.GetAmmo(w.Id)} · ${w.Price}" };
            meta.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);

            var buyBtn = new Button
            {
                Text = $"Comprar (${w.Price})",
                Disabled = buyer.Credits < w.Price,
                FocusMode = FocusModeEnum.None
            };
            WeaponId wid = w.Id;
            buyBtn.Pressed += () =>
            {
                var res = _activeSession.BuyWeapon(buyer.Id, wid);
                _shopFeedbackLabel.Text = res.Message;
                if (res.Success) OnPlaySfx?.Invoke(GameEventKind.CashChime);
                RebuildShopContents();
            };

            vb.AddChild(title);
            vb.AddChild(desc);
            vb.AddChild(meta);
            vb.AddChild(buyBtn);
            card.AddChild(vb);
            _shopGrid.AddChild(card);
        }

        // Extra Repair / Armor Reinforcement Card
        {
            var card = new PanelContainer();
            card.AddThemeStyleboxOverride("panel",
                GameTheme.MakePanelStyle(_palette.BgCard, _palette.Success, 1, 6, 8));
            var vb = new VBoxContainer();
            vb.AddThemeConstantOverride("separation", 4);
            var title = new Label { Text = "Refuerzo de Blindaje" };
            title.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize + 1);
            var desc = new Label
            {
                Text = "Aumenta el HP máximo en +15 (hasta 150 HP) para las rondas restantes.",
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                CustomMinimumSize = new GodotVec2(210, 42)
            };
            desc.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 2);
            var meta = new Label { Text = $"Actual: {buyer.MaxHp} HP · ${SimulationConstants.RepairKitPrice}" };
            meta.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
            var buyBtn = new Button
            {
                Text = $"Comprar (${SimulationConstants.RepairKitPrice})",
                Disabled = buyer.Credits < SimulationConstants.RepairKitPrice || buyer.MaxHp >= 150,
                FocusMode = FocusModeEnum.None
            };
            buyBtn.Pressed += () =>
            {
                var res = _activeSession.BuyRepairKit(buyer.Id);
                _shopFeedbackLabel.Text = res.Message;
                if (res.Success) OnPlaySfx?.Invoke(GameEventKind.CashChime);
                RebuildShopContents();
            };
            vb.AddChild(title);
            vb.AddChild(desc);
            vb.AddChild(meta);
            vb.AddChild(buyBtn);
            card.AddChild(vb);
            _shopGrid.AddChild(card);
        }
    }

    private void BuildSummaryView()
    {
        var (holder, body) = MakeModalCard("Resumen Final de Partida", 720f, 520f);
        _summaryView = holder;

        _summaryTitle = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _summaryTitle.AddThemeFontSizeOverride("font_size", GameTheme.HeaderFontSize + 2);
        body.AddChild(_summaryTitle);

        _summaryList = new VBoxContainer();
        _summaryList.AddThemeConstantOverride("separation", 8);
        body.AddChild(_summaryList);

        var row = new HFlowContainer();
        row.AddThemeConstantOverride("h_separation", 12);
        row.AddChild(MakeMenuButton("Revancha", () => OnRestart?.Invoke()));
        row.AddChild(MakeMenuButton("Menú Principal", () => OnReturnToMenu?.Invoke()));
        body.AddChild(row);
    }

    private static Label MakeLabel(string text)
    {
        var lbl = new Label { Text = text, VerticalAlignment = VerticalAlignment.Center };
        lbl.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize - 1);
        return lbl;
    }

    private static OptionButton MakeOption(string[] items)
    {
        var ob = new OptionButton
        {
            ClipText = true,
            CustomMinimumSize = new GodotVec2(240, 34),
            FocusMode = FocusModeEnum.None
        };
        foreach (string item in items) ob.AddItem(item);
        return ob;
    }

    private static Button MakeMenuButton(string text, Action onClick)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(140, 36)
        };
        btn.Pressed += onClick;
        return btn;
    }
}
