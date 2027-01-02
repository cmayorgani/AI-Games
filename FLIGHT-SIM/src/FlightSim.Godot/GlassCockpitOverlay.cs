using System;
using FlightSim.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;
using GodotVec3 = global::Godot.Vector3;

namespace FlightSim.GodotUi;

public sealed partial class GlassCockpitOverlay : Control
{
    private FlightSession? _session;
    private FlightWorld3D? _world;
    private GamePalette _palette = GameTheme.Palettes[0];

    private HBoxContainer _bottomStrip = null!;
    private Button _btnAp = null!;
    private Button _btnHdg = null!;
    private Button _btnAlt = null!;
    private Button _btnAt = null!;
    private Button _btnApp = null!;
    private Button _btnFlaps = null!;
    private Button _btnGear = null!;
    private Button _btnBrk = null!;
    private Button _btnRev = null!;
    private Button _btnCam = null!;
    private Button _btnApt = null!;

    public Action? OnToggleCam { get; set; }
    public Action? OnHudChanged { get; set; }

    public override void _Ready()
    {
        SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        MouseFilter = MouseFilterEnum.Ignore;

        var stripPanel = new PanelContainer
        {
            MouseFilter = MouseFilterEnum.Stop
        };
        stripPanel.SetAnchorsPreset(LayoutPreset.CenterBottom);
        stripPanel.GrowHorizontal = GrowDirection.Both;
        stripPanel.GrowVertical = GrowDirection.Begin;
        stripPanel.OffsetBottom = -8;
        AddChild(stripPanel);

        _bottomStrip = new HBoxContainer();
        _bottomStrip.AddThemeConstantOverride("separation", 4);
        stripPanel.AddChild(_bottomStrip);

        _btnAp = MakeHudBtn("AP", () => { _session?.ToggleAutopilot(); OnHudChanged?.Invoke(); });
        _btnHdg = MakeHudBtn("HDG", () => { _session?.ToggleHeadingHold(); OnHudChanged?.Invoke(); });
        _btnAlt = MakeHudBtn("ALT", () => { _session?.ToggleAltHold(); OnHudChanged?.Invoke(); });
        _btnAt = MakeHudBtn("A/T", () => { _session?.ToggleAutoThrottle(); OnHudChanged?.Invoke(); });
        _btnApp = MakeHudBtn("APP", () => { _session?.ToggleApproachIls(); OnHudChanged?.Invoke(); });
        _btnFlaps = MakeHudBtn("FLAPS", () => { _session?.CycleFlaps(); OnHudChanged?.Invoke(); });
        _btnGear = MakeHudBtn("GEAR", () => { _session?.ToggleGear(); OnHudChanged?.Invoke(); });
        _btnBrk = MakeHudBtn("BRK", () => { _session?.ToggleBrakes(); OnHudChanged?.Invoke(); });
        _btnRev = MakeHudBtn("REV", () => { _session?.ToggleSpoilersOrReverse(); OnHudChanged?.Invoke(); });
        _btnCam = MakeHudBtn("CAM", () => OnToggleCam?.Invoke());
        _btnApt = MakeHudBtn("APT", () => { _session?.CycleActiveAirport(); OnHudChanged?.Invoke(); });

        _bottomStrip.AddChild(_btnAp);
        _bottomStrip.AddChild(_btnHdg);
        _bottomStrip.AddChild(_btnAlt);
        _bottomStrip.AddChild(_btnAt);
        _bottomStrip.AddChild(_btnApp);
        _bottomStrip.AddChild(_btnFlaps);
        _bottomStrip.AddChild(_btnGear);
        _bottomStrip.AddChild(_btnBrk);
        _bottomStrip.AddChild(_btnRev);
        _bottomStrip.AddChild(_btnCam);
        _bottomStrip.AddChild(_btnApt);
    }

    private Button MakeHudBtn(string text, Action onClick)
    {
        var b = new Button
        {
            Text = text,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(50, 30)
        };
        b.AddThemeFontSizeOverride("font_size", 12);
        b.Pressed += onClick;
        return b;
    }

    public void SetState(FlightSession? session, FlightWorld3D? world, GamePalette palette)
    {
        _session = session;
        _world = world;
        _palette = palette;
        Visible = session != null;
        if (session != null)
        {
            UpdateButtons(session);
            QueueRedraw();
        }
    }

    private void UpdateButtons(FlightSession s)
    {
        TintBtn(_btnAp, s.Autopilot.Enabled, _palette.Success);
        TintBtn(_btnHdg, s.Autopilot.HeadingHold && s.Autopilot.Enabled, _palette.HudCyan);
        TintBtn(_btnAlt, s.Autopilot.AltHold && s.Autopilot.Enabled, _palette.HudCyan);
        TintBtn(_btnAt, s.Autopilot.AutoThrottle, _palette.HudCyan);
        TintBtn(_btnApp, s.Autopilot.ApproachIls && s.Autopilot.Enabled, _palette.HudAmber);
        _btnFlaps.Text = $"F:{s.FlapIndex}";
        TintBtn(_btnFlaps, s.FlapIndex > 0, _palette.HudCyan);
        _btnGear.Text = s.GearDown ? "G:DN" : "G:UP";
        TintBtn(_btnGear, !s.GearDown && s.AglFeet < 500, _palette.Danger);
        TintBtn(_btnBrk, s.BrakesActive, _palette.Warning);
        _btnRev.Text = s.OnGround && s.Spec.HasReverseThrust ? "REV" : "SPD";
        TintBtn(_btnRev, s.ReverseThrustActive || s.SpoilersDeployed, _palette.Warning);
        _btnApt.Visible = s.Region.Airports.Count > 1;
    }

    private void TintBtn(Button b, bool active, Color activeColor)
    {
        b.AddThemeColorOverride("font_color", active ? activeColor : _palette.TextPrimary);
    }

    public override void _Draw()
    {
        var s = _session;
        if (s == null) return;

        var font = ThemeDB.FallbackFont;
        GodotVec2 size = Size;
        if (size.X < 200 || size.Y < 200) return;

        DrawHudCenter(font, s, size);
        DrawHeadingTape(font, s, size);
        DrawObjectiveAndRadio(font, s, size);
        DrawPfd(font, s, new Rect2(14, size.Y - 252, 260, 236));
        DrawNdRadar(font, s, new Rect2(size.X - 254, size.Y - 252, 240, 236));

        if (s.IsTacticalMission && _world != null)
        {
            DrawTacticalBrackets(font, s, _world.ActiveCamera, size);
        }

        // Replay status banner when scrubbing last 12 s
        if (s.IsReplaying)
        {
            var badge = new Rect2(size.X * 0.5f - 118, 74, 236, 30);
            DrawRect(badge, new Color(0, 0, 0, 0.78f), true);
            DrawRect(badge, _palette.HudAmber, false, 1.8f);
            float sec = s.ReplayIndex * (float)FlightSession.ReplaySampleIntervalSec;
            float totalSec = Math.Max(0, s.ReplaySampleCount - 1) * (float)FlightSession.ReplaySampleIntervalSec;
            DrawString(font, new GodotVec2(badge.Position.X + 8, badge.Position.Y + 20),
                $"REPLAY 12s · {sec:0.0} / {totalSec:0.0} s (Torre)", HorizontalAlignment.Center, 220, 12, _palette.HudAmber);
        }

        // Big alert banner (STALL / PULL UP / OVERSPEED / GEAR)
        if (!string.IsNullOrEmpty(s.ActiveGpwsCallout))
        {
            Color col = s.IsStalling || s.GpwsPullUp || s.GpwsGearWarn ? _palette.Danger : _palette.Warning;
            var center = new GodotVec2(size.X * 0.5f, size.Y * 0.30f);
            DrawRect(new Rect2(center.X - 110, center.Y - 26, 220, 42), new Color(0, 0, 0, 0.72f), true);
            DrawRect(new Rect2(center.X - 110, center.Y - 26, 220, 42), col, false, 2.5f);
            DrawString(font, new GodotVec2(center.X - 96, center.Y + 4), s.ActiveGpwsCallout, HorizontalAlignment.Center, 192, 22, col);
        }
    }

    private void DrawHudCenter(Font font, FlightSession s, GodotVec2 size)
    {
        var c = new GodotVec2(size.X * 0.5f, size.Y * 0.48f);
        Color hud = s.IsTacticalMission ? _palette.HudGreen : _palette.HudCyan;
        Color softHud = new Color(hud.R, hud.G, hud.B, 0.65f);

        // Fixed aircraft boresight reticle
        DrawLine(c + new GodotVec2(-26, 0), c + new GodotVec2(-8, 0), hud, 2f);
        DrawLine(c + new GodotVec2(8, 0), c + new GodotVec2(26, 0), hud, 2f);
        DrawLine(c + new GodotVec2(-8, 0), c + new GodotVec2(-8, 6), hud, 2f);
        DrawLine(c + new GodotVec2(8, 0), c + new GodotVec2(8, 6), hud, 2f);
        DrawCircle(c, 2.5f, hud);

        // Flight Path Vector (FPV)
        double flightPathPitch = s.AirspeedMs > 10.0 ? Math.Atan2(s.Velocity.Y, Math.Max(5.0, Math.Sqrt(s.Velocity.X * s.Velocity.X + s.Velocity.Z * s.Velocity.Z))) * FlightUnits.RadToDeg : 0.0;
        float fpvY = (float)(-(flightPathPitch - s.Attitude.PitchDeg) * 5.0);
        float fpvX = (float)(Math.Clamp(s.SideslipDeg, -14, 14) * 3.5);
        var fpv = c + new GodotVec2(fpvX, Math.Clamp(fpvY, -110f, 110f));
        DrawArc(fpv, 7f, 0, MathF.Tau, 18, hud, 1.8f);
        DrawLine(fpv + new GodotVec2(-14, 0), fpv + new GodotVec2(-7, 0), hud, 1.8f);
        DrawLine(fpv + new GodotVec2(7, 0), fpv + new GodotVec2(14, 0), hud, 1.8f);
        DrawLine(fpv + new GodotVec2(0, -12), fpv + new GodotVec2(0, -7), hud, 1.8f);

        // Pitch ladder (rotated by roll)
        float rollRad = (float)(s.Attitude.RollDeg * FlightUnits.DegToRad);
        float cosR = MathF.Cos(-rollRad);
        float sinR = MathF.Sin(-rollRad);
        float pitchPx = (float)(s.Attitude.PitchDeg * 5.0);

        for (int deg = -30; deg <= 30; deg += 10)
        {
            if (deg == 0) continue;
            float dy = pitchPx - deg * 5.0f;
            if (MathF.Abs(dy) > 130f) continue;
            GodotVec2 a1 = RotateOffset(new GodotVec2(-54, dy), cosR, sinR) + c;
            GodotVec2 a2 = RotateOffset(new GodotVec2(-20, dy), cosR, sinR) + c;
            GodotVec2 b1 = RotateOffset(new GodotVec2(20, dy), cosR, sinR) + c;
            GodotVec2 b2 = RotateOffset(new GodotVec2(54, dy), cosR, sinR) + c;
            DrawLine(a1, a2, softHud, 1.5f);
            DrawLine(b1, b2, softHud, 1.5f);
            DrawString(font, b2 + new GodotVec2(4, 4), $"{deg}", HorizontalAlignment.Left, -1, 11, softHud);
        }

        // Compact numeric airspeed / altitude readouts beside HUD ladder
        DrawString(font, c + new GodotVec2(-170, 5), $"{s.AirspeedKt:0} KT", HorizontalAlignment.Right, 80, 15, hud);
        DrawString(font, c + new GodotVec2(92, 5), $"{s.AltitudeFeet:0} FT", HorizontalAlignment.Left, 95, 15, hud);
        if (s.IsTacticalMission)
        {
            DrawString(font, c + new GodotVec2(-170, 26), $"M {s.Mach:0.00}  {s.GLoad:0.0}G", HorizontalAlignment.Right, 110, 12, hud);
        }
    }

    private void DrawHeadingTape(Font font, FlightSession s, GodotVec2 size)
    {
        float cx = size.X * 0.5f;
        float topY = 14f;
        float w = 320f;
        DrawRect(new Rect2(cx - w * 0.5f, topY, w, 28), new Color(0, 0, 0, 0.52f), true);
        DrawRect(new Rect2(cx - w * 0.5f, topY, w, 28), _palette.Border, false, 1f);

        double hdg = s.Attitude.HeadingDeg;
        int startDeg = ((int)hdg - 35) / 5 * 5;
        for (int d = startDeg; d <= startDeg + 75; d += 5)
        {
            double diff = FlightUnits.WrapAngle180(d - hdg);
            if (Math.Abs(diff) > 34) continue;
            float x = cx + (float)(diff * 4.5);
            bool major = d % 10 == 0;
            DrawLine(new GodotVec2(x, topY + 20), new GodotVec2(x, topY + (major ? 27 : 24)), _palette.HudCyan, 1.2f);
            if (major)
            {
                int norm = ((d % 360) + 360) % 360;
                DrawString(font, new GodotVec2(x - 16, topY + 16), $"{norm:000}", HorizontalAlignment.Center, 32, 11, _palette.TextPrimary);
            }
        }
        DrawString(font, new GodotVec2(cx - 24, topY + 46), $"HDG {hdg:000}°", HorizontalAlignment.Center, 48, 12, _palette.HudAmber);
    }

    private void DrawObjectiveAndRadio(Font font, FlightSession s, GodotVec2 size)
    {
        // Top-left mission / lesson objective box
        var objRect = new Rect2(14, 14, 340, 54);
        DrawRect(objRect, new Color(0, 0, 0, 0.58f), true);
        DrawRect(objRect, s.ObjectiveComplete ? _palette.Success : _palette.Border, false, 1.2f);
        string title = s.ActiveLesson?.Title ?? s.ActiveChallenge?.Title ?? $"{s.Spec.ShortName} · {s.Region.Name}";
        DrawString(font, new GodotVec2(22, 32), title, HorizontalAlignment.Left, 324, 13, _palette.Accent);
        DrawString(font, new GodotVec2(22, 54), s.ObjectiveStatus, HorizontalAlignment.Left, 324, 11, s.ObjectiveComplete ? _palette.Success : _palette.TextPrimary);

        // Top-right ATC radio & weather banner
        var radioRect = new Rect2(size.X - 354, 14, 340, 54);
        DrawRect(radioRect, new Color(0, 0, 0, 0.58f), true);
        DrawRect(radioRect, _palette.Border, false, 1.2f);
        string wind = $"VIENTO {s.WindFromDeg:000}°/{s.WindSpeedKt:0}kt · {s.Weather} · {s.Time}";
        DrawString(font, new GodotVec2(size.X - 346, 32), wind, HorizontalAlignment.Left, 324, 11, _palette.HudAmber);
        string atcLine = string.IsNullOrEmpty(s.Atc.LastMessage) ? $"ATC {s.Atc.Frequency}: En espera" : s.Atc.LastMessage;
        DrawString(font, new GodotVec2(size.X - 346, 54), atcLine, HorizontalAlignment.Left, 324, 11, _palette.TextPrimary);
    }

    private void DrawPfd(Font font, FlightSession s, Rect2 rect)
    {
        DrawRect(rect, new Color(0.03f, 0.05f, 0.10f, 0.88f), true);
        DrawRect(rect, _palette.Border, false, 1.6f);

        // Artificial horizon window
        var ah = new Rect2(rect.Position.X + 46, rect.Position.Y + 22, 166, 138);
        DrawRect(ah, _palette.PfdSky, true);
        var ahCenter = ah.Position + ah.Size * 0.5f;
        float pitchOffset = Math.Clamp((float)s.Attitude.PitchDeg * 2.2f, -64f, 64f);
        float rollRad = (float)(s.Attitude.RollDeg * FlightUnits.DegToRad);
        float cosR = MathF.Cos(-rollRad);
        float sinR = MathF.Sin(-rollRad);
        GodotVec2 gL = RotateOffset(new GodotVec2(-120, pitchOffset), cosR, sinR) + ahCenter;
        GodotVec2 gR = RotateOffset(new GodotVec2(120, pitchOffset), cosR, sinR) + ahCenter;
        GodotVec2 gDown = RotateOffset(new GodotVec2(0, 120), cosR, sinR);
        // Ground polygon clipped cleanly by clamping inside ah rect
        var poly = new[] { ClampToRect(gL, ah), ClampToRect(gR, ah), ClampToRect(gR + gDown, ah), ClampToRect(gL + gDown, ah) };
        DrawColoredPolygon(poly, _palette.PfdGround);
        DrawLine(ClampToRect(gL, ah), ClampToRect(gR, ah), Colors.White, 2f);
        // Fixed yellow attitude bars
        DrawLine(ahCenter + new GodotVec2(-26, 0), ahCenter + new GodotVec2(-8, 0), _palette.HudAmber, 2.5f);
        DrawLine(ahCenter + new GodotVec2(8, 0), ahCenter + new GodotVec2(26, 0), _palette.HudAmber, 2.5f);
        DrawCircle(ahCenter, 2.5f, _palette.HudAmber);
        DrawRect(ah, _palette.Border, false, 1.2f);

        // ILS Localizer (bottom of AH) & Glideslope (right of AH) diamonds
        if (s.Nav.LocalizerValid)
        {
            float locX = ahCenter.X + (float)Math.Clamp(s.Nav.LocalizerDots * 24.0, -60, 60);
            float locY = ah.End.Y - 8f;
            DrawLine(new GodotVec2(ahCenter.X - 60, locY), new GodotVec2(ahCenter.X + 60, locY), new Color(1, 1, 1, 0.35f), 1f);
            DrawDiamond(new GodotVec2(locX, locY), 5f, new Color("#E879F9"));
        }
        if (s.Nav.GlideslopeValid)
        {
            float gsX = ah.End.X - 8f;
            float gsY = ahCenter.Y + (float)Math.Clamp(-s.Nav.GlideslopeDots * 20.0, -52, 52);
            DrawLine(new GodotVec2(gsX, ahCenter.Y - 52), new GodotVec2(gsX, ahCenter.Y + 52), new Color(1, 1, 1, 0.35f), 1f);
            DrawDiamond(new GodotVec2(gsX, gsY), 5f, new Color("#E879F9"));
        }

        // Left IAS tape
        DrawRect(new Rect2(rect.Position.X + 4, rect.Position.Y + 22, 39, 138), new Color(0, 0, 0, 0.6f), true);
        Color iasCol = s.IsStalling || s.IsOverspeed ? _palette.Danger : _palette.HudGreen;
        DrawString(font, new GodotVec2(rect.Position.X + 5, rect.Position.Y + 86), $"{s.AirspeedKt:0}", HorizontalAlignment.Center, 37, 13, iasCol);
        DrawString(font, new GodotVec2(rect.Position.X + 5, rect.Position.Y + 102), "KT", HorizontalAlignment.Center, 37, 9, _palette.TextMuted);
        DrawString(font, new GodotVec2(rect.Position.X + 5, rect.Position.Y + 150), $"S:{s.Spec.StallSpeedKt:0}", HorizontalAlignment.Center, 37, 9, _palette.Danger);

        // Right ALT + AGL + VSI
        DrawRect(new Rect2(rect.End.X - 45, rect.Position.Y + 22, 41, 138), new Color(0, 0, 0, 0.6f), true);
        DrawString(font, new GodotVec2(rect.End.X - 44, rect.Position.Y + 78), $"{s.AltitudeFeet:0}", HorizontalAlignment.Center, 39, 11, _palette.HudCyan);
        DrawString(font, new GodotVec2(rect.End.X - 44, rect.Position.Y + 94), "FT", HorizontalAlignment.Center, 39, 9, _palette.TextMuted);
        DrawString(font, new GodotVec2(rect.End.X - 44, rect.Position.Y + 118), $"AGL", HorizontalAlignment.Center, 39, 8, _palette.TextMuted);
        DrawString(font, new GodotVec2(rect.End.X - 44, rect.Position.Y + 132), $"{s.AglFeet:0}", HorizontalAlignment.Center, 39, 10, _palette.HudAmber);
        DrawString(font, new GodotVec2(rect.End.X - 44, rect.Position.Y + 152), $"{s.VerticalSpeedFpm:+0;-0;0}", HorizontalAlignment.Center, 39, 9, _palette.HudGreen);

        // PFD header & bottom status strip
        string apTag = s.Autopilot.Enabled ? (s.Autopilot.ApproachIls ? "AP:ILS" : "AP:ON") : "MANUAL";
        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.Position.Y + 16), $"PFD · {apTag} · PAPI {s.Nav.PapiWhiteCount}W/{4 - s.Nav.PapiWhiteCount}R", HorizontalAlignment.Left, 240, 11, _palette.Accent);
        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.Position.Y + 182), $"THR {s.Throttle * 100:0}%{(s.AfterburnerActive ? " AB" : "")}  RPM {s.EngineRpm * 100:0}%", HorizontalAlignment.Left, 240, 11, s.EngineFailed ? _palette.Danger : _palette.HudGreen);
        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.Position.Y + 202), $"FLAP {s.FlapIndex}/{s.Spec.FlapDetents}  TREN {(s.GearDown ? "ABJ" : "ARR")}  TRM {s.ElevatorTrim * 100:+0;-0;0}", HorizontalAlignment.Left, 240, 11, _palette.TextPrimary);
        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.Position.Y + 222), $"ILS {s.Nav.ActiveAirportIcao} {s.Nav.ActiveRunwayId} · DME {s.Nav.DmeNm:0.1} nm · {s.Nav.GlideAngleDeg:0.0}°", HorizontalAlignment.Left, 240, 10, _palette.HudCyan);
    }

    private void DrawNdRadar(Font font, FlightSession s, Rect2 rect)
    {
        DrawRect(rect, new Color(0.03f, 0.05f, 0.10f, 0.88f), true);
        DrawRect(rect, _palette.Border, false, 1.6f);

        var center = new GodotVec2(rect.Position.X + rect.Size.X * 0.5f, rect.Position.Y + 122f);
        float radius = 84f;
        float rangeM = s.IsTacticalMission ? 8500f : 6800f;
        float scale = radius / rangeM;

        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.Position.Y + 16), s.IsTacticalMission ? $"RADAR A/A · {s.TargetsIntercepted}/{s.TacticalTargets.Count}" : $"ND · {s.Region.Name}", HorizontalAlignment.Left, 220, 11, _palette.Accent);

        // Range rings
        DrawArc(center, radius, 0, MathF.Tau, 32, new Color(0.3f, 0.6f, 0.8f, 0.35f), 1f);
        DrawArc(center, radius * 0.5f, 0, MathF.Tau, 24, new Color(0.3f, 0.6f, 0.8f, 0.25f), 1f);

        double hdgRad = s.Attitude.HeadingDeg * FlightUnits.DegToRad;
        float cosH = (float)Math.Cos(hdgRad);
        float sinH = (float)Math.Sin(hdgRad);

        // Helper: project world XZ delta into heading-up ND coords
        GodotVec2 Project(double wx, double wz)
        {
            float dx = (float)(wx - s.Position.X);
            float dz = (float)(wz - s.Position.Z);
            // Forward vector is (sinH, -cosH), Right vector is (cosH, sinH)
            float right = dx * cosH + dz * sinH;
            float fwd = dx * sinH - dz * cosH;
            var pt = new GodotVec2(right * scale, -fwd * scale);
            if (pt.Length() > radius - 4f) pt = pt.Normalized() * (radius - 4f);
            return center + pt;
        }

        // Airports & runways
        foreach (var ap in s.Region.Airports)
        {
            var rwy = ap.Runway;
            var p1 = Project(rwy.ThresholdStart.X, rwy.ThresholdStart.Z);
            var p2 = Project(rwy.ThresholdEnd.X, rwy.ThresholdEnd.Z);
            Color rCol = ap.Icao == s.ActiveAirport.Icao ? _palette.HudCyan : _palette.TextMuted;
            DrawLine(p1, p2, rCol, 3f);
            DrawString(font, p1 + new GodotVec2(4, 0), ap.Icao, HorizontalAlignment.Left, -1, 10, rCol);
        }

        // Multi-waypoint IFR route line & diamonds (magenta)
        var magenta = new Color("#E879F9");
        var routeCol = new Color(0.91f, 0.47f, 0.98f, 0.72f);
        if (s.FlightPlanWaypoints.Count > 1)
        {
            for (int i = 0; i < s.FlightPlanWaypoints.Count - 1; i++)
            {
                var pA = Project(s.FlightPlanWaypoints[i].Position.X, s.FlightPlanWaypoints[i].Position.Z);
                var pB = Project(s.FlightPlanWaypoints[i + 1].Position.X, s.FlightPlanWaypoints[i + 1].Position.Z);
                DrawLine(pA, pB, routeCol, 1.8f);
            }
            for (int i = 0; i < s.FlightPlanWaypoints.Count; i++)
            {
                var wp = s.FlightPlanWaypoints[i];
                var wpPt = Project(wp.Position.X, wp.Position.Z);
                bool active = i == s.ActiveWaypointIndex;
                DrawDiamond(wpPt, active ? 5.5f : 3.5f, active ? magenta : routeCol);
                if (active)
                {
                    DrawLine(center, wpPt, new Color(magenta.R, magenta.G, magenta.B, 0.65f), 1.4f);
                    DrawString(font, wpPt + new GodotVec2(6, -3), wp.Name, HorizontalAlignment.Left, -1, 9, magenta);
                }
            }
        }
        else if (s.CurrentWaypointIndex < s.FlightPlan.Count)
        {
            var wp = s.FlightPlan[s.CurrentWaypointIndex];
            var wpPt = Project(wp.Position.X, wp.Position.Z);
            DrawLine(center, wpPt, new Color(0.9f, 0.4f, 0.9f, 0.55f), 1.4f);
            DrawDiamond(wpPt, 4.5f, magenta);
        }

        // Ambient AI air traffic (cyan diamonds)
        foreach (var tr in s.AmbientTraffic)
        {
            var trPt = Project(tr.Position.X, tr.Position.Z);
            DrawDiamond(trPt, 4.0f, _palette.HudCyan);
        }

        // Tactical radar contacts
        if (s.IsTacticalMission)
        {
            foreach (var t in s.TacticalTargets)
            {
                if (t.Intercepted) continue;
                var tp = Project(t.Position.X, t.Position.Z);
                Color tc = t.InLockCone ? _palette.Danger : _palette.Warning;
                DrawRect(new Rect2(tp.X - 4, tp.Y - 4, 8, 8), tc, true);
                DrawString(font, tp + new GodotVec2(6, 4), $"{t.RangeNm:0.1}", HorizontalAlignment.Left, -1, 9, tc);
            }
        }

        // Ownship triangle
        DrawColoredPolygon(new[]
        {
            center + new GodotVec2(0, -7),
            center + new GodotVec2(-5, 6),
            center + new GodotVec2(5, 6)
        }, _palette.HudGreen);

        DrawString(font, new GodotVec2(rect.Position.X + 10, rect.End.Y - 12), $"GS {s.GroundSpeedKt:0} kt · WPT {s.Nav.ActiveWaypointName} ({s.Nav.WaypointDistNm:0.1} nm)", HorizontalAlignment.Left, 220, 10, _palette.TextPrimary);
    }

    private void DrawTacticalBrackets(Font font, FlightSession s, Camera3D cam, GodotVec2 size)
    {
        foreach (var t in s.TacticalTargets)
        {
            if (t.Intercepted) continue;
            var worldPos = new GodotVec3((float)t.Position.X, (float)t.Position.Y, (float)t.Position.Z);
            if (cam.IsPositionBehind(worldPos)) continue;
            GodotVec2 screenPos = cam.UnprojectPosition(worldPos);
            // Map SubViewport coordinates onto overlay (same rect when stretched)
            if (screenPos.X < 0 || screenPos.X > size.X || screenPos.Y < 0 || screenPos.Y > size.Y) continue;

            Color col = t.InLockCone ? _palette.Danger : _palette.HudAmber;
            float r = t.InLockCone ? 20f : 15f;
            DrawRect(new Rect2(screenPos.X - r, screenPos.Y - r, r * 2, r * 2), col, false, 2f);
            DrawString(font, screenPos + new GodotVec2(-36, -r - 6), $"{t.Callsign} {t.RangeNm:0.1}nm", HorizontalAlignment.Center, 90, 11, col);
        }
    }

    private void DrawDiamond(GodotVec2 center, float r, Color col)
    {
        DrawColoredPolygon(new[]
        {
            center + new GodotVec2(0, -r),
            center + new GodotVec2(r, 0),
            center + new GodotVec2(0, r),
            center + new GodotVec2(-r, 0)
        }, col);
    }

    private static GodotVec2 RotateOffset(GodotVec2 p, float cos, float sin) =>
        new(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);

    private static GodotVec2 ClampToRect(GodotVec2 p, Rect2 r) =>
        new(Math.Clamp(p.X, r.Position.X, r.End.X), Math.Clamp(p.Y, r.Position.Y, r.End.Y));
}
