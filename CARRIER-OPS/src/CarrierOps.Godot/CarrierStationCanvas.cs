using System;
using System.Collections.Generic;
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
    private double _trailTimer;

    // Historical radar trails (aircraft id -> recent (bearing, distNm))
    private readonly Dictionary<int, Queue<(double Brg, double Dist)>> _radarTrails = new();
    private readonly Dictionary<int, Queue<SimVec2>> _threatTrails = new();
    private readonly List<(int AircraftId, GodotVec2 Pos, float Radius)> _hitTargets = new();
    private readonly List<(int CatNumber, Rect2 HitRect, bool Loaded)> _catHitTargets = new();
    private readonly Dictionary<int, GodotVec2> _aircraftVisualPos = new();
    private readonly CarrierShipRenderer _shipRenderer = new();
    private int _selectedAircraftId = -1;
    private int _hoveredCatapult = -1;
    private double _lastFrameDt = 0.016;

    public event Action<int>? AircraftClicked;
    public event Action<int>? CatapultClicked;

    // High-contrast naval crew shirt colors (US Navy / NATO)
    private static readonly Color CrewYellow = new("#FACC15"); // Directors / Catapult officers
    private static readonly Color CrewRed = new("#EF4444");    // Ordnance / Crash & fire
    private static readonly Color CrewBlue = new("#3B82F6");   // Plane handlers / chocks
    private static readonly Color CrewGreen = new("#22C55E");  // Catapult & arresting gear
    private static readonly Color CrewBrown = new("#A16207");  // Plane captains
    private static readonly Color CrewWhite = new("#F8FAFC");  // Safety / LSO / QA

    public CarrierStationView CurrentView { get => _view; set { _view = value; QueueRedraw(); } }
    public bool ReducedMotion { get => _reducedMotion; set { _reducedMotion = value; QueueRedraw(); } }
    public int SelectedAircraftId { get => _selectedAircraftId; set { _selectedAircraftId = value; QueueRedraw(); } }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
    }

    public override void _ExitTree()
    {
        _shipRenderer.Dispose();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseMotion mm)
        {
            int hov = -1;
            foreach (var (catNum, rect, _) in _catHitTargets)
            {
                if (rect.HasPoint(mm.Position)) { hov = catNum; break; }
            }
            if (hov != _hoveredCatapult)
            {
                _hoveredCatapult = hov;
                QueueRedraw();
            }
            return;
        }
        if (@event is not InputEventMouseButton mb || !mb.Pressed || mb.ButtonIndex != MouseButton.Left) return;
        GodotVec2 click = mb.Position;

        // Check catapult hit-targets first (loaded catapult click launches, empty stages)
        foreach (var (catNum, rect, _) in _catHitTargets)
        {
            if (rect.HasPoint(click))
            {
                CatapultClicked?.Invoke(catNum);
                QueueRedraw();
                AcceptEvent();
                return;
            }
        }

        int bestId = -1;
        float bestDist = float.MaxValue;
        foreach (var (aid, pos, rad) in _hitTargets)
        {
            float d = click.DistanceTo(pos);
            if (d <= rad && d < bestDist)
            {
                bestDist = d;
                bestId = aid;
            }
        }
        if (bestId > 0)
        {
            _selectedAircraftId = bestId;
            AircraftClicked?.Invoke(bestId);
            QueueRedraw();
            AcceptEvent();
        }
    }

    public void ApplyPalette(CarrierPalette p) { _palette = p; QueueRedraw(); }

    public void ResetTrails()
    {
        _radarTrails.Clear();
        _threatTrails.Clear();
        _aircraftVisualPos.Clear();
        _hoveredCatapult = -1;
    }

    public void UpdateSnapshot(CarrierSnapshot snap, double dt)
    {
        _snapshot = snap;
        _lastFrameDt = Math.Clamp(dt, 0.0, 0.1);
        if (!_reducedMotion) _animTime += Math.Min(dt, 0.1);
        _trailTimer += Math.Min(dt, 0.1);
        if (_trailTimer >= 0.45)
        {
            _trailTimer = 0.0;
            foreach (var ac in snap.Aircraft)
            {
                if (ac.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel)
                {
                    if (!_radarTrails.TryGetValue(ac.Id, out var q)) _radarTrails[ac.Id] = q = new Queue<(double, double)>();
                    q.Enqueue((ac.BearingDeg, ac.DistanceNm));
                    while (q.Count > 10) q.Dequeue();
                }
                else
                {
                    _radarTrails.Remove(ac.Id);
                }
            }
            foreach (var t in snap.Threats)
            {
                if (t.Alive)
                {
                    if (!_threatTrails.TryGetValue(t.Id, out var q)) _threatTrails[t.Id] = q = new Queue<SimVec2>();
                    q.Enqueue(t.PositionNm);
                    while (q.Count > 10) q.Dequeue();
                }
                else
                {
                    _threatTrails.Remove(t.Id);
                }
            }
        }
        QueueRedraw();
    }

    public override void _Draw()
    {
        _hitTargets.Clear();
        _catHitTargets.Clear();
        if (_snapshot == null)
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Sea, filled: true);
            return;
        }

        Color seaCol = GetAmbientSeaColor(_snapshot);
        DrawRect(new Rect2(GodotVec2.Zero, Size), seaCol, filled: true);

        switch (_view)
        {
            case CarrierStationView.FlightDeck: DrawFlightDeck(_snapshot, seaCol); break;
            case CarrierStationView.CatccRadar: DrawCatccRadar(_snapshot); break;
            case CarrierStationView.LsoBall: DrawLsoBall(_snapshot); break;
            case CarrierStationView.CicBattleGroup: DrawCicMap(_snapshot); break;
        }
    }

    private Color GetAmbientSeaColor(CarrierSnapshot snap)
    {
        if (_palette.Id == CarrierPaletteId.AltoContraste) return _palette.Sea;
        bool night = snap.Extras?.Weather.Night ?? false;
        int seaState = snap.Extras?.Weather.SeaState ?? 2;
        Color baseSea = _palette.Sea;
        if (night) baseSea = baseSea.Darkened(0.32f);
        if (seaState >= 5) baseSea = baseSea.Lerp(new Color("#1C2F3E"), 0.25f);
        return baseSea;
    }

    private void DrawBadge(Font? font, GodotVec2 pos, string text, Color fg, int size = 12, HorizontalAlignment align = HorizontalAlignment.Left)
    {
        if (font == null || string.IsNullOrEmpty(text)) return;
        GodotVec2 ts = font.GetStringSize(text, align, -1, size);
        float x = align == HorizontalAlignment.Center ? pos.X - ts.X * 0.5f : align == HorizontalAlignment.Right ? pos.X - ts.X : pos.X;
        var rect = new Rect2(x - 5f, pos.Y - ts.Y + 2f, ts.X + 10f, ts.Y + 4f);
        DrawRect(rect, new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.80f), filled: true);
        DrawRect(rect, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.45f), filled: false, width: 1f);
        DrawString(font, new GodotVec2(x, pos.Y), text, HorizontalAlignment.Left, -1, size, fg);
    }

    // -------------------------------------------------------------------------
    // VISTA 1: CUBIERTA DE VUELO (FLIGHT DECK)
    // -------------------------------------------------------------------------
    private void DrawFlightDeck(CarrierSnapshot snap, Color seaCol)
    {
        Font? font = ThemeDB.FallbackFont;
        var extras = snap.Extras;
        int seaState = extras?.Weather.SeaState ?? 2;
        bool isNight = extras?.Weather.Night ?? false;
        float pitch = (float)snap.DeckPitchDeg;
        float roll = (float)(extras?.DeckRollDeg ?? 0.0);
        float speedKt = (float)snap.ShipSpeedKnots;

        // 1. Océano texturizado y animado con crestas y reflejos
        _shipRenderer.DrawOcean(this, Size, _palette, isNight, seaState, speedKt, _animTime, _reducedMotion);

        GodotVec2 c = Size * 0.5f + new GodotVec2(roll * 1.4f, pitch * 1.2f);
        float deckH = Math.Clamp(Size.Y * 0.84f, 340f, 590f);
        var metrics = CarrierShipRenderer.ComputeHullMetrics(snap.CarrierSpec.Id, snap.CarrierSpec.System, c, deckH);
        float deckW = metrics.DeckW;
        bool isStovl = metrics.IsStovl;
        bool isStobar = metrics.IsStobar;

        // 2. Estela en V de proa (Kelvin), turbulencia lateral y doble estela de hélices en popa
        _shipRenderer.DrawCarrierWake(this, metrics, Size, speedKt, _animTime, _reducedMotion, _palette, isNight);

        // 3. Casco 2.5D con sombra, francobordo, obra muerta, sponsons, CIWS, elevadores y cubierta antideslizante
        _shipRenderer.DrawCarrierHullAndDeck(this, metrics, snap.CarrierSpec.Id, _palette, isNight, _animTime, _reducedMotion, font);

        // 4. Marcas reales de cubierta angulada o pads STOVL
        GodotVec2 angleStart = c + new GodotVec2(deckW * 0.04f, deckH * 0.46f);
        GodotVec2 angleEnd = c + new GodotVec2(-deckW * 0.40f, -deckH * 0.40f);
        if (!isStovl)
        {
            GodotVec2 dir = (angleEnd - angleStart).Normalized();
            GodotVec2 perp = new(-dir.Y, dir.X);
            float halfLane = deckW * 0.20f;
            DrawLine(angleStart - perp * halfLane, angleEnd - perp * halfLane, Colors.White, 2.5f);
            DrawLine(angleStart + perp * halfLane, angleEnd + perp * halfLane, _palette.Warn, 2.5f);
            // Línea roja de peligro (foul line) en el flanco de estribor
            DrawDashedLine(angleStart + perp * (halfLane + 6f), angleEnd + perp * (halfLane + 6f), _palette.Danger, 2.2f, 9f);
            // Chevrons y eje central discontinuo
            DrawDashedLine(angleStart, angleEnd, Colors.White, 2.8f, 12f);
            // Líneas de umbral en popa
            for (int t = -2; t <= 2; t++)
            {
                if (t == 0) continue;
                GodotVec2 bp = angleStart + perp * (t * halfLane * 0.34f);
                DrawLine(bp, bp + dir * 20f, Colors.White, 3.2f);
            }
        }
        else
        {
            // Zonas de aterrizaje vertical STOVL (pads iluminados)
            for (int p = 0; p < 3; p++)
            {
                GodotVec2 pad = c + new GodotVec2(-deckW * 0.16f, deckH * (0.30f - p * 0.22f));
                DrawArc(pad, deckW * 0.115f, 0f, Mathf.Tau, 24, _palette.Warn, 2.6f);
                DrawArc(pad, deckW * 0.085f, 0f, Mathf.Tau, 20, new Color(1f, 1f, 1f, 0.45f), 1.2f);
                if (font != null) DrawString(font, pad + new GodotVec2(-6f, 4f), $"H{p + 1}", HorizontalAlignment.Left, -1, 10, _palette.Warn);
            }
        }

        // 5. Número de casco pintado en proa
        _shipRenderer.DrawHullNumber(this, metrics, _palette, font);

        // 6. Cables de frenado (1..4) con placas de anclaje y poleas tensoras
        var rolloutAc = snap.Aircraft.FirstOrDefault(a => a.Status == AircraftStatus.ArrestedRollout);
        int activeCaughtWire = rolloutAc != null
            ? (rolloutAc.CaughtWire ?? (extras?.LastWireCaught ?? 0))
            : (extras != null && extras.LastWireAgeSec < 1.2 ? extras.LastWireCaught : 0);
        GodotVec2 rolloutTailPos = GodotVec2.Zero;
        if (rolloutAc != null)
        {
            float rt = 1f - Math.Clamp((float)(rolloutAc.DeckTimerSec / 5.0), 0f, 1f);
            GodotVec2 rolloutTarget = (c + new GodotVec2(-deckW * 0.06f, deckH * 0.34f))
                .Lerp(c + new GodotVec2(-deckW * 0.25f, -deckH * 0.05f), rt);
            rolloutTailPos = SmoothVisualPos(rolloutAc.Id, rolloutTarget) + new GodotVec2(4f, 18f);
        }

        for (int w = 0; w < snap.CarrierSpec.ArrestorWireCount; w++)
        {
            float y = c.Y + deckH * (0.36f - (w * 0.058f));
            GodotVec2 wl = new(c.X - deckW * 0.42f, y);
            GodotVec2 wr = new(c.X + deckW * 0.10f, y);
            if (activeCaughtWire == w + 1 && rolloutAc != null)
            {
                // Draw stretched V-arresting wire pulled behind the aircraft tailhook
                DrawLine(wl + new GodotVec2(0, 2f), rolloutTailPos + new GodotVec2(0, 2f), new Color(0f, 0f, 0f, 0.50f), 3.0f);
                DrawLine(wr + new GodotVec2(0, 2f), rolloutTailPos + new GodotVec2(0, 2f), new Color(0f, 0f, 0f, 0.50f), 3.0f);
                DrawLine(wl, rolloutTailPos, _palette.Warn, 2.8f);
                DrawLine(wr, rolloutTailPos, _palette.Warn, 2.8f);
                DrawLine(wl, rolloutTailPos, Colors.White, 1.0f);
                DrawLine(wr, rolloutTailPos, Colors.White, 1.0f);
                DrawCircle(rolloutTailPos, 3.8f, _palette.Warn);
                if (font != null)
                    DrawString(font, wr + new GodotVec2(7f, 4f), $"C{w + 1}!", HorizontalAlignment.Left, -1, 10, _palette.Warn);
            }
            else
            {
                _shipRenderer.DrawArrestingWireDetail(this, wl, wr, w, _palette, font);
            }
            DrawCrewDot(wl + new GodotVec2(-12f, 3f), CrewGreen);
            DrawCrewDot(wr + new GodotVec2(24f, -3f), CrewGreen);
        }

        // 7. Plataforma LSO y caja IFLOLS en la banda de babor
        GodotVec2 lsoPos = c + new GodotVec2(-deckW * 0.54f, deckH * 0.30f);
        DrawRect(new Rect2(lsoPos - new GodotVec2(8f, 12f), new GodotVec2(22f, 30f)), new Color(0f, 0f, 0f, 0.38f), filled: true);
        DrawRect(new Rect2(lsoPos - new GodotVec2(10f, 14f), new GodotVec2(18f, 28f)), _palette.SurfaceAlt, filled: true);
        DrawRect(new Rect2(lsoPos - new GodotVec2(10f, 14f), new GodotVec2(18f, 28f)), _palette.Safe, filled: false, width: 1.5f);
        DrawCrewDot(lsoPos + new GodotVec2(-2f, -4f), CrewWhite);
        DrawCrewDot(lsoPos + new GodotVec2(-2f, 5f), CrewWhite);

        // 8. Luces perimetrales codificadas por color (azul/verde/ámbar/rojo)
        _shipRenderer.DrawDeckPerimeterLights(this, metrics, isNight, _animTime, _reducedMotion);

        // 9. Catapultas / posiciones de despegue + JBD + vapor animado
        for (int i = 0; i < snap.Catapults.Count; i++)
        {
            var cat = snap.Catapults[i];
            float cx = i switch
            {
                0 => c.X - deckW * 0.08f,
                1 => c.X + deckW * 0.16f,
                2 => c.X - deckW * 0.36f,
                _ => c.X - deckW * 0.21f
            };
            float cyTop = i < 2 ? c.Y - deckH * 0.45f : c.Y - deckH * 0.13f;
            float cyBot = cyTop + deckH * 0.26f;
            Color col = !cat.Available ? _palette.Warn : cat.LoadedAircraftId.HasValue ? _palette.Safe : _palette.Border;
            bool justLaunched = extras != null && extras.LastLaunchCatapult == cat.Number && extras.LastLaunchAgeSec < 3.5;

            _shipRenderer.DrawCatapultAndJbd(this, cx, cyTop, cyBot, isStovl || isStobar,
                cat.LoadedAircraftId.HasValue, cat.Available, justLaunched, _palette);

            // Hit-target clickable & hover highlight for C1..C4
            var catHit = new Rect2(cx - 22f, cyTop - 8f, 44f, (cyBot - cyTop) + 28f);
            _catHitTargets.Add((cat.Number, catHit, cat.LoadedAircraftId.HasValue));
            bool isHov = _hoveredCatapult == cat.Number;
            if (isHov || (cat.Available && !cat.LoadedAircraftId.HasValue && _selectedAircraftId > 0))
            {
                Color hlCol = isHov ? _palette.Accent : new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, 0.42f);
                DrawRect(catHit, new Color(hlCol.R, hlCol.G, hlCol.B, isHov ? 0.18f : 0.06f), filled: true);
                DrawRect(catHit, hlCol, filled: false, width: isHov ? 2.2f : 1.2f);
            }

            // Vapor / pulso EMALS
            if (justLaunched && !_reducedMotion)
            {
                float progress = (float)(extras!.LastLaunchAgeSec / 3.5);
                for (int s = 0; s < 9; s++)
                {
                    float sy = Mathf.Lerp(cyBot, cyTop - 16f, (s / 8f));
                    float driftX = (float)snap.CrosswindKnots * 0.6f * progress;
                    float rad = 6f + progress * 16f + (s % 3) * 3f;
                    Color steamCol = snap.CarrierSpec.System == LaunchSystem.EmalsCatobar
                        ? new Color(0.35f, 0.85f, 1.0f, (1f - progress) * 0.55f)
                        : new Color(0.95f, 0.97f, 1.0f, (1f - progress) * 0.58f);
                    DrawCircle(new GodotVec2(cx + driftX + Mathf.Sin(s * 2.1f) * 5f, sy), rad, steamCol);
                }
            }
            else if (snap.CarrierSpec.System is LaunchSystem.SteamCatobar or LaunchSystem.SteamCatobarFrench && !_reducedMotion && cat.LoadedAircraftId.HasValue)
            {
                float wisp = (float)(_animTime * 2.4 + i) % 1f;
                DrawCircle(new GodotVec2(cx + (float)snap.CrosswindKnots * 0.25f * wisp, Mathf.Lerp(cyBot - 10f, cyTop, wisp)),
                    5f + wisp * 6f, new Color(1f, 1f, 1f, (1f - wisp) * 0.28f));
            }

            // Personal amarillo (shooter) y verde (hookup) cerca de cada catapulta
            float sway = _reducedMotion ? 0f : Mathf.Sin((float)_animTime * 2.2f + i * 1.3f) * 2.2f;
            DrawCrewDot(new GodotVec2(cx + 14f, cyBot - 14f + sway), CrewYellow);
            DrawCrewDot(new GodotVec2(cx - 14f, cyBot - 8f - sway), CrewGreen);

            string catLbl = isStovl || isStobar ? $"R{cat.Number}" : $"C{cat.Number}";
            if (font != null)
            {
                string cd = !cat.Available ? $" {cat.ReloadRemainingSec:0}s" : "";
                DrawString(font, new GodotVec2(cx - 12f, cyBot + 19f), catLbl + cd, HorizontalAlignment.Left, -1, 10, col);
            }

            // Aeronave cargada en catapulta (con postquemador animado durante lanzamiento)
            if (cat.LoadedAircraftId.HasValue)
            {
                var loaded = snap.Aircraft.FirstOrDefault(a => a.Id == cat.LoadedAircraftId.Value);
                if (loaded != null)
                {
                    float launchOffset = justLaunched ? -(float)(extras!.LastLaunchAgeSec * 140.0) : 0f;
                    GodotVec2 targetAp = new(cx, cyBot - 22f + launchOffset);
                    GodotVec2 ap = justLaunched ? targetAp : SmoothVisualPos(loaded.Id, targetAp);
                    _hitTargets.Add((loaded.Id, ap, 26f));
                    _shipRenderer.DrawAircraft25D(this, ap, loaded.Role, 0f, 1.05f, _palette.Safe,
                        loaded.Id == _selectedAircraftId, justLaunched, isNight, _animTime, _reducedMotion, _palette);
                    DrawCrewDot(ap + new GodotVec2(14f, 10f), CrewBrown);
                    if (font != null)
                    {
                        string st = loaded.Id == _selectedAircraftId ? $" · {CarrierSession.StatusLabelEs(loaded.Status, loaded.Emergency)}" : "";
                        DrawBadge(font, ap + new GodotVec2(18f, 4f), loaded.Callsign + st, _palette.Safe, 9);
                    }
                }
            }
        }

        // 10. Aeronaves estacionadas / en frenado + personal azul y café
        int parkedIdx = 0;
        foreach (var ac in snap.Aircraft.Where(a => a.Status is AircraftStatus.DeckParked or AircraftStatus.ArrestedRollout))
        {
            bool rollout = ac.Status == AircraftStatus.ArrestedRollout;
            GodotVec2 targetPos;
            float angle;
            if (rollout)
            {
                float t = 1f - Math.Clamp((float)(ac.DeckTimerSec / 5.0), 0f, 1f);
                targetPos = (c + new GodotVec2(-deckW * 0.06f, deckH * 0.34f)).Lerp(c + new GodotVec2(-deckW * 0.25f, -deckH * 0.05f), t);
                angle = -0.22f;
            }
            else
            {
                float sideX = parkedIdx % 2 == 0 ? deckW * 0.31f : deckW * 0.22f;
                float py = c.Y + deckH * 0.38f - (parkedIdx * 36f);
                targetPos = new GodotVec2(c.X + sideX, Math.Max(c.Y - deckH * 0.08f, py));
                angle = -0.5f;
            }
            GodotVec2 pos = SmoothVisualPos(ac.Id, targetPos);
            bool servicing = !rollout && ac.TurnaroundSec > 0.0;
            Color fillCol = rollout ? _palette.Warn : (ac.Emergency != EmergencyKind.None ? _palette.Danger : _palette.Accent);
            _hitTargets.Add((ac.Id, pos, 24f));
            _shipRenderer.DrawAircraft25D(this, pos, ac.Role, angle, 0.94f, fillCol,
                ac.Id == _selectedAircraftId, isLaunching: false, isNight, _animTime, _reducedMotion, _palette);
            DrawCrewDot(pos + new GodotVec2(-15f, 8f), CrewBlue);
            DrawCrewDot(pos + new GodotVec2(15f, 6f), CrewBrown);
            if (servicing)
            {
                float pulse = _reducedMotion ? 1f : 0.7f + 0.3f * Mathf.Sin((float)_animTime * 6f);
                GodotVec2 sDot = pos + new GodotVec2(-14f, -12f);
                DrawCircle(sDot, 6.2f * pulse, new Color(0.85f, 0.25f, 0.95f, 0.40f));
                DrawCircle(sDot, 3.8f, new Color("#E879F9"));
            }
            if (font != null)
            {
                string tag = rollout ? $"{ac.Callsign} [Frenando]"
                    : servicing ? $"{ac.Callsign} [SERV {ac.TurnaroundSec:0}s]"
                    : ac.Id == _selectedAircraftId ? $"{ac.Callsign} [{CarrierSession.StatusLabelEs(ac.Status, ac.Emergency)}]"
                    : ac.Callsign;
                DrawBadge(font, pos + new GodotVec2(16f, 2f), tag, rollout ? _palette.Warn : servicing ? new Color("#E879F9") : _palette.Text, 9);
            }
            parkedIdx++;
        }

        // 11. Isla(s) multi-nivel con sombra sobre cubierta, puente iluminado y radares giratorios
        _shipRenderer.DrawIslands(this, metrics, snap.CarrierSpec.Id, _palette, isNight, _animTime, _reducedMotion, (float)snap.CrosswindKnots);

        // 12. Fuego en cubierta + humo a sotavento + equipo rojo de bomberos
        if (snap.DeckFireActive)
        {
            GodotVec2 fp = c + new GodotVec2(-deckW * 0.04f, deckH * 0.14f);
            float pulse = _reducedMotion ? 1f : 0.85f + 0.18f * Mathf.Sin((float)_animTime * 11f);
            for (int k = 0; k < 5; k++)
            {
                float drift = (k + 1) * 14f;
                SimVec2 windDir = SimVec2.FromHeadingDeg(snap.AmbientWindDeg + 180.0 - snap.ShipHeadingDeg);
                GodotVec2 sp = fp + new GodotVec2((float)windDir.X, (float)windDir.Y) * drift;
                DrawCircle(sp, 14f + k * 5f, new Color(0.12f, 0.12f, 0.14f, 0.45f - k * 0.07f));
            }
            DrawCircle(fp, 28f * pulse, new Color(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, 0.72f));
            DrawCircle(fp, 17f * pulse, new Color(1f, 0.65f, 0.05f, 0.88f));
            DrawCircle(fp, 8f * pulse, new Color(1f, 0.98f, 0.65f, 0.95f));
            DrawCrewDot(fp + new GodotVec2(-34f, 8f), CrewRed);
            DrawCrewDot(fp + new GodotVec2(-28f, -20f), CrewRed);
            DrawCrewDot(fp + new GodotVec2(32f, 12f), CrewRed);
            if (font != null) DrawBadge(font, fp + new GodotVec2(0, 4f), "¡FUEGO! (BOMBEROS)", Colors.White, 12, HorizontalAlignment.Center);
        }

        // 13. Rosa de viento y leyenda compacta de personal de cubierta
        DrawWindRose(new GodotVec2(Size.X - 78f, 88f), 42f, snap.ShipHeadingDeg, snap.AmbientWindDeg, snap.AmbientWindKnots, font);
        DrawCrewLegend(new GodotVec2(14f, Size.Y - 30f), font);

        // 14. Encabezado HUD
        if (font != null)
        {
            string dayTag = isNight ? "NOCHE" : "DÍA";
            DrawBadge(font, new GodotVec2(14f, 24f),
                $"CUBIERTA — {snap.CarrierSpec.Name} ({snap.CaseMode}) · {FormatHour(extras?.ClockHours ?? 8.0)} {dayTag}",
                _palette.Accent, 13);
            Color wodCol = snap.WindOverDeckKnots >= CarrierSession.MinSafeWodKnots ? _palette.Safe : _palette.Danger;
            DrawBadge(font, new GodotVec2(14f, 48f),
                $"WOD {snap.WindOverDeckKnots:0} kt · Cruzado {snap.CrosswindKnots:+0;-0;0} kt · Cabeceo {pitch:+0.0;-0.0;0.0}° · Bal {roll:+0.0;-0.0;0.0}° · Mar {seaState}",
                wodCol, 11);
        }
    }

    private void DrawCrewDot(GodotVec2 pos, Color shirt)
    {
        DrawCircle(pos, 4.4f, Colors.Black);
        DrawCircle(pos, 3.3f, shirt);
    }

    private void DrawCrewLegend(GodotVec2 pos, Font? font)
    {
        if (font == null) return;
        var items = new (string lbl, Color col)[]
        {
            ("Director", CrewYellow), ("Arm/Fuego", CrewRed), ("Tractor", CrewBlue),
            ("Cat/Cable", CrewGreen), ("Capitán", CrewBrown), ("Seg/LSO", CrewWhite)
        };
        float x = pos.X;
        DrawRect(new Rect2(x - 6f, pos.Y - 14f, 445f, 22f), new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.78f), filled: true);
        foreach (var (lbl, col) in items)
        {
            DrawCircle(new GodotVec2(x + 4f, pos.Y - 3f), 4f, col);
            DrawString(font, new GodotVec2(x + 11f, pos.Y + 1f), lbl, HorizontalAlignment.Left, -1, 9, _palette.Text);
            x += 72f;
        }
    }

    private void DrawWindRose(GodotVec2 center, float rad, double shipHdg, double windDeg, double windKt, Font? font)
    {
        DrawCircle(center, rad, new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.78f));
        DrawArc(center, rad, 0f, Mathf.Tau, 32, _palette.Border, 1.5f);
        // Proa arriba
        DrawLine(center + new GodotVec2(0, rad * 0.55f), center + new GodotVec2(0, -rad * 0.75f), _palette.TextMuted, 1.5f);
        // Vector viento relativo a la proa
        double relWind = SimVec2.NormalizeDeg(windDeg - shipHdg);
        SimVec2 dir = SimVec2.FromHeadingDeg(relWind);
        GodotVec2 tip = center + new GodotVec2((float)dir.X, (float)dir.Y) * (rad * 0.76f);
        DrawLine(center, tip, _palette.Safe, 3f);
        DrawCircle(tip, 4f, _palette.Safe);
        if (font != null)
        {
            DrawString(font, center + new GodotVec2(-18f, rad + 14f), $"V {windKt:0}kt", HorizontalAlignment.Left, -1, 10, _palette.Safe);
            DrawString(font, center + new GodotVec2(-11f, -rad - 4f), $"{shipHdg:000}°", HorizontalAlignment.Left, -1, 10, _palette.Accent);
        }
    }

    // -------------------------------------------------------------------------
    // VISTA 2: RADAR CATCC / MARSHAL STACK
    // -------------------------------------------------------------------------
    private void DrawCatccRadar(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        var extras = snap.Extras;
        GodotVec2 c = Size * 0.5f;
        float rad = Math.Min(Size.X, Size.Y) * 0.43f;
        float maxNm = 12f;

        // Fondo circular PPI oscuro con bisel metálico
        DrawCircle(c, rad + 10f, _palette.SurfaceAlt);
        DrawCircle(c, rad, _palette.Bg);
        DrawArc(c, rad + 2f, 0f, Mathf.Tau, 72, _palette.Accent, 2.5f);

        // Anillos de distancia 3/6/9/12 MN
        for (int i = 1; i <= 4; i++)
        {
            float rr = rad * (i / 4f);
            DrawArc(c, rr, 0f, Mathf.Tau, 64, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.34f), 1.2f);
            if (font != null) DrawString(font, c + new GodotVec2(4f, -rr + 13f), $"{i * 3} MN", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
        }

        // Graduaciones de rumbo 000..350
        for (int deg = 0; deg < 360; deg += 10)
        {
            SimVec2 d = SimVec2.FromHeadingDeg(deg);
            float inner = deg % 30 == 0 ? rad - 10f : rad - 5f;
            DrawLine(c + new GodotVec2((float)d.X, (float)d.Y) * inner, c + new GodotVec2((float)d.X, (float)d.Y) * rad,
                new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, deg % 30 == 0 ? 0.65f : 0.3f), 1.2f);
            if (font != null && deg % 30 == 0)
            {
                GodotVec2 lp = c + new GodotVec2((float)d.X, (float)d.Y) * (rad + 18f);
                DrawString(font, lp + new GodotVec2(-11f, 4f), $"{deg:000}", HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
            }
        }
        DrawLine(c - new GodotVec2(0, rad), c + new GodotVec2(0, rad), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.22f), 1f);
        DrawLine(c - new GodotVec2(rad, 0), c + new GodotVec2(rad, 0), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.22f), 1f);

        // Cono de aproximación final (popa del portaaviones)
        double appBrg = SimVec2.NormalizeDeg(snap.ShipHeadingDeg + 172.0);
        DrawRadarWedge(c, rad * 0.45f, appBrg - 8.0, appBrg + 8.0, new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, 0.14f));
        // Anillo Marshal Stack (holding)
        DrawArc(c, rad * (5.2f / maxNm), 0f, Mathf.Tau, 48, new Color(_palette.Warn.R, _palette.Warn.G, _palette.Warn.B, 0.24f), 2.5f);

        // Barrido giratorio del radar PPI
        if (!_reducedMotion)
        {
            double sweepDeg = (_animTime * 48.0) % 360.0;
            for (int k = 0; k < 12; k++)
            {
                double a0 = sweepDeg - k * 3.0;
                DrawRadarWedge(c, rad, a0 - 3.0, a0, new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, (12 - k) * 0.015f));
            }
            SimVec2 sd = SimVec2.FromHeadingDeg(sweepDeg);
            DrawLine(c, c + new GodotVec2((float)sd.X, (float)sd.Y) * rad, _palette.Safe, 2.2f);
        }

        // Portaaviones y vector de rumbo en el centro
        SimVec2 hDir = SimVec2.FromHeadingDeg(snap.ShipHeadingDeg);
        DrawLine(c, c + new GodotVec2((float)hDir.X, (float)hDir.Y) * 26f, _palette.Accent, 2.5f);
        DrawCircle(c, 5.5f, _palette.Accent);

        // Aeronaves con trazas, iconos por rol y bloques de datos
        foreach (var ac in snap.Aircraft.Where(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel))
        {
            Color col = ac.Emergency != EmergencyKind.None || ac.Status == AircraftStatus.BingoFuel
                ? _palette.Danger
                : ac.Status == AircraftStatus.FinalApproach ? _palette.Warn : _palette.Safe;

            // Trazas históricas
            if (_radarTrails.TryGetValue(ac.Id, out var q))
            {
                int idx = 0;
                int count = q.Count;
                foreach (var (brg, dst) in q)
                {
                    float frac = (idx + 1f) / Math.Max(1, count);
                    SimVec2 td = SimVec2.FromHeadingDeg(brg);
                    GodotVec2 tp = c + new GodotVec2((float)td.X, (float)td.Y) * (float)((Math.Min(maxNm, dst) / maxNm) * rad);
                    DrawCircle(tp, 2.5f, new Color(col.R, col.G, col.B, frac * 0.45f));
                    idx++;
                }
            }

            double dist = Math.Min(maxNm, ac.DistanceNm);
            SimVec2 dir = SimVec2.FromHeadingDeg(ac.BearingDeg);
            GodotVec2 p = c + new GodotVec2((float)dir.X, (float)dir.Y) * (float)((dist / maxNm) * rad);

            // Anillo parpadeante para emergencias / bingo
            if ((ac.Emergency != EmergencyKind.None || ac.Status == AircraftStatus.BingoFuel) && !_reducedMotion)
            {
                float rPulse = 10f + 5f * Mathf.Sin((float)_animTime * 8f);
                DrawArc(p, rPulse, 0f, Mathf.Tau, 18, _palette.Danger, 2f);
            }

            _hitTargets.Add((ac.Id, p, 22f));
            DrawRadarSymbol(p, ac.Role, col, ac.Id == _selectedAircraftId);
            if (font != null)
            {
                string stEs = CarrierSession.StatusLabelEs(ac.Status, ac.Emergency);
                string txt = $"{ac.Callsign} [{stEs}] {ac.AltitudeFeet / 1000.0:0.0}k {ac.FuelMinutes:0}m";
                DrawString(font, p + new GodotVec2(10f, 4f), txt, HorizontalAlignment.Left, -1, 10, col);
            }
        }

        // Panel lateral de estado CASE I/II/III y clima
        if (font != null)
        {
            DrawBadge(font, new GodotVec2(14f, 24f), $"RADAR CATCC — MARSHAL STACK ({snap.CaseMode})", _palette.Accent, 13);
            bool mismatch = extras != null && snap.CaseMode < extras.RequiredCase;
            Color reqCol = mismatch ? _palette.Danger : _palette.Safe;
            string reqTxt = extras == null ? "" : $"Requerido por clima: {extras.RequiredCase}" + (mismatch ? " [¡CAMBIAR CASO!]" : " [OK]");
            DrawBadge(font, new GodotVec2(14f, 48f), reqTxt, reqCol, 11);

            int inMarshal = snap.Aircraft.Count(a => a.Status == AircraftStatus.MarshalStack);
            int inFinal = snap.Aircraft.Count(a => a.Status == AircraftStatus.FinalApproach);
            int inBingo = snap.Aircraft.Count(a => a.Status == AircraftStatus.BingoFuel);
            DrawBadge(font, new GodotVec2(14f, Size.Y - 48f),
                $"Stack: {inMarshal} · Final: {inFinal} · Bingo: {inBingo} · Vis: {extras?.Weather.VisibilityNm:0.#}MN · Techo: {extras?.Weather.CeilingFeet:0}ft",
                _palette.Text, 11);
            if (extras?.CurrentCycle != null)
            {
                var cyc = extras.CurrentCycle;
                DrawBadge(font, new GodotVec2(14f, Size.Y - 24f),
                    $"Ciclo #{cyc.Index + 1}: {(cyc.Type == CycleType.Launch ? "LANZAMIENTO" : "RECUPERACIÓN")} · Charlie {FormatHour(cyc.CharlieHour)}",
                    _palette.Warn, 11);
            }
        }
    }

    private void DrawRadarSymbol(GodotVec2 p, AircraftRole role, Color col, bool selected)
    {
        if (selected) DrawArc(p, 11f, 0f, Mathf.Tau, 16, _palette.Warn, 1.8f);
        switch (role)
        {
            case AircraftRole.Awacs:
                DrawArc(p, 6f, 0f, Mathf.Tau, 16, col, 2f);
                DrawCircle(p, 2.2f, col);
                break;
            case AircraftRole.Tanker:
                DrawRect(new Rect2(p - new GodotVec2(5f, 5f), new GodotVec2(10f, 10f)), col, filled: false, width: 2f);
                break;
            case AircraftRole.AswHelo:
            case AircraftRole.UtilityHelo:
                DrawLine(p - new GodotVec2(6f, 0), p + new GodotVec2(6f, 0), col, 2f);
                DrawLine(p - new GodotVec2(0, 6f), p + new GodotVec2(0, 6f), col, 2f);
                break;
            default:
                GodotVec2[] tri = { p + new GodotVec2(0, -6.5f), p + new GodotVec2(6f, 5f), p + new GodotVec2(-6f, 5f) };
                DrawColoredPolygon(tri, col);
                break;
        }
    }

    private void DrawRadarWedge(GodotVec2 center, float radius, double startDeg, double endDeg, Color col)
    {
        var pts = new List<GodotVec2> { center };
        int steps = 10;
        for (int i = 0; i <= steps; i++)
        {
            double deg = startDeg + ((endDeg - startDeg) * (i / (double)steps));
            SimVec2 d = SimVec2.FromHeadingDeg(deg);
            pts.Add(center + new GodotVec2((float)d.X, (float)d.Y) * radius);
        }
        DrawColoredPolygon(pts.ToArray(), col);
    }

    // -------------------------------------------------------------------------
    // VISTA 3: LSO — LA BOLA (IFLOLS FRESNEL LENS)
    // -------------------------------------------------------------------------
    private void DrawLsoBall(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        var extras = snap.Extras;
        bool isNight = extras?.Weather.Night ?? false;
        double visNm = extras?.Weather.VisibilityNm ?? 10.0;
        int seaState = extras?.Weather.SeaState ?? 2;
        float pitchPx = (float)snap.DeckPitchDeg * 14f;
        float rollRad = (float)((extras?.DeckRollDeg ?? 0.0) * (Math.PI / 180.0)) * 0.65f;

        GodotVec2 c = Size * 0.5f;
        float horY = c.Y + 26f + pitchPx;

        // Cielo y océano día/noche
        Color skyTop = _palette.Id == CarrierPaletteId.AltoContraste ? Colors.Black : (isNight ? new Color("#02060D") : new Color("#0F2C4C"));
        Color skyBot = _palette.Id == CarrierPaletteId.AltoContraste ? new Color("#0A0A0A") : (isNight ? new Color("#0A1628") : new Color("#295A82"));
        DrawRect(new Rect2(0, 0, Size.X, horY), skyTop, filled: true);
        DrawRect(new Rect2(0, horY - 40f, Size.X, 42f), skyBot, filled: true);
        DrawRect(new Rect2(0, horY, Size.X, Size.Y - horY), GetAmbientSeaColor(snap), filled: true);
        DrawLine(new GodotVec2(0, horY), new GodotVec2(Size.X, horY), _palette.Border, 2f);

        // Cubierta de popa, transom con numeral, isla, estela y luces de borde (silueta naval 2.5D)
        float deckW = Math.Min(420f, Size.X * 0.52f);
        _shipRenderer.DrawLsoCarrierStern(this, snap, c, horY, deckW, rollRad, _palette, isNight, _animTime, _reducedMotion, font);

        // Caja del espejo óptico IFLOLS (horizontal verde datum + bola + luces wave-off)
        float boxW = Math.Min(420f, Size.X * 0.58f);
        float boxH = 220f;
        var lensRect = new Rect2(c.X - boxW * 0.5f, c.Y - boxH * 0.5f - 10f, boxW, boxH);
        DrawRect(lensRect, new Color(0f, 0f, 0f, 0.72f), filled: true);
        DrawRect(lensRect, _palette.Border, filled: false, width: 2.2f);

        float datumY = lensRect.GetCenter().Y;
        float gap = 58f;
        // Barras horizontales de referencia verde (datum lights)
        for (int side = -1; side <= 1; side += 2)
        {
            float x0 = c.X + side * gap;
            float x1 = c.X + side * (boxW * 0.44f);
            DrawLine(new GodotVec2(x0, datumY), new GodotVec2(x1, datumY), new Color("#00FF66"), 11f);
            // Columnas verticales de luces WAVE-OFF rojas
            bool waveOffFlash = snap.RecoveryDeckBlocked && (_reducedMotion || Mathf.Sin((float)_animTime * 10f) > 0f);
            Color woCol = waveOffFlash ? new Color("#FF2222") : new Color("#3A1010");
            for (int row = -2; row <= 2; row++)
            {
                if (row == 0) continue;
                DrawCircle(new GodotVec2(c.X + side * (gap - 18f), datumY + row * 28f), 7f, woCol);
            }
        }
        // Línea central vertical (centerline)
        DrawDashedLine(new GodotVec2(c.X, lensRect.Position.Y + 12f), new GodotVec2(c.X, lensRect.End.Y - 12f),
            new Color(1f, 1f, 1f, 0.55f), 2f, 8f);

        var finalAc = snap.Aircraft.FirstOrDefault(a => a.Status == AircraftStatus.FinalApproach);
        if (finalAc != null)
        {
            var typeSpec = CarrierCatalog.GetAircraftType(finalAc.Role);
            float gs = (float)finalAc.GlideslopeError;
            float lu = (float)finalAc.LineupError;
            float ballX = c.X + Math.Clamp(lu, -1f, 1f) * (boxW * 0.34f);
            float ballY = datumY - Math.Clamp(gs, -1f, 1f) * (boxH * 0.38f);

            // Color Fresnel real: verde (en senda), ámbar (desviación moderada), rojo (muy bajo/peligro)
            Color ballCol = gs < -0.45f || Math.Abs(gs) > 0.62f ? new Color("#FF2A2A")
                : Math.Abs(gs) > 0.25f ? new Color("#FFCC00")
                : new Color("#00FF66");
            DrawCircle(new GodotVec2(ballX, ballY), 28f, new Color(ballCol.R, ballCol.G, ballCol.B, 0.28f));
            DrawCircle(new GodotVec2(ballX, ballY), 19f, ballCol);
            DrawCircle(new GodotVec2(ballX - 5f, ballY - 5f), 6f, Colors.White);

            // Directional correction arrow toward optimal center / 3-wire
            GodotVec2 optCenter = new(c.X, datumY - 0.14f * (boxH * 0.38f));
            GodotVec2 ballPt = new(ballX, ballY);
            GodotVec2 corrVec = optCenter - ballPt;
            float corrLen = corrVec.Length();
            if (corrLen > 18f)
            {
                GodotVec2 dir = corrVec.Normalized();
                GodotVec2 arrowStart = ballPt + dir * 24f;
                GodotVec2 arrowEnd = ballPt + dir * Math.Min(corrLen - 8f, 68f);
                Color arrowCol = finalAc.LsoCallActiveSec > 0.0 ? _palette.Accent : new Color(_palette.Warn.R, _palette.Warn.G, _palette.Warn.B, 0.80f);
                DrawLine(arrowStart, arrowEnd, arrowCol, finalAc.LsoCallActiveSec > 0.0 ? 4.0f : 2.6f);
                GodotVec2 perp = new(-dir.Y, dir.X);
                DrawColoredPolygon(new[] { arrowEnd, arrowEnd - dir * 10f + perp * 6f, arrowEnd - dir * 10f - perp * 6f }, arrowCol);
            }
            if (finalAc.LsoCallActiveSec > 0.0 && font != null)
            {
                DrawBadge(font, new GodotVec2(c.X, lensRect.Position.Y + 24f),
                    $"ORDEN LSO ACTIVA: {snap.LastLsoCall}", _palette.Accent, 12, HorizontalAlignment.Center);
            }

            // Avión acercándose con escala dinámica y estela de punta de ala (cola de estela)
            float approachFrac = Math.Clamp(1f - (float)(finalAc.DistanceNm / 2.4), 0.15f, 1f);
            GodotVec2 planePos = new(c.X + lu * 120f, horY + 15f - gs * 58f + approachFrac * 30f);
            float pScale = Mathf.Lerp(0.7f, 2.2f, approachFrac);
            // Cola de estela / vórtices de punta de ala
            Color wakeCol = new(0.85f, 0.94f, 1f, 0.38f);
            DrawLine(planePos + new GodotVec2(-16f * pScale, 0), planePos + new GodotVec2(-36f * pScale, -22f), wakeCol, 2f);
            DrawLine(planePos + new GodotVec2(16f * pScale, 0), planePos + new GodotVec2(36f * pScale, -22f), wakeCol, 2f);
            _shipRenderer.DrawAircraft25D(this, planePos, finalAc.Role, -lu * 0.25f, pScale,
                _palette.Accent, selected: false, isLaunching: false, isNight, _animTime, _reducedMotion, _palette);

            // Telemetría de rumbo / velocidad / AOA / cable estimado
            double estAoa = 8.1 - (gs * 2.4);
            double estSpd = typeSpec.ApproachSpeedKnots + (gs * 14.0) - Math.Min(8.0, snap.CrosswindKnots * 0.2);
            double estHdg = SimVec2.NormalizeDeg(snap.ShipHeadingDeg - 8.0 + (lu * 9.0));
            string estWire = gs < -0.65f ? "RAMP STRIKE" : Math.Abs(gs) > 0.65f || Math.Abs(lu) > 0.65f ? "BOLTER"
                : gs < -0.22f ? "Cable #1" : gs < 0.08f ? "Cable #2" : gs < 0.28f ? "Cable #3 (OK!)" : $"Cable #{Math.Min(4, snap.CarrierSpec.ArrestorWireCount)}";
            string aoaSym = estAoa > 8.8 ? "▼ LENTO" : estAoa < 7.4 ? "▲ RÁPIDO" : "● ON-SPEED";
            Color aoaCol = Math.Abs(estAoa - 8.1) <= 0.7 ? _palette.Safe : _palette.Warn;

            if (font != null)
            {
                DrawBadge(font, new GodotVec2(c.X, lensRect.Position.Y - 16f),
                    $"{finalAc.Callsign} ({typeSpec.Code}) · {finalAc.DistanceNm:0.2} MN · {finalAc.AltitudeFeet:0} ft",
                    _palette.Accent, 15, HorizontalAlignment.Center);
                DrawBadge(font, new GodotVec2(16f, Size.Y - 76f),
                    $"RMBO {estHdg:000}° · VEL {estSpd:0} kt · AOA {estAoa:0.0}° {aoaSym}", aoaCol, 12);
                DrawBadge(font, new GodotVec2(16f, Size.Y - 50f),
                    $"Senda {gs:+0.00;-0.00;0.00} · Alineación {lu:+0.00;-0.00;0.00} · Est.: {estWire}",
                    estWire.Contains("3") ? _palette.Safe : estWire.Contains("RAMP") ? _palette.Danger : _palette.Warn, 12);
                if (finalAc.Emergency != EmergencyKind.None)
                {
                    DrawBadge(font, new GodotVec2(c.X, lensRect.Position.Y + 26f),
                        $"¡MAYDAY! {CarrierSession.EmergencyText(finalAc.Emergency).ToUpperInvariant()}",
                        _palette.Danger, 13, HorizontalAlignment.Center);
                }
            }

            // Barras de senda (vertical derecha) y alineación (horizontal inferior)
            DrawGaugeBar(new Rect2(lensRect.End.X + 18f, lensRect.Position.Y, 18f, lensRect.Size.Y), -gs, vertical: true, "GS", font);
            DrawGaugeBar(new Rect2(lensRect.Position.X, lensRect.End.Y + 12f, lensRect.Size.X, 16f), lu, vertical: false, "CL", font);
        }
        else if (font != null)
        {
            DrawBadge(font, new GodotVec2(c.X, datumY - 18f), "SIN AERONAVE EN FINAL", _palette.TextMuted, 16, HorizontalAlignment.Center);
            DrawBadge(font, new GodotVec2(c.X, datumY + 14f), "Usa RECUPERAR para autorizar aterrizaje en la pista oblicua.", _palette.Text, 12, HorizontalAlignment.Center);
        }

        // Neblina / lluvia en baja visibilidad o mar gruesa
        if (visNm < 5.0 && _palette.Id != CarrierPaletteId.AltoContraste)
        {
            float fogAlpha = Math.Clamp((float)((5.0 - visNm) / 8.0), 0.1f, 0.45f);
            DrawRect(new Rect2(GodotVec2.Zero, Size), new Color(0.55f, 0.62f, 0.70f, fogAlpha), filled: true);
        }
        if (seaState >= 5 && !_reducedMotion)
        {
            for (int r = 0; r < 18; r++)
            {
                float rx = (r * 73f + (float)_animTime * 190f) % Size.X;
                float ry = (r * 41f + (float)_animTime * 420f) % Size.Y;
                DrawLine(new GodotVec2(rx, ry), new GodotVec2(rx - 8f, ry + 18f), new Color(0.8f, 0.9f, 1f, 0.25f), 1.2f);
            }
        }

        // Última llamada LSO e historial de notas
        if (font != null)
        {
            DrawBadge(font, new GodotVec2(16f, 24f),
                $"LSO — LA BOLA (IFLOLS) · Prom: {(extras?.LsoAverage ?? 0.0):0.00}/5.0 · WOD {snap.WindOverDeckKnots:0} kt",
                _palette.Accent, 13);
            DrawBadge(font, new GodotVec2(c.X, Size.Y - 18f), snap.LastLsoCall, _palette.Warn, 13, HorizontalAlignment.Center);
            if (extras != null && extras.LsoLog.Count > 0)
            {
                string hist = string.Join(" · ", extras.LsoLog.TakeLast(4).Select(e => $"{e.Callsign}:{e.Grade}"));
                DrawBadge(font, new GodotVec2(Size.X - 16f, 24f), hist, _palette.Text, 10, HorizontalAlignment.Right);
            }
        }
    }

    private void DrawGaugeBar(Rect2 rect, float norm, bool vertical, string lbl, Font? font)
    {
        DrawRect(rect, _palette.Bg, filled: true);
        DrawRect(rect, _palette.Border, filled: false, width: 1.5f);
        float clamped = Math.Clamp(norm, -1f, 1f);
        Color col = Math.Abs(clamped) > 0.6f ? _palette.Danger : Math.Abs(clamped) > 0.25f ? _palette.Warn : _palette.Safe;
        if (vertical)
        {
            float cy = rect.GetCenter().Y;
            DrawLine(new GodotVec2(rect.Position.X, cy), new GodotVec2(rect.End.X, cy), _palette.Safe, 2f);
            float my = cy + clamped * (rect.Size.Y * 0.45f);
            DrawRect(new Rect2(rect.Position.X + 2f, my - 5f, rect.Size.X - 4f, 10f), col, filled: true);
        }
        else
        {
            float cx = rect.GetCenter().X;
            DrawLine(new GodotVec2(cx, rect.Position.Y), new GodotVec2(cx, rect.End.Y), _palette.Safe, 2f);
            float mx = cx + clamped * (rect.Size.X * 0.45f);
            DrawRect(new Rect2(mx - 6f, rect.Position.Y + 2f, 12f, rect.Size.Y - 4f), col, filled: true);
        }
        if (font != null) DrawString(font, rect.Position + new GodotVec2(0, -4f), lbl, HorizontalAlignment.Left, -1, 10, _palette.TextMuted);
    }

    // -------------------------------------------------------------------------
    // VISTA 4: CIC GRUPO DE COMBATE (TACTICAL NTDS MAP)
    // -------------------------------------------------------------------------
    private void DrawCicMap(CarrierSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        var extras = snap.Extras;
        GodotVec2 c = Size * 0.5f;
        float rad = Math.Min(Size.X, Size.Y) * 0.42f;
        double maxNm = 100.0 + snap.AwacsBonusRangeNm;

        // Retícula táctica NTDS
        DrawCircle(c, rad, new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.90f));
        for (int i = 1; i <= 4; i++)
        {
            float rr = rad * (i / 4f);
            DrawArc(c, rr, 0f, Mathf.Tau, 64, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.30f), 1.1f);
            if (font != null) DrawString(font, c + new GodotVec2(4f, -rr + 13f), $"{(maxNm * i / 4.0):0} MN", HorizontalAlignment.Left, -1, 9, _palette.TextMuted);
        }
        // Cobertura AWACS si está en el aire
        if (snap.AwacsBonusRangeNm > 0)
        {
            DrawArc(c, rad, 0f, Mathf.Tau, 72, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.55f), 2.5f);
        }
        // Anillos SAM (50 MN) y CIWS (18 MN)
        float samR = (float)((50.0 / maxNm) * rad);
        float ciwsR = (float)((18.0 / maxNm) * rad);
        DrawArc(c, samR, 0f, Mathf.Tau, 48,
            snap.SamDefenseReady ? new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, 0.55f) : new Color(_palette.Warn.R, _palette.Warn.G, _palette.Warn.B, 0.45f), 2f);
        DrawArc(c, ciwsR, 0f, Mathf.Tau, 32, new Color(_palette.Warn.R, _palette.Warn.G, _palette.Warn.B, 0.45f), 1.5f);
        if (font != null)
        {
            DrawString(font, c + new GodotVec2(-18f, -samR - 4f), "SAM", HorizontalAlignment.Left, -1, 9, snap.SamDefenseReady ? _palette.Safe : _palette.Warn);
            DrawString(font, c + new GodotVec2(-14f, -ciwsR - 4f), "CIWS", HorizontalAlignment.Left, -1, 9, _palette.Warn);
        }

        // Portaaviones y escoltas del grupo de combate (siluetas navales tácticas)
        _shipRenderer.DrawCicCarrierAndEscorts(this, c, rad, snap.ShipHeadingDeg, snap.CarrierSpec.Id, _palette, font);

        // Aeronaves amigas (AWACS, Tanquero MQ-25, CAP/ASW)
        foreach (var ac in snap.Aircraft.Where(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel))
        {
            SimVec2 dir = SimVec2.FromHeadingDeg(ac.BearingDeg);
            double shownDist = ac.Role == AircraftRole.Awacs ? Math.Max(ac.DistanceNm, 42.0)
                : ac.Role == AircraftRole.Tanker ? Math.Max(ac.DistanceNm, 26.0) : Math.Max(ac.DistanceNm, 10.0);
            GodotVec2 p = c + new GodotVec2((float)dir.X, (float)dir.Y) * (float)(Math.Min(1.0, shownDist / maxNm) * rad);
            Color col = ac.Role == AircraftRole.Tanker ? _palette.Safe : ac.Role == AircraftRole.Awacs ? _palette.Accent : _palette.Text;
            if (ac.Role == AircraftRole.Tanker)
            {
                DrawArc(p, 16f, 0f, Mathf.Tau, 24, new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, 0.35f), 1.5f);
                if (font != null) DrawString(font, p + new GodotVec2(10f, 12f), "REFUEL", HorizontalAlignment.Left, -1, 8, _palette.Safe);
            }
            if (ac.Role == AircraftRole.Awacs)
            {
                DrawArc(p, 26f, 0f, Mathf.Tau, 24, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.25f), 1.5f);
            }
            _hitTargets.Add((ac.Id, p, 20f));
            DrawRadarSymbol(p, ac.Role, col, ac.Id == _selectedAircraftId);
            if (font != null) DrawString(font, p + new GodotVec2(9f, 3f), ac.Callsign, HorizontalAlignment.Left, -1, 9, col);
        }

        // Amenazas enemigas con símbolos NTDS, trazas y vector hacia el buque
        int subCount = 0, airThreatCount = 0;
        foreach (var t in snap.Threats.Where(x => x.Alive))
        {
            bool isSub = t.Kind == "Submarino";
            bool isMissile = t.Kind.Contains("Misil", StringComparison.OrdinalIgnoreCase);
            if (isSub) subCount++; else airThreatCount++;

            Color tCol = isSub ? new Color("#38BDF8") : isMissile ? _palette.Danger : _palette.Warn;

            if (_threatTrails.TryGetValue(t.Id, out var q))
            {
                GodotVec2? prev = null;
                foreach (var posNm in q)
                {
                    GodotVec2 pt = c + new GodotVec2((float)posNm.X, (float)posNm.Y) * (float)(rad / maxNm);
                    if (prev.HasValue) DrawLine(prev.Value, pt, new Color(tCol.R, tCol.G, tCol.B, 0.35f), 1.6f);
                    prev = pt;
                }
            }

            GodotVec2 tp = c + new GodotVec2((float)t.PositionNm.X, (float)t.PositionNm.Y) * (float)(rad / maxNm);
            SimVec2 tDir = SimVec2.FromHeadingDeg(t.HeadingDeg);
            DrawLine(tp, tp + new GodotVec2((float)tDir.X, (float)tDir.Y) * 20f, tCol, 2f);

            if (isSub)
            {
                // Símbolo sonar submarino (arco en U + ondas)
                DrawArc(tp, 8f, 0f, Mathf.Pi, 14, tCol, 2.5f);
                if (!_reducedMotion)
                {
                    float ping = (float)((_animTime * 16.0) % 24.0);
                    DrawArc(tp, 8f + ping, 0f, Mathf.Tau, 20, new Color(tCol.R, tCol.G, tCol.B, 1f - ping / 24f), 1.3f);
                }
            }
            else if (isMissile)
            {
                GodotVec2[] tri = { tp + new GodotVec2(0, -8f), tp + new GodotVec2(7f, 6f), tp + new GodotVec2(-7f, 6f) };
                DrawColoredPolygon(tri, tCol);
            }
            else
            {
                GodotVec2[] dia = { tp + new GodotVec2(0, -8f), tp + new GodotVec2(8f, 0), tp + new GodotVec2(0, 8f), tp + new GodotVec2(-8f, 0) };
                DrawColoredPolygon(dia, tCol);
            }

            if (font != null)
            {
                double etaSec = t.SpeedKnots > 1.0 ? (t.PositionNm.Length / (t.SpeedKnots / 3600.0)) : 0;
                DrawBadge(font, tp + new GodotVec2(11f, 3f), $"{t.Designator} {t.Kind} {t.PositionNm.Length:0}MN ({etaSec:0}s)", tCol, 9);
            }
        }

        // Vector de intercepción CAP activo
        if (extras?.InterceptAircraftId != null && extras.InterceptThreatId != null)
        {
            var iac = snap.Aircraft.FirstOrDefault(a => a.Id == extras.InterceptAircraftId.Value && a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.BingoFuel);
            var ith = snap.Threats.FirstOrDefault(t => t.Id == extras.InterceptThreatId.Value && t.Alive);
            if (iac != null && ith != null)
            {
                SimVec2 iDir = SimVec2.FromHeadingDeg(iac.BearingDeg);
                double iDist = Math.Max(iac.DistanceNm, 10.0);
                GodotVec2 ip = c + new GodotVec2((float)iDir.X, (float)iDir.Y) * (float)(Math.Min(1.0, iDist / maxNm) * rad);
                GodotVec2 itp = c + new GodotVec2((float)ith.PositionNm.X, (float)ith.PositionNm.Y) * (float)(rad / maxNm);
                DrawDashedLine(ip, itp, _palette.Safe, 2.2f, 8f);
                if (font != null)
                {
                    GodotVec2 mid = (ip + itp) * 0.5f;
                    DrawBadge(font, mid + new GodotVec2(0, -6f), "CAP INTERCEPT", _palette.Safe, 9, HorizontalAlignment.Center);
                }
            }
        }

        // Proyectiles activos en vuelo (SAM / CIWS / AAM) y destellos de impacto
        if (extras?.ActiveProjectiles != null)
        {
            foreach (var pr in extras.ActiveProjectiles)
            {
                GodotVec2 sp = c + new GodotVec2((float)pr.StartNm.X, (float)pr.StartNm.Y) * (float)(rad / maxNm);
                GodotVec2 pp = c + new GodotVec2((float)pr.PosNm.X, (float)pr.PosNm.Y) * (float)(rad / maxNm);
                GodotVec2 tp = c + new GodotVec2((float)pr.TargetNm.X, (float)pr.TargetNm.Y) * (float)(rad / maxNm);
                Color pCol = pr.Kind == "AAM" ? _palette.Accent : pr.Kind == "CIWS" ? _palette.Warn : _palette.Safe;
                if (pr.Alive)
                {
                    DrawLine(sp, pp, new Color(pCol.R, pCol.G, pCol.B, 0.52f), pr.Kind == "CIWS" ? 1.8f : 2.5f);
                    DrawCircle(pp, 4.2f, Colors.White);
                    DrawCircle(pp, 7.5f, new Color(pCol.R, pCol.G, pCol.B, 0.45f));
                }
                else
                {
                    float burstFrac = Math.Clamp((float)((pr.AgeSec - pr.DurationSec) / 0.65), 0f, 1f);
                    float br = 8f + burstFrac * 24f;
                    float alpha = 1f - burstFrac;
                    DrawCircle(tp, br, new Color(1f, 0.65f, 0.10f, alpha * 0.45f));
                    DrawArc(tp, br, 0f, Mathf.Tau, 18, new Color(1f, 0.92f, 0.50f, alpha * 0.85f), 2.5f);
                }
            }
        }

        // Barra inferior de ventanas de lanzamiento/recuperación (ciclo 24h)
        DrawScheduleStrip(new GodotVec2(14f, Size.Y - 46f), Size.X - 28f, extras, font);

        if (font != null)
        {
            double hullPct = extras?.HullIntegrityPercent ?? 100.0;
            DrawBadge(font, new GodotVec2(14f, 24f),
                $"CIC GRUPO DE COMBATE — Alcance {maxNm:0} MN · Impactos {extras?.ShipHits ?? 0}/3",
                _palette.Accent, 13);
            DrawBadge(font, new GodotVec2(14f, 48f),
                snap.SamDefenseReady ? "SAM/CIWS: LISTO" : $"SAM/CIWS: {snap.SamCooldownSec:0}s",
                snap.SamDefenseReady ? _palette.Safe : _palette.Warn, 11);
            string ewTxt = extras?.JammingActive == true ? " · EW EA-18G ACTIVO" : "";
            DrawBadge(font, new GodotVec2(14f, 70f),
                $"Amenazas aire/misil: {airThreatCount} · Submarinos: {subCount} · ASW: {((extras?.AswCooldownSec ?? 0) <= 0 ? "LISTO" : $"{extras!.AswCooldownSec:0}s")}{ewTxt}",
                (airThreatCount + subCount > 0) ? _palette.Danger : _palette.Safe, 11);

            // Hull integrity bar
            var hBarBg = new Rect2(14f, 84f, 180f, 14f);
            Color hCol = hullPct > 60.0 ? _palette.Safe : hullPct > 30.0 ? _palette.Warn : _palette.Danger;
            DrawRect(hBarBg, _palette.Bg, filled: true);
            DrawRect(new Rect2(hBarBg.Position + new GodotVec2(1f, 1f), new GodotVec2((float)(178.0 * hullPct / 100.0), 12f)), hCol, filled: true);
            DrawRect(hBarBg, _palette.Border, filled: false, width: 1.2f);
            DrawString(font, new GodotVec2(20f, 95f), $"CASCO {hullPct:0}%", HorizontalAlignment.Left, -1, 10, Colors.White);
        }
    }

    private GodotVec2 SmoothVisualPos(int aircraftId, GodotVec2 target)
    {
        if (_reducedMotion || !_aircraftVisualPos.TryGetValue(aircraftId, out var prev) || prev.DistanceTo(target) > 260f)
        {
            _aircraftVisualPos[aircraftId] = target;
            return target;
        }
        float alpha = Math.Clamp((float)(_lastFrameDt * 7.5), 0.08f, 0.45f);
        GodotVec2 next = prev.Lerp(target, alpha);
        _aircraftVisualPos[aircraftId] = next;
        return next;
    }

    private void DrawScheduleStrip(GodotVec2 pos, float width, CarrierExtras? extras, Font? font)
    {
        if (extras?.Schedule == null || extras.Schedule.Count == 0) return;
        float h = 22f;
        DrawRect(new Rect2(pos, new GodotVec2(width, h)), new Color(_palette.Bg.R, _palette.Bg.G, _palette.Bg.B, 0.85f), filled: true);
        DrawRect(new Rect2(pos, new GodotVec2(width, h)), _palette.Border, filled: false, width: 1.2f);
        float hrW = width / 24f;
        foreach (var cyc in extras.Schedule)
        {
            float sx = pos.X + (float)(cyc.StartHour * hrW);
            float sw = (float)((cyc.EndHour - cyc.StartHour) * hrW);
            Color cCol = cyc.Type == CycleType.Launch
                ? new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.45f)
                : new Color(_palette.Safe.R, _palette.Safe.G, _palette.Safe.B, 0.45f);
            DrawRect(new Rect2(sx, pos.Y + 2f, Math.Max(2f, sw - 1f), h - 4f), cCol, filled: true);
            if (font != null && cyc.Index % 3 == 0)
                DrawString(font, new GodotVec2(sx + 2f, pos.Y + 15f), $"{cyc.Index:00}", HorizontalAlignment.Left, -1, 8, _palette.Text);
        }
        // Marcador de hora actual
        float nowX = pos.X + (float)((extras.ClockHours % 24.0) * hrW);
        DrawLine(new GodotVec2(nowX, pos.Y - 3f), new GodotVec2(nowX, pos.Y + h + 3f), _palette.Warn, 3f);
        if (font != null)
            DrawString(font, new GodotVec2(pos.X, pos.Y - 5f),
                $"PROGRAMA DE VUELO 24H (Azul: Lanzamiento · Verde: Recuperación) — Hora {FormatHour(extras.ClockHours)}",
                HorizontalAlignment.Left, -1, 9, _palette.TextMuted);
    }

    private static string FormatHour(double h)
    {
        double x = ((h % 24.0) + 24.0) % 24.0;
        int hh = (int)Math.Floor(x);
        int mm = (int)Math.Floor((x - hh) * 60.0);
        return $"{hh:00}:{mm:00}";
    }
}
