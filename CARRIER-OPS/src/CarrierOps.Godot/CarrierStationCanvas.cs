using System;
using System.Linq;
using CarrierOps.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;
using SimVec2 = CarrierOps.Simulation.Vec2;

namespace CarrierOps.GodotUi;

public enum CarrierStationView
{
    FlightDeck = 0,
    CatccRadar = 1,
    LsoBall = 2,
    CicBattleGroup = 3
}

public partial class CarrierStationCanvas : Control
{
    private CarrierPalette _palette = GameTheme.PriFlyNocturno;
    private CarrierSnapshot? _snapshot;
    private CarrierStationView _view = CarrierStationView.FlightDeck;
    private bool _reducedMotion;
    private double _animTime;

    public CarrierStationView CurrentView { get => _view; set { _view = value; QueueRedraw(); } }
    public bool ReducedMotion { get => _reducedMotion; set { _reducedMotion = value; QueueRedraw(); } }

    public override void _Ready() { MouseFilter = MouseFilterEnum.Ignore; ClipContents = true; }
    public void ApplyPalette(CarrierPalette p) { _palette = p; QueueRedraw(); }
    public void UpdateSnapshot(CarrierSnapshot snap, double dt) { _snapshot = snap; _animTime += dt; QueueRedraw(); }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Sea, filled: true);
        if (_snapshot == null) return;

        switch (_view)
        {
            case CarrierStationView.FlightDeck: DrawFlightDeck(_snapshot); break;
            case CarrierStationView.CatccRadar: DrawCatccRadar(_snapshot); break;
            case CarrierStationView.LsoBall: DrawLsoBall(_snapshot); break;
            case CarrierStationView.CicBattleGroup: DrawCicMap(_snapshot); break;
        }
    }

    private void DrawFlightDeck(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = Size * 0.5f;
        float deckH = Math.Min(Size.Y * 0.82f, 520f);
        float deckW = deckH * 0.36f;

        // Casco del portaaviones (vista cenital)
        GodotVec2[] hull =
        {
            c + new GodotVec2(0, -deckH * 0.5f),
            c + new GodotVec2(deckW * 0.42f, -deckH * 0.25f),
            c + new GodotVec2(deckW * 0.56f, deckH * 0.48f),
            c + new GodotVec2(-deckW * 0.56f, deckH * 0.48f),
            c + new GodotVec2(-deckW * 0.58f, -deckH * 0.08f),
            c + new GodotVec2(-deckW * 0.28f, -deckH * 0.48f)
        };
        DrawColoredPolygon(hull, _palette.Deck);
        DrawPolyline(hull.Append(hull[0]).ToArray(), _palette.Border, 2.5f);

        // Pista oblicua de aterrizaje
        DrawDashedLine(c + new GodotVec2(-deckW * 0.12f, deckH * 0.46f), c + new GodotVec2(-deckW * 0.38f, -deckH * 0.40f), _palette.Warn, 3f, 10f);

        // Cables de frenado (1..4)
        for (int w = 0; w < snap.CarrierSpec.ArrestorWireCount; w++)
        {
            float y = c.Y + deckH * (0.34f - (w * 0.065f));
            DrawLine(new GodotVec2(c.X - deckW * 0.44f, y), new GodotVec2(c.X + deckW * 0.06f, y), _palette.Text, 2f);
            if (font != null) DrawString(font, new GodotVec2(c.X + deckW * 0.08f, y + 4f), $"W{w + 1}", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
        }

        // Isla (superestructura)
        var island = new Rect2(c.X + deckW * 0.26f, c.Y - deckH * 0.08f, deckW * 0.20f, deckH * 0.26f);
        DrawRect(island, _palette.SurfaceAlt, filled: true);
        DrawRect(island, _palette.Accent, filled: false, width: 2f);

        // Catapultas
        for (int i = 0; i < snap.Catapults.Count; i++)
        {
            var cat = snap.Catapults[i];
            float cx = c.X + (i == 0 ? -deckW * 0.12f : i == 1 ? deckW * 0.14f : i == 2 ? -deckW * 0.36f : -deckW * 0.20f);
            float cyTop = i < 2 ? c.Y - deckH * 0.46f : c.Y - deckH * 0.10f;
            float cyBot = cyTop + deckH * 0.26f;
            Color col = !cat.Available ? _palette.Warn : cat.LoadedAircraftId.HasValue ? _palette.Safe : _palette.TextMuted;
            DrawLine(new GodotVec2(cx, cyBot), new GodotVec2(cx, cyTop), col, 4f);
            if (font != null) DrawString(font, new GodotVec2(cx - 14f, cyBot + 14f), $"C{cat.Number}", HorizontalAlignment.Left, -1, 11, col);

            if (cat.LoadedAircraftId.HasValue)
            {
                DrawCircle(new GodotVec2(cx, cyBot - 18f), 8f, _palette.Safe);
            }
        }

        // Aeronaves estacionadas o en frenado
        int parked = 0;
        foreach (var ac in snap.Aircraft.Where(a => a.Status is AircraftStatus.DeckParked or AircraftStatus.ArrestedRollout))
        {
            float py = c.Y + deckH * 0.38f - (parked * 28f);
            float px = ac.Status == AircraftStatus.ArrestedRollout ? c.X - deckW * 0.20f : c.X + deckW * 0.30f;
            DrawCircle(new GodotVec2(px, py), 7f, ac.Status == AircraftStatus.ArrestedRollout ? _palette.Warn : _palette.Accent);
            if (font != null) DrawString(font, new GodotVec2(px + 10f, py + 4f), ac.Callsign, HorizontalAlignment.Left, -1, 10, _palette.Text);
            parked++;
        }

        // Fuego en cubierta
        if (snap.DeckFireActive)
        {
            float pulse = _reducedMotion ? 1f : 0.85f + 0.15f * Mathf.Sin((float)_animTime * 8f);
            DrawCircle(c + new GodotVec2(0, deckH * 0.12f), 26f * pulse, new Color(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, 0.72f));
            if (font != null) DrawString(font, c + new GodotVec2(-45, deckH * 0.14f), "¡FUEGO!", HorizontalAlignment.Left, -1, 14, Colors.White);
        }

        if (font != null)
        {
            DrawString(font, new GodotVec2(14f, 24f), $"CUBIERTA DE VUELO — {snap.CarrierSpec.Name} ({snap.CaseMode})", HorizontalAlignment.Left, -1, 14, _palette.Accent);
            Color wodCol = snap.WindOverDeckKnots >= CarrierSession.MinSafeWodKnots ? _palette.Safe : _palette.Danger;
            DrawString(font, new GodotVec2(14f, 44f), $"WOD: {snap.WindOverDeckKnots:0} kt  ·  Cruzado: {snap.CrosswindKnots:0} kt  ·  Cabeceo: {snap.DeckPitchDeg:+0.0;-0.0} °", HorizontalAlignment.Left, -1, 12, wodCol);
        }
    }

    private void DrawCatccRadar(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = Size * 0.5f;
        float rad = Math.Min(Size.X, Size.Y) * 0.44f;
        float maxNm = 12f;
        for (int i = 1; i <= 4; i++)
            DrawArc(c, rad * (i / 4f), 0f, Mathf.Tau, 48, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.35f), 1.2f);
        DrawLine(c - new GodotVec2(0, rad), c + new GodotVec2(0, rad), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f), 1f);
        DrawLine(c - new GodotVec2(rad, 0), c + new GodotVec2(rad, 0), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f), 1f);
        DrawCircle(c, 5f, _palette.Safe);

        foreach (var ac in snap.Aircraft.Where(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel))
        {
            double dist = Math.Min(maxNm, ac.DistanceNm);
            SimVec2 dir = SimVec2.FromHeadingDeg(ac.BearingDeg);
            GodotVec2 p = c + new GodotVec2((float)dir.X, (float)dir.Y) * (float)((dist / maxNm) * rad);
            Color col = ac.Status == AircraftStatus.BingoFuel ? _palette.Danger : ac.Status == AircraftStatus.FinalApproach ? _palette.Warn : _palette.Safe;
            DrawCircle(p, 5.5f, col);
            if (font != null) DrawString(font, p + new GodotVec2(8, 4), $"{ac.Callsign} {ac.DistanceNm:0.1}NM {ac.FuelMinutes:0.0}m", HorizontalAlignment.Left, -1, 10, col);
        }

        if (font != null) DrawString(font, new GodotVec2(14f, 24f), $"RADAR CATCC / MARSHAL STACK ({snap.CaseMode})", HorizontalAlignment.Left, -1, 14, _palette.Accent);
    }

    private void DrawLsoBall(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = Size * 0.5f;
        var finalAc = snap.Aircraft.FirstOrDefault(a => a.Status == AircraftStatus.FinalApproach);

        // Horizonte basculante por oleaje
        float pitchPx = (float)snap.DeckPitchDeg * 10f;
        DrawLine(new GodotVec2(40, c.Y + pitchPx), new GodotVec2(Size.X - 40, c.Y + pitchPx), _palette.Border, 2f);

        // Espejo IFLOLS (datum verde horizontal + bola móvil)
        float datumW = Math.Min(360f, Size.X * 0.55f);
        DrawLine(new GodotVec2(c.X - datumW * 0.5f, c.Y), new GodotVec2(c.X - 48f, c.Y), _palette.Safe, 8f);
        DrawLine(new GodotVec2(c.X + 48f, c.Y), new GodotVec2(c.X + datumW * 0.5f, c.Y), _palette.Safe, 8f);
        DrawLine(new GodotVec2(c.X, c.Y - 120f), new GodotVec2(c.X, c.Y + 120f), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.45f), 1.5f);

        if (finalAc != null)
        {
            float ballX = c.X + ((float)finalAc.LineupError * 140f);
            float ballY = c.Y - ((float)finalAc.GlideslopeError * 110f);
            Color ballCol = Math.Abs(finalAc.GlideslopeError) > 0.45 ? _palette.Danger : Math.Abs(finalAc.GlideslopeError) > 0.25 ? _palette.Warn : _palette.Safe;
            DrawCircle(new GodotVec2(ballX, ballY), 18f, ballCol);
            if (font != null)
            {
                DrawString(font, new GodotVec2(0, c.Y - 165f), $"LSO — {finalAc.Callsign} ({finalAc.DistanceNm:0.2} MN)", HorizontalAlignment.Center, Size.X, 18, _palette.Accent);
            }
        }
        else if (font != null)
        {
            DrawString(font, new GodotVec2(0, c.Y - 30f), "SIN AERONAVE EN FINAL", HorizontalAlignment.Center, Size.X, 18, _palette.TextMuted);
            DrawString(font, new GodotVec2(0, c.Y + 4f), "Usa RECUPERAR para autorizar aterrizaje.", HorizontalAlignment.Center, Size.X, 13, _palette.TextMuted);
        }

        if (font != null) DrawString(font, new GodotVec2(0, Size.Y - 26f), snap.LastLsoCall, HorizontalAlignment.Center, Size.X, 14, _palette.Warn);
    }

    private void DrawCicMap(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        GodotVec2 c = Size * 0.5f;
        float rad = Math.Min(Size.X, Size.Y) * 0.44f;
        double maxNm = 100.0 + snap.AwacsBonusRangeNm;
        for (int i = 1; i <= 3; i++) DrawArc(c, rad * (i / 3f), 0f, Mathf.Tau, 48, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.35f), 1.2f);
        DrawCircle(c, 7f, _palette.Accent);

        foreach (var t in snap.Threats.Where(x => x.Alive))
        {
            GodotVec2 tp = c + new GodotVec2((float)t.PositionNm.X, (float)t.PositionNm.Y) * (float)(rad / maxNm);
            DrawRect(new Rect2(tp - new GodotVec2(6, 6), new GodotVec2(12, 12)), _palette.Danger, filled: true);
            if (font != null) DrawString(font, tp + new GodotVec2(9, 4), $"{t.Designator} {t.PositionNm.Length:0}NM", HorizontalAlignment.Left, -1, 10, _palette.Danger);
        }

        if (font != null)
        {
            DrawString(font, new GodotVec2(14f, 24f), $"CIC GRUPO DE COMBATE (Alcance radar: {maxNm:0} MN)", HorizontalAlignment.Left, -1, 14, _palette.Accent);
            DrawString(font, new GodotVec2(14f, 44f), snap.SamDefenseReady ? "DEFENSA SAM/CIWS: LISTA" : $"DEFENSA RECARGANDO ({snap.SamCooldownSec:0}s)", HorizontalAlignment.Left, -1, 12, snap.SamDefenseReady ? _palette.Safe : _palette.Warn);
        }
    }
}
