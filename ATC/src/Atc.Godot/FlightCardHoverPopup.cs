using System;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Atc.GodotUi;

/// <summary>
/// Popup flotante de solo visualización al >= 200% de la ficha bajo el ratón.
/// No modifica el zoom global de la pantalla ni el zoom del radar.
/// </summary>
public partial class FlightCardHoverPopup : PanelContainer
{
    private Label _headerLabel = null!;
    private Label _modelLabel = null!;
    private Label _telemetryLabel = null!;
    private Label _opsLabel = null!;

    private Flight? _flight;
    private Rect2 _anchorRect;
    private RadarPalette _palette = RadarTheme.MilitaryP31;

    public override void _Ready()
    {
        Visible = false;
        MouseFilter = MouseFilterEnum.Ignore;
        TopLevel = true;
        ZIndex = 50;
        CustomMinimumSize = new GodotVec2(500, 0);

        var vbox = new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 6);
        AddChild(vbox);

        _headerLabel = CreateLabel(28);
        vbox.AddChild(_headerLabel);

        _modelLabel = CreateLabel(24);
        vbox.AddChild(_modelLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });

        _telemetryLabel = CreateLabel(24);
        vbox.AddChild(_telemetryLabel);

        vbox.AddChild(new HSeparator { MouseFilter = MouseFilterEnum.Ignore });

        _opsLabel = CreateLabel(22);
        vbox.AddChild(_opsLabel);
    }

    public void ShowForFlight(Flight flight, Rect2 anchorGlobalRect, RadarPalette palette)
    {
        _flight = flight;
        _anchorRect = anchorGlobalRect;
        _palette = palette;

        ApplyCardColors(flight);
        RefreshContent(flight);
        Visible = true;
        PositionNearAnchor();
    }

    public void HidePopup()
    {
        _flight = null;
        Visible = false;
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        if (_flight != null && Visible)
        {
            ApplyCardColors(_flight);
        }
    }

    public override void _Process(double delta)
    {
        if (!Visible || _flight == null)
        {
            return;
        }

        if (!_flight.IsActive)
        {
            HidePopup();
            return;
        }

        RefreshContent(_flight);
    }

    private void ApplyCardColors(Flight flight)
    {
        bool isDeparture = flight.Role == FlightRole.Departure;
        bool isArrival = flight.Role == FlightRole.Arrival;

        Color bg;
        Color fg;
        Color border;

        if (isDeparture)
        {
            bg = new Color("#F8FAFC");
            fg = new Color("#0F172A");
            border = flight.InEmergency ? _palette.Critical : new Color("#0284C7");
        }
        else if (isArrival)
        {
            bg = new Color("#1D4ED8");
            fg = new Color("#FFFFFF");
            border = flight.InEmergency ? _palette.Critical : new Color("#60A5FA");
        }
        else
        {
            bg = _palette.SurfaceElevated;
            fg = _palette.TextPrimary;
            border = flight.InEmergency ? _palette.Critical : _palette.Warning;
        }

        int bw = flight.InEmergency ? 4 : 3;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(bg, border, bw, 8, 16));
        _headerLabel.AddThemeColorOverride("font_color", fg);
        _modelLabel.AddThemeColorOverride("font_color", fg);
        _telemetryLabel.AddThemeColorOverride("font_color", fg);
        _opsLabel.AddThemeColorOverride("font_color", fg);
    }

    private void RefreshContent(Flight flight)
    {
        string roleText = flight.State == FlightState.EnTierraListo
            ? "SALIENTE · LISTO"
            : flight.Role switch
            {
                FlightRole.Arrival => "ENTRANTE",
                FlightRole.Departure => "SALIENTE",
                FlightRole.VfrTraffic => "VFR",
                FlightRole.MilitaryTransit => "MILITAR",
                FlightRole.UasIntruder => "UAS",
                _ => "ECO PSR"
            };
        string badge = flight.Transponder.BadgeText ?? roleText;

        _headerLabel.Text = $"{flight.Callsign}  ·  [{badge}]";
        _modelLabel.Text =
            $"{flight.Performance.DisplayModel} ({flight.Performance.TypeCode})\n" +
            $"Estela: {flight.Performance.WakeCategory.ToString().ToUpperInvariant()}  ·  SQWK: {flight.Transponder.Code}";

        string altLine = flight.Transponder.PsrOnly
            ? "ALT: DESCONOCIDA (SIN MODO C)"
            : $"ALT: {flight.AltitudeFeet:0} → {flight.TargetAltitudeFeet:0} ft ({flight.VerticalSpeedFpm:+0;-0;0} fpm)";
        _telemetryLabel.Text =
            $"{altLine}\n" +
            $"HDG: {flight.HeadingDegrees:000}° → {flight.TargetHeadingDegrees:000}°\n" +
            $"VEL: {flight.SpeedKnots:0} kt IAS  (TAS {flight.CurrentTrueAirspeedKnots:0} kt)";

        string fuel = flight.Role == FlightRole.Arrival ? $"  ·  Comb: {flight.FuelMinutesRemaining:0} min" : "";
        string pend = flight.PendingCommand != null
            ? $"\nPendiente: {flight.PendingCommand.GetType().Name} ({flight.PendingCommandDelayRemaining:0.0}s)"
            : "";
        _opsLabel.Text =
            $"RWY: {flight.AssignedRunwayId ?? "---"}  ·  PROC: {flight.AssignedProcedureId ?? "---"}\n" +
            $"Estado: {flight.State}  ·  Modo: {flight.NavMode}{fuel}{pend}";
    }

    private void PositionNearAnchor()
    {
        var vp = GetViewportRect();
        var size = GetCombinedMinimumSize();
        float width = Math.Max(size.X, CustomMinimumSize.X);
        float height = Math.Max(size.Y, 220f);

        // Colocar a la izquierda del panel de fichas para no tapar la ficha bajo el ratón
        float x = _anchorRect.Position.X - width - 16f;
        if (x < 8f)
        {
            x = Math.Min(vp.Size.X - width - 8f, _anchorRect.End.X + 16f);
        }

        float y = _anchorRect.Position.Y;
        y = Math.Clamp(y, 8f, Math.Max(8f, vp.Size.Y - height - 8f));
        x = Math.Clamp(x, 8f, Math.Max(8f, vp.Size.X - width - 8f));

        GlobalPosition = new GodotVec2(x, y);
        Size = new GodotVec2(width, height);
    }

    private static Label CreateLabel(int fontSize)
    {
        var label = new Label
        {
            MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        label.AddThemeFontSizeOverride("font_size", fontSize);
        return label;
    }
}
