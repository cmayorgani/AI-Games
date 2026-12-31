using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Panel lateral derecho con tarjetas de caballos (borde punteado animado en selección + popup hover >= 200%),
/// botón de Sprint en Grand Prix Táctico, tabla de clasificación de Copa y ticker de narración en vivo.
/// </summary>
public partial class RaceSidebar : PanelContainer
{
    private Label _modeHeader = null!;
    private Button _sprintBtn = null!;
    private VBoxContainer _cardsBox = null!;
    private Label _standingsTitle = null!;
    private VBoxContainer _standingsBox = null!;
    private RichTextLabel _commentaryLog = null!;

    private readonly List<(RunnerState Runner, Button CardBtn, DashedBorderOverlay Overlay)> _cardEntries = new();
    private RunHorseSession? _session;
    private GamePalette _palette = GameTheme.HipodromoClasico;
    private bool _reducedMotion;
    private double _refreshTimer;
    private int _lastCommentaryCount = -1;
    private string? _hoveredHorseId;

    public event Action<string>? HorseSelected;
    public event Action? SprintRequested;
    public event Action<RunnerState?, Rect2>? CardHovered;

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            foreach (var (_, _, overlay) in _cardEntries)
            {
                overlay.SetReducedMotion(_reducedMotion);
            }
        }
    }

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(320, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        _modeHeader = new Label
        {
            Text = "PARTICIPANTES",
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _modeHeader.AddThemeFontSizeOverride("font_size", 15);
        vbox.AddChild(_modeHeader);

        _sprintBtn = new Button
        {
            Text = "⚡ SPRINT (Espacio)",
            CustomMinimumSize = new GodotVec2(0, 38),
            Visible = false,
            TooltipText = "Impulso rápido en Grand Prix Táctico (consume resistencia)"
        };
        _sprintBtn.Pressed += () => SprintRequested?.Invoke();
        vbox.AddChild(_sprintBtn);

        var cardsScroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(0, 180)
        };
        vbox.AddChild(cardsScroll);

        _cardsBox = new VBoxContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _cardsBox.AddThemeConstantOverride("separation", 5);
        cardsScroll.AddChild(_cardsBox);

        vbox.AddChild(new HSeparator());

        _standingsTitle = new Label { Text = "CLASIFICACIÓN (10-6-4-2-1)" };
        _standingsTitle.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_standingsTitle);

        _standingsBox = new VBoxContainer();
        _standingsBox.AddThemeConstantOverride("separation", 2);
        vbox.AddChild(_standingsBox);

        vbox.AddChild(new HSeparator());

        var logTitle = new Label { Text = "RELATO EN VIVO" };
        logTitle.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(logTitle);

        _commentaryLog = new RichTextLabel
        {
            CustomMinimumSize = new GodotVec2(0, 110),
            ScrollFollowing = true,
            BbcodeEnabled = true,
            FitContent = false
        };
        _commentaryLog.AddThemeFontSizeOverride("normal_font_size", 12);
        vbox.AddChild(_commentaryLog);
    }

    public void AttachSession(RunHorseSession? session)
    {
        _session = session;
        _lastCommentaryCount = -1;
        RebuildCards();
        RefreshDynamicContent();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        RebuildCards();
        RefreshDynamicContent();
    }

    public override void _Process(double delta)
    {
        if (_session == null)
        {
            return;
        }

        _refreshTimer += delta;
        if (_refreshTimer < 0.08)
        {
            return;
        }
        _refreshTimer = 0.0;
        RefreshDynamicContent();
    }

    private void RebuildCards()
    {
        foreach (var child in _cardsBox.GetChildren())
        {
            child.QueueFree();
        }
        _cardEntries.Clear();
        _hoveredHorseId = null;

        if (_session == null)
        {
            return;
        }

        _modeHeader.Text = _session.Mode == RaceMode.GrandPrixTactico
            ? "CABALLOS · GRAND PRIX TÁCTICO"
            : "CABALLOS · SORTEO JUSTO CSPRNG";
        _sprintBtn.Visible = _session.Mode == RaceMode.GrandPrixTactico;

        foreach (var runner in _session.Runners.OrderBy(r => r.Lane))
        {
            var r = runner;
            var btn = new Button
            {
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(0, 48),
                Alignment = HorizontalAlignment.Left,
                ClipText = true
            };

            var silk = new Color(r.Profile.ColorHex);
            var normalBox = GameTheme.MakeBox(_palette.Surface, silk, 2, 6, 8);
            var hoverBox = GameTheme.MakeBox(_palette.SurfaceElevated, _palette.Accent, 2, 6, 8);
            btn.AddThemeStyleboxOverride("normal", normalBox);
            btn.AddThemeStyleboxOverride("hover", hoverBox);
            btn.AddThemeStyleboxOverride("focus", hoverBox);

            var overlay = new DashedBorderOverlay();
            btn.AddChild(overlay);
            overlay.Configure(r.IsPlayerSelected, _palette.Selected, _reducedMotion, 3.0f);

            btn.Pressed += () => HorseSelected?.Invoke(r.Profile.Id);
            btn.MouseEntered += () =>
            {
                _hoveredHorseId = r.Profile.Id;
                CardHovered?.Invoke(r, btn.GetGlobalRect());
            };
            btn.MouseExited += () =>
            {
                if (string.Equals(_hoveredHorseId, r.Profile.Id, StringComparison.OrdinalIgnoreCase))
                {
                    _hoveredHorseId = null;
                    CardHovered?.Invoke(null, new Rect2());
                }
            };

            _cardsBox.AddChild(btn);
            _cardEntries.Add((r, btn, overlay));
        }
    }

    private void RefreshDynamicContent()
    {
        if (_session == null)
        {
            return;
        }

        // Si cambió el número de corredores (nueva carrera), reconstruir tarjetas
        if (_cardEntries.Count != _session.Runners.Count ||
            (_cardEntries.Count > 0 && !ReferenceEquals(_cardEntries[0].Runner, _session.Runners[0])))
        {
            RebuildCards();
        }

        var selected = _session.GetSelectedRunner();
        bool canSprint = _session.Mode == RaceMode.GrandPrixTactico
                         && _session.IsRunning
                         && selected != null
                         && !selected.Finished
                         && !selected.IsBonked
                         && !selected.IsSprinting
                         && selected.Stamina >= RunHorseSession.SprintMinStamina;
        _sprintBtn.Disabled = !canSprint;
        _sprintBtn.Text = selected != null && selected.IsSprinting
            ? "⚡ ¡SPRINT ACTIVO!"
            : selected != null && selected.IsBonked
                ? "⚠ SIN RESISTENCIA"
                : "⚡ SPRINT (Espacio)";

        foreach (var (r, btn, overlay) in _cardEntries)
        {
            string pattern = HorseCatalog.PatternLabel(r.Profile.Pattern);
            string owner = string.IsNullOrWhiteSpace(r.PlayerOwnerName) ? "" : $" [{r.PlayerOwnerName}]";
            string stateBadge = r.Finished
                ? $"META {r.FinishTimeMs / 1000.0:0.00}s"
                : r.IsBonked
                    ? "FATIGADO"
                    : r.IsSprinting
                        ? "SPRINT"
                        : r.IsDrafting
                            ? "REBUFO"
                            : _session.Mode == RaceMode.GrandPrixTactico
                                ? $"EST {r.Stamina:0}%"
                                : $"{r.Progress * 100.0:0}%";
            btn.Text = $"#{r.Rank} C{r.LaneNumber} {r.DisplayName}{owner}  ·  {pattern}\n    {stateBadge}  ·  {HorseCatalog.PaceLabel(r.Pace)}";
            overlay.Configure(r.IsPlayerSelected, _palette.Selected, _reducedMotion, 3.0f);
        }

        // Clasificación de Copa / Jugadores
        foreach (var child in _standingsBox.GetChildren())
        {
            child.QueueFree();
        }

        var rows = _session.GetStandings().Take(6).ToList();
        _standingsTitle.Text = _session.Players.Count > 0
            ? $"TABLA JUGADORES (Copa {_session.CurrentRaceNumber}/{_session.TotalRacesInFormat})"
            : $"TABLA CABALLOS (Copa {_session.CurrentRaceNumber}/{_session.TotalRacesInFormat})";

        for (int i = 0; i < rows.Count; i++)
        {
            var row = rows[i];
            var lbl = new Label
            {
                Text = $"{i + 1}. {row.Label} — {row.Points} pts ({row.Wins}G)",
                ClipText = true
            };
            lbl.AddThemeFontSizeOverride("font_size", 12);
            lbl.AddThemeColorOverride("font_color", i == 0 ? _palette.Accent : _palette.TextPrimary);
            _standingsBox.AddChild(lbl);
        }

        // Narración en vivo
        if (_lastCommentaryCount != _session.CommentaryLog.Count)
        {
            _lastCommentaryCount = _session.CommentaryLog.Count;
            _commentaryLog.Clear();
            foreach (var entry in _session.CommentaryLog.TakeLast(8))
            {
                _commentaryLog.AppendText($"[b][{entry.PhaseTag}][/b] {entry.Text}\n");
            }
        }
    }
}
