using System;
using Godot;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Popup flotante de solo visualización al >= 200% sobre la tarjeta de caballo bajo el ratón.
/// No modifica el zoom global de la pantalla.
/// </summary>
public partial class CardHoverPopup : PanelContainer
{
    private Label _headerLabel = null!;
    private Label _silkLabel = null!;
    private Label _telemetryLabel = null!;
    private Label _statusLabel = null!;

    private RunnerState? _runner;
    private Rect2 _anchorRect;
    private GamePalette _palette = GameTheme.HipodromoClasico;
    private RaceMode _mode = RaceMode.SorteoJusto;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        TopLevel = true;
        ZIndex = 60;
        CustomMinimumSize = new GodotVec2(500, 0);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None };
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        _headerLabel = CreateLabel(30);
        vbox.AddChild(_headerLabel);

        _silkLabel = CreateLabel(24);
        vbox.AddChild(_silkLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });

        _telemetryLabel = CreateLabel(24);
        vbox.AddChild(_telemetryLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });

        _statusLabel = CreateLabel(22);
        vbox.AddChild(_statusLabel);
    }

    public void ShowForRunner(RunnerState runner, RaceMode mode, Rect2 anchorGlobalRect, GamePalette palette)
    {
        _runner = runner;
        _mode = mode;
        _anchorRect = anchorGlobalRect;
        _palette = palette;

        ApplyColors(runner);
        RefreshContent(runner);
        Visible = true;
        PositionNearAnchor();
    }

    public void HidePopup()
    {
        _runner = null;
        Visible = false;
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        if (_runner != null && Visible)
        {
            ApplyColors(_runner);
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible || _runner == null)
        {
            return;
        }

        RefreshContent(_runner);
    }

    private void ApplyColors(RunnerState runner)
    {
        var silk = new Color(runner.Profile.ColorHex);
        var border = runner.IsPlayerSelected ? _palette.Selected : silk;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.SurfaceElevated, border, 4, 10, 18));

        _headerLabel.AddThemeColorOverride("font_color", silk.Lightened(0.25f));
        _silkLabel.AddThemeColorOverride("font_color", _palette.TextPrimary);
        _telemetryLabel.AddThemeColorOverride("font_color", _palette.TextPrimary);
        _statusLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
    }

    private void RefreshContent(RunnerState r)
    {
        string ownerSuffix = string.IsNullOrWhiteSpace(r.PlayerOwnerName) ? "" : $" · ({r.PlayerOwnerName})";
        _headerLabel.Text = $"#{r.Rank}  {r.DisplayName}{ownerSuffix}";
        _silkLabel.Text =
            $"Carril {r.LaneNumber} · Dorsal {r.Profile.NumberCode}\n" +
            $"Seda: {HorseCatalog.PatternLabel(r.Profile.Pattern)} · Estilo: {HorseCatalog.PaceLabel(r.Pace)}";

        string speedKmh = $"{r.CurrentSpeedMps * 3.6:0.0} km/h";
        string gap = r.Rank == 1 ? "Líder" : $"+{r.BodiesBehindLeader:0.00} cpos";
        _telemetryLabel.Text =
            $"Progreso: {r.Progress * 100.0:0.0}%  ·  Velocidad: {speedKmh}\n" +
            $"Distancia a punta: {gap}\n" +
            $"Resistencia: {r.Stamina:0}%";

        string state = r.Finished
            ? $"FINALIZADO · Tiempo: {r.FinishTimeMs / 1000.0:0.00} s"
            : r.IsBonked
                ? "FATIGADO (BONK) · Penalización activa"
                : r.IsSprinting
                    ? "SPRINT ACTIVO"
                    : r.IsDrafting
                        ? "EN REBUFO (ahorrando energía)"
                        : _mode == RaceMode.SorteoJusto
                            ? "SORTEO JUSTO CSPRNG"
                            : "RITMO CONSTANTE";
        _statusLabel.Text = state;
    }

    private void PositionNearAnchor()
    {
        var vp = GetViewportRect();
        var size = GetCombinedMinimumSize();
        float width = Math.Max(size.X, CustomMinimumSize.X);
        float height = Math.Max(size.Y, 220f);

        float x = _anchorRect.Position.X - width - 16f;
        if (x < 8f)
        {
            x = Math.Min(vp.Size.X - width - 8f, _anchorRect.End.X + 16f);
        }

        float y = Mathf.Clamp(_anchorRect.Position.Y, 8f, Math.Max(8f, vp.Size.Y - height - 8f));
        x = Mathf.Clamp(x, 8f, Math.Max(8f, vp.Size.X - width - 8f));

        GlobalPosition = new GodotVec2(x, y);
        Size = new GodotVec2(width, height);
    }

    private static Label CreateLabel(int fontSize)
    {
        var label = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }
}
