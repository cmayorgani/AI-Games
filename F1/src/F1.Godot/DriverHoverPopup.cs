using System;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Popup flotante >= 200% al pasar el ratón sobre una fila de la torre de tiempos.
/// No intercepta ratón ni foco ni altera el zoom global de pantalla.
/// </summary>
public partial class DriverHoverPopup : PanelContainer
{
    private Label _headerLabel = null!;
    private Label _teamLabel = null!;
    private Label _telemetryLabel = null!;
    private Label _tiresLabel = null!;

    private CarState? _car;
    private Rect2 _anchorRect;
    private F1Palette _palette = GameTheme.BroadcastTv;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        TopLevel = true;
        ZIndex = 60;
        CustomMinimumSize = new GodotVec2(480, 0);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None };
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        _headerLabel = CreateLabel(28);
        vbox.AddChild(_headerLabel);

        _teamLabel = CreateLabel(22);
        vbox.AddChild(_teamLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None });

        _telemetryLabel = CreateLabel(22);
        vbox.AddChild(_telemetryLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore, FocusMode = FocusModeEnum.None });

        _tiresLabel = CreateLabel(22);
        vbox.AddChild(_tiresLabel);
    }

    public void ShowForCar(CarState car, Rect2 anchorGlobalRect, F1Palette palette)
    {
        _car = car;
        _anchorRect = anchorGlobalRect;
        _palette = palette;
        ApplyCardColors(car);
        RefreshContent(car);
        Visible = true;
        PositionNearAnchor();
    }

    public void HidePopup()
    {
        _car = null;
        Visible = false;
    }

    public void ApplyPalette(F1Palette palette)
    {
        _palette = palette;
        if (_car != null && Visible)
        {
            ApplyCardColors(_car);
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible || _car == null)
        {
            return;
        }
        RefreshContent(_car);
    }

    private void ApplyCardColors(CarState car)
    {
        var accent = car.HasFastestLap ? _palette.PurpleFastest : GameTheme.ParseHex(car.PrimaryHex, _palette.PrimaryAccent);
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.SurfaceElevated, accent, 4, 8, 16));
        _headerLabel.AddThemeColorOverride("font_color", _palette.TextPrimary);
        _teamLabel.AddThemeColorOverride("font_color", accent.Lightened(0.28f));
        _telemetryLabel.AddThemeColorOverride("font_color", _palette.TextPrimary);
        _tiresLabel.AddThemeColorOverride("font_color", _palette.TextPrimary);
    }

    private void RefreshContent(CarState car)
    {
        string gap = car.PositionOrder == 1 ? "LÍDER" : $"+{car.GapToLeaderSec:0.000}s";
        string playerTag = car.IsPlayer ? "  [TÚ]" : "";
        _headerLabel.Text = $"P{car.PositionOrder}  ·  {car.Code}  #{car.Number}{playerTag}";
        _teamLabel.Text = $"{car.DriverName}  —  {car.TeamName}";

        string drs = car.DrsActive ? "DRS ACTIVO" : (car.DrsAvailable ? "DRS LISTO" : "DRS OFF");
        string pit = car.InPitLane ? " · EN PIT LANE" : (car.PitRequested ? " · BOX" : "");
        _telemetryLabel.Text =
            $"GAP: {gap}   ·   INT: +{car.IntervalSec:0.000}s\n" +
            $"VEL: {car.SpeedKmh:0} km/h  ·  M{car.Gear}  ·  {drs}{pit}\n" +
            $"Mejor V.: {F1Session.FormatLapTime(car.BestLapTime)}  ·  V{car.Lap}";

        var spec = TireCatalog.Get(car.Compound);
        _tiresLabel.Text =
            $"Neumático: {spec.DisplayName}  ·  Paradas: {car.PitStops}\n" +
            $"Vida: FL {car.FL.LifePercent:0}%  FR {car.FR.LifePercent:0}%  RL {car.RL.LifePercent:0}%  RR {car.RR.LifePercent:0}%\n" +
            $"ERS: {car.ErsCharge:0}% ({car.ErsMode})  ·  Comb: {car.FuelKg:0.0} kg";
    }

    private void PositionNearAnchor()
    {
        var vp = GetViewportRect();
        var minSize = GetCombinedMinimumSize();
        float width = Math.Max(minSize.X, CustomMinimumSize.X);
        float height = Math.Max(minSize.Y, 240f);

        // Colocar a la derecha de la torre de tiempos (lado izquierdo) sin tapar la fila
        float x = _anchorRect.End.X + 14f;
        if (x + width > vp.Size.X - 8f)
        {
            x = Math.Max(8f, _anchorRect.Position.X - width - 14f);
        }

        float y = Math.Clamp(_anchorRect.Position.Y, 8f, Math.Max(8f, vp.Size.Y - height - 8f));
        GlobalPosition = new GodotVec2(x, y);
        Size = new GodotVec2(width, height);
    }

    private static Label CreateLabel(int fontSize)
    {
        var lbl = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        lbl.AddThemeFontSizeOverride("font_size", fontSize);
        return lbl;
    }
}
