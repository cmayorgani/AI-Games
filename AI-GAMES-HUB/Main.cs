using System;
using System.Collections.Generic;
using System.IO;
using AiGamesHub.GodotUi;
using AiGamesHub.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

[GlobalClass]
public partial class Main : Control
{
    private const float GridHSeparation = 16f;
    private const float GridVSeparation = 16f;

    private HubSettings _settings = new();
    private HubPalette _palette = HubTheme.AzulEspacial;
    private GameCategory _activeCategory = GameCategory.Todos;
    private bool _onlyFavorites;
    private string? _repoRoot;
    private bool _isWindows;

    private ColorRect _bg = null!;
    private Label _titleLabel = null!;
    private Label _statusLabel = null!;
    private Button _zoomBtn = null!;
    private Button _favFilterBtn = null!;
    private LineEdit _searchInput = null!;
    private PanelContainer _recentsPanel = null!;
    private HFlowContainer _recentsRow = null!;
    private ScrollContainer _scroll = null!;
    private GridContainer _grid = null!;
    private Label _emptyLabel = null!;
    private readonly Dictionary<GameCategory, Button> _categoryButtons = new();
    private ColorRect? _modal;

    public override void _Ready()
    {
        _settings = HubSettings.Load();
        _palette = HubTheme.Get(_settings.PaletteId);
        _isWindows = OS.GetName().Contains("Windows", StringComparison.OrdinalIgnoreCase);

        string exeDir = Path.GetDirectoryName(OS.GetExecutablePath()) ?? Directory.GetCurrentDirectory();
        _repoRoot = HubFilter.FindRepoRoot(ProjectSettings.GlobalizePath("res://"), Directory.Exists)
            ?? HubFilter.FindRepoRoot(exeDir, Directory.Exists)
            ?? HubFilter.FindRepoRoot(Directory.GetCurrentDirectory(), Directory.Exists);

        Theme = HubTheme.BuildTheme(_palette);
        BuildLayout();
        UpdateFilterButtonStyles();
        ApplyUiScale(_settings.UiScale, save: false);
        RebuildRecentsStrip();
        RebuildCards();
        Resized += UpdateGridColumns;
        _scroll.Resized += UpdateGridColumns;
        CallDeferred(nameof(UpdateGridColumns));
    }

    private void BuildLayout()
    {
        _bg = new ColorRect { Color = _palette.Bg };
        _bg.SetAnchorsPreset(LayoutPreset.FullRect);
        AddChild(_bg);

        var root = new VBoxContainer();
        root.SetAnchorsPreset(LayoutPreset.FullRect);
        root.AddThemeConstantOverride("separation", 12);
        root.OffsetLeft = 16;
        root.OffsetRight = -16;
        root.OffsetTop = 14;
        root.OffsetBottom = -14;
        AddChild(root);

        var header = new PanelContainer();
        root.AddChild(header);
        var hFlow = new HFlowContainer();
        hFlow.AddThemeConstantOverride("h_separation", 10);
        hFlow.AddThemeConstantOverride("v_separation", 8);
        header.AddChild(hFlow);

        _titleLabel = new Label
        {
            Text = "AI-GAMES HUB v1.0.0 · 23 JUEGOS",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            VerticalAlignment = VerticalAlignment.Center
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 28);
        _titleLabel.AddThemeColorOverride("font_color", _palette.Accent);
        hFlow.AddChild(_titleLabel);

        var palOpt = new OptionButton
        {
            ClipText = true,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(180, 0)
        };
        palOpt.AddItem("Azul Espacial", 0);
        palOpt.AddItem("Verde Táctico", 1);
        palOpt.AddItem("Alto Contraste", 2);
        palOpt.Selected = (int)_settings.PaletteId;
        palOpt.ItemSelected += idx => ApplyPalette((HubPaletteId)(int)idx);
        hFlow.AddChild(palOpt);

        var zOut = new Button { Text = "A-", FocusMode = FocusModeEnum.None };
        zOut.Pressed += () => ApplyUiScale(_settings.UiScale - 0.25f, save: true);
        hFlow.AddChild(zOut);

        _zoomBtn = new Button { Text = "Zoom 100%", FocusMode = FocusModeEnum.None };
        _zoomBtn.Pressed += () => ApplyUiScale(_settings.UiScale >= 2.0f ? 1.0f : _settings.UiScale + 0.25f, save: true);
        hFlow.AddChild(_zoomBtn);

        var zIn = new Button { Text = "A+", FocusMode = FocusModeEnum.None };
        zIn.Pressed += () => ApplyUiScale(_settings.UiScale + 0.25f, save: true);
        hFlow.AddChild(zIn);

        var applyAccBtn = new Button
        {
            Text = "Aplicar accesibilidad",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Propaga el zoom actual a los archivos de ajustes compatibles de los juegos."
        };
        applyAccBtn.Pressed += PropagateAccessibility;
        hFlow.AddChild(applyAccBtn);

        var helpBtn = new Button { Text = "Ayuda (F1)", FocusMode = FocusModeEnum.None };
        helpBtn.Pressed += ShowHelp;
        hFlow.AddChild(helpBtn);

        var credBtn = new Button { Text = "Créditos", FocusMode = FocusModeEnum.None };
        credBtn.Pressed += ShowCredits;
        hFlow.AddChild(credBtn);

        // Barra de categorías + favoritos + buscador
        var filterRow = new HFlowContainer();
        filterRow.AddThemeConstantOverride("h_separation", 8);
        filterRow.AddThemeConstantOverride("v_separation", 8);
        root.AddChild(filterRow);

        _categoryButtons.Clear();
        foreach (GameCategory cat in Enum.GetValues<GameCategory>())
        {
            var c = cat;
            var btn = new Button
            {
                Text = HubCatalog.CategoryLabel(cat),
                FocusMode = FocusModeEnum.None
            };
            btn.Pressed += () =>
            {
                _activeCategory = c;
                UpdateFilterButtonStyles();
                RebuildCards();
            };
            _categoryButtons[c] = btn;
            filterRow.AddChild(btn);
        }

        _favFilterBtn = new Button
        {
            Text = "★ Favoritos",
            FocusMode = FocusModeEnum.None,
            TooltipText = "Mostrar únicamente tus juegos favoritos."
        };
        _favFilterBtn.Pressed += () =>
        {
            _onlyFavorites = !_onlyFavorites;
            UpdateFilterButtonStyles();
            RebuildCards();
        };
        filterRow.AddChild(_favFilterBtn);

        _searchInput = new LineEdit
        {
            PlaceholderText = "Buscar juego...",
            CustomMinimumSize = new GodotVec2(240, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClearButtonEnabled = true
        };
        _searchInput.TextChanged += _ => RebuildCards();
        filterRow.AddChild(_searchInput);

        // Franja compacta de juegos recientes
        _recentsPanel = new PanelContainer { Visible = false };
        _recentsPanel.AddThemeStyleboxOverride("panel", HubTheme.MakeBox(_palette.Surface, _palette.Border, 1, 8, 8));
        _recentsRow = new HFlowContainer();
        _recentsRow.AddThemeConstantOverride("h_separation", 8);
        _recentsRow.AddThemeConstantOverride("v_separation", 6);
        _recentsPanel.AddChild(_recentsRow);
        root.AddChild(_recentsPanel);

        _scroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        root.AddChild(_scroll);

        var scrollContent = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        scrollContent.AddThemeConstantOverride("separation", 12);
        _scroll.AddChild(scrollContent);

        _grid = new GridContainer
        {
            Columns = 3,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _grid.AddThemeConstantOverride("h_separation", (int)GridHSeparation);
        _grid.AddThemeConstantOverride("v_separation", (int)GridVSeparation);
        scrollContent.AddChild(_grid);

        _emptyLabel = new Label
        {
            Visible = false,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _emptyLabel.AddThemeFontSizeOverride("font_size", 22);
        _emptyLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
        scrollContent.AddChild(_emptyLabel);

        UpdateGridColumns();

        _statusLabel = new Label
        {
            Text = "Selecciona un juego para iniciarlo.",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 19);
        root.AddChild(_statusLabel);
    }

    private void ApplyChipStyle(Button btn, bool active)
    {
        if (active)
        {
            btn.AddThemeStyleboxOverride("normal", HubTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
            btn.AddThemeStyleboxOverride("hover", HubTheme.MakeBox(_palette.Accent.Lightened(0.10f), _palette.Text, 2, 8, 10));
            btn.AddThemeStyleboxOverride("focus", HubTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
            btn.AddThemeStyleboxOverride("pressed", HubTheme.MakeBox(_palette.Accent.Darkened(0.15f), _palette.Text, 2, 8, 10));
            btn.AddThemeColorOverride("font_color", _palette.Bg);
            btn.AddThemeColorOverride("font_hover_color", _palette.Bg);
            btn.AddThemeColorOverride("font_focus_color", _palette.Bg);
            btn.AddThemeColorOverride("font_pressed_color", _palette.Bg);
        }
        else
        {
            btn.RemoveThemeStyleboxOverride("normal");
            btn.RemoveThemeStyleboxOverride("hover");
            btn.RemoveThemeStyleboxOverride("focus");
            btn.RemoveThemeStyleboxOverride("pressed");
            btn.RemoveThemeColorOverride("font_color");
            btn.RemoveThemeColorOverride("font_hover_color");
            btn.RemoveThemeColorOverride("font_focus_color");
            btn.RemoveThemeColorOverride("font_pressed_color");
        }
    }

    private void UpdateFilterButtonStyles()
    {
        foreach (var (cat, btn) in _categoryButtons)
        {
            ApplyChipStyle(btn, cat == _activeCategory);
        }
        if (_favFilterBtn != null)
        {
            ApplyChipStyle(_favFilterBtn, _onlyFavorites);
        }
    }

    private static string ShortGameTitle(string fullTitle)
    {
        int sep = fullTitle.IndexOf(" — ", StringComparison.Ordinal);
        return sep > 0 ? fullTitle[..sep] : fullTitle;
    }

    private void RebuildRecentsStrip()
    {
        if (_recentsPanel == null || _recentsRow == null) return;
        foreach (Node ch in _recentsRow.GetChildren()) ch.QueueFree();

        var recents = HubFilter.ResolveRecents(HubCatalog.Games, _settings.RecentSlugs);
        _recentsPanel.Visible = recents.Count > 0;
        if (recents.Count == 0) return;

        _recentsPanel.AddThemeStyleboxOverride("panel", HubTheme.MakeBox(_palette.Surface, _palette.Border, 1, 8, 8));
        var label = new Label
        {
            Text = "Recientes:",
            VerticalAlignment = VerticalAlignment.Center
        };
        label.AddThemeFontSizeOverride("font_size", 18);
        label.AddThemeColorOverride("font_color", _palette.TextMuted);
        _recentsRow.AddChild(label);

        foreach (var game in recents)
        {
            string? exePath = HubFilter.ResolveExecutablePath(game, _repoRoot, _isWindows, File.Exists);
            var pill = new Button
            {
                Text = $"▶ {ShortGameTitle(game.Title)}",
                TooltipText = game.Title,
                FocusMode = FocusModeEnum.None,
                Disabled = exePath == null
            };
            pill.AddThemeFontSizeOverride("font_size", 17);
            pill.AddThemeStyleboxOverride("normal", HubTheme.MakeBox(_palette.SurfaceAlt, _palette.Border, 1, 14, 7));
            pill.AddThemeStyleboxOverride("hover", HubTheme.MakeBox(_palette.SurfaceAlt.Lightened(0.14f), _palette.Accent, 2, 14, 7));
            pill.AddThemeStyleboxOverride("pressed", HubTheme.MakeBox(_palette.Accent.Darkened(0.28f), _palette.Accent, 2, 14, 7));
            pill.AddThemeColorOverride("font_color", _palette.Text);
            pill.AddThemeColorOverride("font_hover_color", _palette.Accent);
            if (exePath != null)
            {
                var targetGame = game;
                string launchPath = exePath;
                pill.Pressed += () => LaunchGame(targetGame, launchPath);
            }
            _recentsRow.AddChild(pill);
        }
    }

    private void LaunchGame(HubGameEntry game, string launchPath)
    {
        int pid = OS.CreateProcess(launchPath, Array.Empty<string>());
        if (pid > 0)
        {
            _settings.RecordRecent(game.Slug);
            _settings.Save();
            RebuildRecentsStrip();
            _statusLabel.Text = $"Iniciado {game.Title} (PID {pid}).";
        }
        else
        {
            _statusLabel.Text = $"No se pudo iniciar {game.Title}: {launchPath}";
        }
    }

    private void PropagateAccessibility()
    {
        int updated = HubSettings.PropagateAccessibilityToGames(_settings.UiScale, _settings.ReducedMotion, _repoRoot);
        int pct = Mathf.RoundToInt(_settings.UiScale * 100f);
        _statusLabel.Text = updated > 0
            ? $"Accesibilidad aplicada (Zoom {pct}%) en {updated} archivo(s) de configuración."
            : $"Accesibilidad (Zoom {pct}%): no se encontraron archivos de ajustes compatibles.";
    }

    private void UpdateGridColumns()
    {
        if (_grid == null) return;
        float availableWidth = _scroll != null && _scroll.Size.X > 100f
            ? _scroll.Size.X - 20f
            : Mathf.Max(320f, Size.X - 52f);
        _grid.Columns = HubFilter.ComputeGridColumns(availableWidth, hSeparation: GridHSeparation);
    }

    private void RebuildCards()
    {
        foreach (Node ch in _grid.GetChildren()) ch.QueueFree();
        var items = HubFilter.Filter(HubCatalog.Games, _activeCategory, _searchInput.Text, _onlyFavorites, _settings.FavoriteSlugs);

        _emptyLabel.Visible = items.Count == 0;
        if (items.Count == 0)
        {
            _emptyLabel.Text = _onlyFavorites
                ? "No hay juegos favoritos que coincidan con el filtro actual. Pulsa ☆ en una tarjeta para agregarlo."
                : "No se encontraron juegos que coincidan con tu búsqueda.";
        }

        foreach (var game in items)
        {
            var card = new PanelContainer
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(0, 220)
            };
            card.AddThemeStyleboxOverride("panel", HubTheme.MakeBox(_palette.Surface, _palette.Border, 1, 10, 14));
            var vbox = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
            vbox.AddThemeConstantOverride("separation", 10);
            card.AddChild(vbox);

            var top = new HBoxContainer();
            top.AddThemeConstantOverride("separation", 10);
            var tex = GD.Load<Texture2D>($"res://assets/games/{game.IconFileName}");
            if (tex != null)
            {
                top.AddChild(new TextureRect
                {
                    Texture = tex,
                    CustomMinimumSize = new GodotVec2(64, 64),
                    ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                    StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
                });
            }

            var titleBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var nameLbl = new Label
            {
                Text = game.Title,
                AutowrapMode = TextServer.AutowrapMode.Word,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(10, 0)
            };
            nameLbl.AddThemeFontSizeOverride("font_size", 25);
            nameLbl.AddThemeColorOverride("font_color", _palette.Accent);
            titleBox.AddChild(nameLbl);

            var catLbl = new Label
            {
                Text = $"{HubCatalog.CategoryLabel(game.Category)} · v{game.Version}",
                AutowrapMode = TextServer.AutowrapMode.Word,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(10, 0)
            };
            catLbl.AddThemeFontSizeOverride("font_size", 18);
            catLbl.AddThemeColorOverride("font_color", _palette.TextMuted);
            titleBox.AddChild(catLbl);

            top.AddChild(titleBox);

            var cardActions = new HBoxContainer { SizeFlagsVertical = SizeFlags.ShrinkBegin };
            cardActions.AddThemeConstantOverride("separation", 6);

            bool isFav = _settings.IsFavorite(game.Slug);
            var favBtn = new Button
            {
                Text = isFav ? "★" : "☆",
                TooltipText = isFav ? "Quitar de favoritos" : "Agregar a favoritos",
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new GodotVec2(40, 40)
            };
            favBtn.AddThemeFontSizeOverride("font_size", 22);
            favBtn.AddThemeColorOverride("font_color", isFav ? _palette.Accent : _palette.TextMuted);
            favBtn.AddThemeColorOverride("font_hover_color", _palette.Accent);
            var favGame = game;
            favBtn.Pressed += () =>
            {
                bool nowFav = _settings.ToggleFavorite(favGame.Slug);
                _settings.Save();
                RebuildCards();
                _statusLabel.Text = nowFav
                    ? $"{favGame.Title} agregado a Favoritos."
                    : $"{favGame.Title} quitado de Favoritos.";
            };
            cardActions.AddChild(favBtn);

            var infoBtn = new Button
            {
                Text = "i",
                TooltipText = "Detalles y notas de versión",
                FocusMode = FocusModeEnum.None,
                CustomMinimumSize = new GodotVec2(40, 40)
            };
            infoBtn.AddThemeFontSizeOverride("font_size", 20);
            var infoGame = game;
            infoBtn.Pressed += () => ShowGameDetails(infoGame);
            cardActions.AddChild(infoBtn);

            top.AddChild(cardActions);
            vbox.AddChild(top);

            var desc = new Label
            {
                Text = game.Description,
                AutowrapMode = TextServer.AutowrapMode.Word,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                SizeFlagsVertical = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(10, 0)
            };
            desc.AddThemeFontSizeOverride("font_size", 20);
            vbox.AddChild(desc);

            string? exePath = HubFilter.ResolveExecutablePath(game, _repoRoot, _isWindows, File.Exists);
            var playBtn = new Button
            {
                Text = exePath != null ? "▶ Jugar" : "No exportado",
                Disabled = exePath == null
            };
            playBtn.AddThemeFontSizeOverride("font_size", 22);
            if (exePath != null)
            {
                playBtn.AddThemeStyleboxOverride("normal", HubTheme.MakeBox(_palette.Accent, _palette.Text, 1, 8, 10));
                playBtn.AddThemeStyleboxOverride("hover", HubTheme.MakeBox(_palette.Accent.Lightened(0.12f), _palette.Text, 2, 8, 10));
                playBtn.AddThemeStyleboxOverride("focus", HubTheme.MakeBox(_palette.Accent, _palette.Text, 2, 8, 10));
                playBtn.AddThemeStyleboxOverride("pressed", HubTheme.MakeBox(_palette.Accent.Darkened(0.16f), _palette.Text, 2, 8, 10));
                playBtn.AddThemeColorOverride("font_color", _palette.Bg);
                playBtn.AddThemeColorOverride("font_hover_color", _palette.Bg);
                playBtn.AddThemeColorOverride("font_focus_color", _palette.Bg);
                playBtn.AddThemeColorOverride("font_pressed_color", _palette.Bg);

                var targetGame = game;
                string launchPath = exePath;
                playBtn.Pressed += () => LaunchGame(targetGame, launchPath);
            }
            vbox.AddChild(playBtn);
            _grid.AddChild(card);
        }

        string favSuffix = _onlyFavorites ? " · Solo favoritos" : "";
        _statusLabel.Text = $"Mostrando {items.Count} de {HubCatalog.Games.Count} juegos{favSuffix} · Repositorio: {_repoRoot ?? "modo instalado"}";
        UpdateGridColumns();
    }

    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
        if (key.CtrlPressed)
        {
            if (key.Keycode is Key.Plus or Key.Equal or Key.KpAdd) { ApplyUiScale(_settings.UiScale + 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Minus or Key.KpSubtract) { ApplyUiScale(_settings.UiScale - 0.25f, true); GetViewport().SetInputAsHandled(); return; }
            if (key.Keycode is Key.Key0 or Key.Kp0) { ApplyUiScale(1.0f, true); GetViewport().SetInputAsHandled(); return; }
        }
        if (key.Keycode == Key.F1) { ShowHelp(); GetViewport().SetInputAsHandled(); }
        else if (key.Keycode == Key.Escape && _modal != null) { CloseModal(); GetViewport().SetInputAsHandled(); }
    }

    private void ApplyPalette(HubPaletteId id)
    {
        _settings.PaletteId = id;
        _palette = HubTheme.Get(id);
        Theme = HubTheme.BuildTheme(_palette);
        _bg.Color = _palette.Bg;
        _titleLabel.AddThemeColorOverride("font_color", _palette.Accent);
        _emptyLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
        UpdateFilterButtonStyles();
        ApplyUiScale(_settings.UiScale, save: false);
        _settings.Save();
        RebuildRecentsStrip();
        RebuildCards();
    }

    private void ApplyUiScale(float scale, bool save)
    {
        _settings.UiScale = Mathf.Clamp(MathF.Round(scale * 4f) / 4f, 1.0f, 2.0f);
        var root = GetTree()?.Root;
        if (root != null)
        {
            root.ContentScaleFactor = _settings.UiScale;
        }
        _zoomBtn.Text = $"Zoom {Mathf.RoundToInt(_settings.UiScale * 100f)}%";
        if (save) _settings.Save();
        UpdateGridColumns();
        CallDeferred(nameof(UpdateGridColumns));
    }

    private void ShowModalText(string title, string body)
    {
        CloseModal();
        _modal = new ColorRect { Color = new Color(0, 0, 0, 0.72f), MouseFilter = MouseFilterEnum.Stop };
        _modal.SetAnchorsPreset(LayoutPreset.FullRect);
        var center = new CenterContainer();
        center.SetAnchorsPreset(LayoutPreset.FullRect);

        float modalWidth = Mathf.Min(760f, Mathf.Max(360f, Size.X - 64f));
        float scrollMaxHeight = Mathf.Min(260f, Mathf.Max(120f, Size.Y - 240f));
        var card = new PanelContainer { CustomMinimumSize = new GodotVec2(modalWidth, 0) };
        card.AddThemeStyleboxOverride("panel", HubTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 20));
        var box = new VBoxContainer();
        box.AddThemeConstantOverride("separation", 14);

        var t = new Label
        {
            Text = title,
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        t.AddThemeFontSizeOverride("font_size", 30);
        t.AddThemeColorOverride("font_color", _palette.Accent);
        box.AddChild(t);

        var bodyScroll = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            CustomMinimumSize = new GodotVec2(0, scrollMaxHeight)
        };
        var bodyLbl = new Label
        {
            Text = body,
            AutowrapMode = TextServer.AutowrapMode.Word,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        bodyScroll.AddChild(bodyLbl);
        box.AddChild(bodyScroll);

        var close = new Button { Text = "Cerrar (Esc)" };
        close.Pressed += CloseModal;
        box.AddChild(close);
        card.AddChild(box);
        center.AddChild(card);
        _modal.AddChild(center);
        AddChild(_modal);
        close.GrabFocus();
    }

    private void CloseModal()
    {
        _modal?.QueueFree();
        _modal = null;
    }

    private void ShowGameDetails(HubGameEntry game)
    {
        string? exePath = HubFilter.ResolveExecutablePath(game, _repoRoot, _isWindows, File.Exists);
        string statusText = exePath != null ? $"Disponible ({exePath})" : "No exportado";
        ShowModalText(
            game.Title,
            $"{game.Description}\n\n" +
            $"• Versión: v{game.Version}\n" +
            $"• Categoría: {HubCatalog.CategoryLabel(game.Category)}\n" +
            $"• Binario Linux: {game.LinuxBinaryName}\n" +
            $"• Binario Windows: {game.WindowsBinaryName}\n" +
            $"• Licencia: GNU GPL-3.0\n" +
            $"• Archivo de ajustes: {game.SettingsFileName}\n" +
            $"• Estado actual: {statusText}");
    }

    private void ShowHelp() => ShowModalText(
        "AI-Games Hub — Ayuda",
        "• Filtra por categoría (Simulación, Arcade, Carreras, Puzzle), usa ★ Favoritos o el buscador.\n" +
        "• Usa ☆ / ★ en cada tarjeta para fijar favoritos e i para ver detalles y notas de versión.\n" +
        "• La franja Recientes permite relanzar rápidamente los últimos juegos iniciados.\n" +
        "• Pulsa ▶ Jugar para abrir el ejecutable nativo correspondiente.\n" +
        "• Zoom global (baja visión): A- / Zoom % / A+ o Ctrl++ / Ctrl+- / Ctrl+0 (100%–200%). Aplicar accesibilidad propaga el zoom a los archivos de ajustes compatibles.\n" +
        "• F1: Ayuda · Esc: Cerrar ventana.");

    private void ShowCredits() => ShowModalText(
        "Créditos — AI-Games Series",
        "Autor: Carlos Mayorga Hernández (@cmayorgani)\n" +
        "Repositorio: https://github.com/cmayorgani/AI-Games\n" +
        "Licencia: GNU GPL-3.0\n\n" +
        "Godot 4.5 .NET · C# / .NET 8 · xUnit · Google Antigravity");
}
