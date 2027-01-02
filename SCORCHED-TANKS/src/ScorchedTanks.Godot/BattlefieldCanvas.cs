using System;
using System.Collections.Generic;
using Godot;
using ScorchedTanks.Simulation;
using GodotVec2 = Godot.Vector2;

namespace ScorchedTanks.GodotUi;

public sealed partial class BattlefieldCanvas : Control
{
    private readonly struct Cloud
    {
        public readonly float X;
        public readonly float Y;
        public readonly float W;
        public readonly float H;
        public readonly float SpeedFactor;

        public Cloud(float x, float y, float w, float h, float speedFactor)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
            SpeedFactor = speedFactor;
        }
    }

    private readonly struct DebrisParticle
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Vx;
        public readonly float Vy;
        public readonly float Size;
        public readonly Color Color;
        public readonly float Age;
        public readonly float MaxAge;
        public readonly bool Smoke;

        public DebrisParticle(float x, float y, float vx, float vy, float size, Color color, float age, float maxAge, bool smoke)
        {
            X = x;
            Y = y;
            Vx = vx;
            Vy = vy;
            Size = size;
            Color = color;
            Age = age;
            MaxAge = maxAge;
            Smoke = smoke;
        }

        public DebrisParticle Step(float dt, float gravity) => Smoke
            ? new DebrisParticle(X + Vx * dt, Y + Vy * dt - 8f * dt, Vx * 0.96f, Vy * 0.96f, Size + dt * 6f, Color, Age + dt, MaxAge, true)
            : new DebrisParticle(X + Vx * dt, Y + Vy * dt, Vx * 0.99f, Vy + gravity * dt, Size, Color, Age + dt, MaxAge, false);
    }

    private readonly ScorchedVisuals _visuals = new();
    private readonly List<Cloud> _clouds = new();
    private readonly List<(float X, float Y, float Len)> _windStreaks = new();
    private readonly List<DebrisParticle> _debris = new();
    private readonly Random _rng = new(4242);

    private bool _draggingAim;
    private float _cloudTime;
    private float _shakeAmp;
    private float _shakeTime;
    private Rect2 _worldRect = new(0, 0, 960, 540);
    private float _scale = 1f;
    private Font _font = null!;

    public ScorchedSession? Session { get; set; }
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public bool ReducedMotion { get; set; }
    public bool AllowInput { get; set; }

    public Action<float, float>? OnAimChangedByPointer { get; set; }
    public Action<float>? OnTeleportClick { get; set; }
    public Action<string>? OnStatusMessage { get; set; }

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        _font = ThemeDB.FallbackFont;

        // Create deterministic clouds & wind streak seeds
        for (int i = 0; i < 8; i++)
        {
            _clouds.Add(new Cloud(
                (float)(_rng.NextDouble() * SimulationConstants.TerrainWidth),
                32f + (float)(_rng.NextDouble() * 145f),
                56f + (float)(_rng.NextDouble() * 72f),
                18f + (float)(_rng.NextDouble() * 16f),
                0.55f + (float)(_rng.NextDouble() * 0.85f)));
        }

        for (int i = 0; i < 24; i++)
        {
            _windStreaks.Add((
                (float)(_rng.NextDouble() * SimulationConstants.TerrainWidth),
                20f + (float)(_rng.NextDouble() * 320f),
                16f + (float)(_rng.NextDouble() * 28f)));
        }
    }

    public void TriggerExplosionEffects(float worldX, float worldY, float radius, WeaponId weapon)
    {
        if (ReducedMotion) return;

        float amp = weapon == WeaponId.TacticalNuke ? 13f : Math.Clamp(radius * 0.16f, 3f, 8.5f);
        float dur = weapon == WeaponId.TacticalNuke ? 0.65f : 0.25f;
        _shakeAmp = Math.Max(_shakeAmp, amp);
        _shakeTime = Math.Max(_shakeTime, dur);

        int count = weapon == WeaponId.TacticalNuke ? 46 : Math.Clamp((int)(radius * 0.65f), 10, 26);
        Color dirtColor = Session != null ? new Color(Session.Biome.EarthLightHex) : new Color("#92400E");

        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float spd = (float)(45.0 + _rng.NextDouble() * (weapon == WeaponId.TacticalNuke ? 230.0 : 145.0));
            bool spark = i % 3 == 0;
            Color c = spark
                ? (i % 2 == 0 ? new Color("#FEF08A") : new Color("#F97316"))
                : dirtColor.Darkened((float)(_rng.NextDouble() * 0.3));
            _debris.Add(new DebrisParticle(
                worldX, worldY,
                MathF.Cos(angle) * spd,
                MathF.Sin(angle) * spd - 65f,
                spark ? 2.6f : 3.2f + (float)(_rng.NextDouble() * 2.5f),
                c, 0f, 0.55f + (float)(_rng.NextDouble() * 0.65f), smoke: false));
        }

        int smokeCount = weapon == WeaponId.TacticalNuke ? 16 : 6;
        for (int i = 0; i < smokeCount; i++)
        {
            float ox = (float)((_rng.NextDouble() - 0.5) * radius * 0.8);
            float oy = (float)((_rng.NextDouble() - 0.5) * radius * 0.4);
            _debris.Add(new DebrisParticle(
                worldX + ox, worldY + oy,
                (Session?.Wind ?? 0f) * 1.4f + (float)((_rng.NextDouble() - 0.5) * 20.0),
                -18f - (float)(_rng.NextDouble() * 24.0),
                6f + (float)(_rng.NextDouble() * 7f),
                new Color(0.18f, 0.17f, 0.16f, 0.55f),
                0f, 1.1f + (float)(_rng.NextDouble() * 0.8f), smoke: true));
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.05);
        _cloudTime += dt;

        if (_shakeTime > 0f)
        {
            _shakeTime = Math.Max(0f, _shakeTime - dt);
            if (_shakeTime == 0f) _shakeAmp = 0f;
        }

        float grav = Session?.Gravity ?? 210f;
        for (int i = _debris.Count - 1; i >= 0; i--)
        {
            var p = _debris[i].Step(dt, grav * 0.85f);
            if (p.Age >= p.MaxAge || p.Y > SimulationConstants.TerrainHeight + 20f)
            {
                _debris.RemoveAt(i);
            }
            else
            {
                _debris[i] = p;
            }
        }

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (!AllowInput || Session == null || Session.Phase != TurnPhase.Aiming || Session.ActiveTank.IsAi)
        {
            _draggingAim = false;
            return;
        }

        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.Left)
            {
                if (mb.Pressed)
                {
                    GodotVec2 world = ScreenToWorld(mb.Position);
                    if (Session.TeleportTargetMode)
                    {
                        OnTeleportClick?.Invoke(world.X);
                        return;
                    }
                    _draggingAim = true;
                    UpdateAimFromWorldPos(world);
                }
                else
                {
                    _draggingAim = false;
                }
            }
        }
        else if (@event is InputEventMouseMotion mm && _draggingAim)
        {
            UpdateAimFromWorldPos(ScreenToWorld(mm.Position));
        }
    }

    private void UpdateAimFromWorldPos(GodotVec2 world)
    {
        if (Session == null) return;
        var t = Session.ActiveTank;
        float dx = world.X - t.X;
        float dy = (t.Y - 7f) - world.Y;
        float dist = MathF.Sqrt(dx * dx + dy * dy);
        if (dist < 6f) return;

        float angle = MathF.Atan2(dy, dx) * (180f / MathF.PI);
        if (angle < -20f) angle = dx >= 0 ? 0f : 180f;
        angle = Math.Clamp(angle, 0f, 180f);
        float power = Math.Clamp(dist * 0.42f, SimulationConstants.MinPower, SimulationConstants.MaxPower);
        Session.SetAim(angle, power);
        OnAimChangedByPointer?.Invoke(angle, power);
    }

    private GodotVec2 ScreenToWorld(GodotVec2 screenPos)
    {
        float wx = (screenPos.X - _worldRect.Position.X) / Math.Max(0.001f, _scale);
        float wy = (screenPos.Y - _worldRect.Position.Y) / Math.Max(0.001f, _scale);
        return new GodotVec2(
            Math.Clamp(wx, 0f, SimulationConstants.TerrainWidth),
            Math.Clamp(wy, 0f, SimulationConstants.TerrainHeight));
    }

    public override void _Draw()
    {
        // Background fill
        DrawRect(new Rect2(GodotVec2.Zero, Size), Palette.BgWindow);

        if (Session == null)
        {
            return;
        }

        // Preserve 16:9 logical battlefield inside available canvas
        float sx = Size.X / Session.Width;
        float sy = Size.Y / Session.Height;
        _scale = Math.Max(0.1f, Math.Min(sx, sy));
        float drawW = Session.Width * _scale;
        float drawH = Session.Height * _scale;
        float offX = (Size.X - drawW) * 0.5f;
        float offY = (Size.Y - drawH) * 0.5f;

        float shakeX = 0f;
        float shakeY = 0f;
        if (!ReducedMotion && _shakeTime > 0f)
        {
            shakeX = (float)((_rng.NextDouble() * 2.0 - 1.0) * _shakeAmp);
            shakeY = (float)((_rng.NextDouble() * 2.0 - 1.0) * _shakeAmp);
        }

        _worldRect = new Rect2(offX + shakeX, offY + shakeY, drawW, drawH);

        // 1. Sky gradient
        var skyTex = _visuals.GetOrCreateSkyTexture(Session.Biome, Palette);
        DrawTextureRect(skyTex, _worldRect, tile: false);

        // 2. Subtle clouds & wind streaks (or minimal high contrast backdrop)
        if (!Palette.HighContrastMode)
        {
            DrawAtmosphere(Session);
        }

        // 3. Live destructible terrain texture
        var terrainTex = _visuals.GetOrUpdateTerrainTexture(Session, Palette);
        DrawTextureRect(terrainTex, _worldRect, tile: false);

        // 4. Short aiming preview arc (only when human aiming)
        if (Session.Phase == TurnPhase.Aiming && !Session.ActiveTank.IsAi && Session.ActiveTank.Alive)
        {
            if (Session.TeleportTargetMode)
            {
                DrawTeleportOverlay();
            }
            else
            {
                DrawPreviewArc(Session);
            }
        }

        // 4b. Fortified destructible bunkers & watchtowers
        foreach (var bunker in Session.Bunkers)
        {
            if (!bunker.IsDestroyed)
            {
                DrawBunker(bunker);
            }
        }

        // 5. Tanks
        foreach (var tank in Session.Tanks)
        {
            if (tank.Alive)
            {
                DrawTank(tank, isActive: tank.Id == Session.ActiveTank.Id && Session.Phase == TurnPhase.Aiming);
            }
        }

        // 6. Projectiles & glowing trails
        foreach (var p in Session.Projectiles)
        {
            DrawProjectile(p);
        }

        // 7. Napalm burning liquid particles
        foreach (var n in Session.NapalmParticles)
        {
            DrawNapalmParticle(n);
        }

        // 8. Laser beams
        foreach (var beam in Session.LaserBeams)
        {
            DrawLaserBeam(beam);
        }

        // 9. Debris & smoke
        foreach (var d in _debris)
        {
            float alpha = Math.Clamp(1f - (d.Age / d.MaxAge), 0f, 1f);
            Color col = new Color(d.Color.R, d.Color.G, d.Color.B, d.Color.A * alpha);
            DrawCircle(WorldToScreen(d.X, d.Y), d.Size * _scale, col);
        }

        // 10. Multi-layer explosions
        foreach (var exp in Session.Explosions)
        {
            DrawExplosion(exp);
        }

        // 11. Floating damage/status popups
        foreach (var ft in Session.FloatingTexts)
        {
            float alpha = Math.Clamp(1f - (ft.Age / ft.Duration), 0f, 1f);
            Color c = new Color(ft.ColorHex);
            c.A = alpha;
            GodotVec2 pos = WorldToScreen(ft.X, ft.Y);
            DrawString(_font, pos + new GodotVec2(-24, 0), ft.Text, HorizontalAlignment.Left, -1,
                Math.Max(11, (int)(13 * _scale)), new Color(0, 0, 0, alpha * 0.85f));
            DrawString(_font, pos + new GodotVec2(-25, -1), ft.Text, HorizontalAlignment.Left, -1,
                Math.Max(11, (int)(13 * _scale)), c);
        }

        // Subtle battlefield border frame
        DrawRect(_worldRect, Palette.Border, filled: false, width: Palette.HighContrastMode ? 2f : 1f);
    }

    private void DrawAtmosphere(ScorchedSession session)
    {
        bool nocturnal = session.Biome.Id is "lunar" or "nocturno" or "volcanico";
        if (nocturnal)
        {
            // Stars
            for (int i = 0; i < 42; i++)
            {
                float sx = ((i * 197 + 31) % session.Width);
                float sy = ((i * 97 + 17) % 210) + 12;
                float twinkle = ReducedMotion ? 0.7f : 0.45f + 0.4f * MathF.Sin(_cloudTime * 2.2f + i);
                DrawCircle(WorldToScreen(sx, sy), (i % 4 == 0 ? 1.5f : 1.0f) * _scale,
                    new Color(1f, 0.98f, 0.9f, twinkle));
            }
        }

        // Drifting clouds pushed by wind
        float windSpeed = ReducedMotion ? 0f : (session.Wind * 1.15f + 3.5f);
        Color cloudCol = nocturnal
            ? new Color(0.55f, 0.62f, 0.74f, 0.12f)
            : new Color(1f, 1f, 1f, 0.24f);

        foreach (var cl in _clouds)
        {
            float x = (cl.X + _cloudTime * windSpeed * cl.SpeedFactor) % (session.Width + 180f);
            if (x < -90f) x += session.Width + 180f;
            float drawX = x - 90f;
            DrawRect(new Rect2(WorldToScreen(drawX, cl.Y), new GodotVec2(cl.W * _scale, cl.H * _scale)), cloudCol);
            DrawRect(new Rect2(WorldToScreen(drawX + cl.W * 0.18f, cl.Y - cl.H * 0.4f),
                new GodotVec2(cl.W * 0.64f * _scale, cl.H * 0.5f * _scale)), cloudCol);
        }

        // Subtle wind streaks proportional to wind speed
        if (!ReducedMotion && MathF.Abs(session.Wind) > 2.0f)
        {
            float alpha = Math.Clamp(MathF.Abs(session.Wind) / 40f, 0.08f, 0.32f);
            Color streakCol = new Color(1f, 1f, 1f, alpha);
            foreach (var st in _windStreaks)
            {
                float x = (st.X + _cloudTime * session.Wind * 7.5f) % session.Width;
                if (x < 0f) x += session.Width;
                float dir = session.Wind >= 0 ? 1f : -1f;
                DrawLine(
                    WorldToScreen(x, st.Y),
                    WorldToScreen(x + dir * st.Len * Math.Clamp(MathF.Abs(session.Wind) / 16f, 0.4f, 1.5f), st.Y),
                    streakCol, 1.0f);
            }
        }
    }

    private void DrawTeleportOverlay()
    {
        GodotVec2 mouseWorld = ScreenToWorld(GetLocalMousePosition());
        if (Session == null) return;
        float destX = Math.Clamp(mouseWorld.X, 24f, Session.Width - 24f);
        int destY = Session.FindSurfaceY((int)Math.Round(destX));
        DrawLine(WorldToScreen(destX, 0), WorldToScreen(destX, destY),
            new Color(0.75f, 0.52f, 0.99f, 0.55f), 2f);
        DrawArc(WorldToScreen(destX, destY - 6f), 14f * _scale, 0f, MathF.PI * 2f, 20,
            new Color("#C084FC"), 2.5f);
    }

    private void DrawPreviewArc(ScorchedSession session)
    {
        var pts = session.SamplePreviewArc(points: 8, dtStep: 0.075f);
        Color dotCol = Palette.HighContrastMode ? new Color("#FACC15") : new Color(1f, 0.95f, 0.55f, 0.85f);
        for (int i = 1; i < pts.Count; i++)
        {
            float fade = 1f - (i / (float)pts.Count) * 0.72f;
            var c = new Color(dotCol.R, dotCol.G, dotCol.B, dotCol.A * fade);
            DrawCircle(WorldToScreen(pts[i].X, pts[i].Y), (2.4f - i * 0.14f) * _scale, c);
        }
    }

    private void DrawBunker(BunkerStructure b)
    {
        bool hc = Palette.HighContrastMode;
        Color concrete = hc ? new Color("#D4D4D4") : new Color("#78716C");
        Color concreteDark = hc ? new Color("#525252") : new Color("#44403C");
        Color steelRoof = hc ? new Color("#FFFFFF") : new Color("#475569");
        Color outline = hc ? new Color("#FFFFFF") : new Color("#0F172A");

        float halfW = b.Width * 0.5f;
        var baseTopLeft = WorldToScreen(b.X - halfW, b.Y - b.Height);
        var bodySize = new GodotVec2(b.Width * _scale, b.Height * _scale);
        var bodyRect = new Rect2(baseTopLeft, bodySize);

        // Reinforced concrete body & shaded side
        DrawRect(bodyRect, concrete);
        DrawRect(new Rect2(bodyRect.Position.X + bodyRect.Size.X * 0.62f, bodyRect.Position.Y, bodyRect.Size.X * 0.38f, bodyRect.Size.Y), concreteDark);
        DrawRect(bodyRect, outline, filled: false, width: Math.Max(1.2f, 1.8f * _scale));

        // Beveled steel roof cap
        var roofRect = new Rect2(bodyRect.Position.X - 2f * _scale, bodyRect.Position.Y - 4f * _scale, bodyRect.Size.X + 4f * _scale, 5f * _scale);
        DrawRect(roofRect, steelRoof);
        DrawRect(roofRect, outline, filled: false, width: Math.Max(1f, 1.3f * _scale));

        // Firing slit windows
        bool isTower = b.Height > b.Width;
        if (isTower)
        {
            var slit = new Rect2(bodyRect.Position.X + bodyRect.Size.X * 0.22f, bodyRect.Position.Y + 6f * _scale, bodyRect.Size.X * 0.56f, 4f * _scale);
            DrawRect(slit, new Color("#0F172A"));
            var door = new Rect2(bodyRect.Position.X + bodyRect.Size.X * 0.35f, bodyRect.End.Y - 9f * _scale, bodyRect.Size.X * 0.30f, 9f * _scale);
            DrawRect(door, new Color("#1C1917"));
        }
        else
        {
            var slitL = new Rect2(bodyRect.Position.X + 5f * _scale, bodyRect.Position.Y + 6f * _scale, 9f * _scale, 3.5f * _scale);
            var slitR = new Rect2(bodyRect.End.X - 14f * _scale, bodyRect.Position.Y + 6f * _scale, 9f * _scale, 3.5f * _scale);
            DrawRect(slitL, new Color("#0F172A"));
            DrawRect(slitR, new Color("#0F172A"));
        }

        // Progressive damage cracks & smoke
        float hpRatio = Math.Clamp(b.Hp / (float)Math.Max(1, b.MaxHp), 0f, 1f);
        if (hpRatio < 0.75f)
        {
            var c1 = bodyRect.Position + new GodotVec2(bodyRect.Size.X * 0.28f, bodyRect.Size.Y * 0.25f);
            var c2 = bodyRect.Position + new GodotVec2(bodyRect.Size.X * 0.42f, bodyRect.Size.Y * 0.58f);
            var c3 = bodyRect.Position + new GodotVec2(bodyRect.Size.X * 0.34f, bodyRect.Size.Y * 0.85f);
            DrawLine(c1, c2, new Color("#111827"), Math.Max(1.2f, 1.8f * _scale));
            DrawLine(c2, c3, new Color("#111827"), Math.Max(1.2f, 1.6f * _scale));
        }
        if (hpRatio < 0.45f)
        {
            var c4 = bodyRect.Position + new GodotVec2(bodyRect.Size.X * 0.72f, bodyRect.Size.Y * 0.20f);
            var c5 = bodyRect.Position + new GodotVec2(bodyRect.Size.X * 0.60f, bodyRect.Size.Y * 0.72f);
            DrawLine(c4, c5, new Color("#111827"), Math.Max(1.4f, 2.0f * _scale));
            if (!ReducedMotion)
            {
                for (int i = 0; i < 2; i++)
                {
                    float phase = (_cloudTime * 0.9f + i * 0.5f + b.Id * 0.3f) % 1f;
                    var sp = WorldToScreen(b.X + (i == 0 ? -4f : 4f) + phase * 6f, b.Y - b.Height - phase * 18f);
                    DrawCircle(sp, (3f + phase * 5f) * _scale, new Color(0.15f, 0.14f, 0.14f, (1f - phase) * 0.5f));
                }
            }
        }

        // Compact HP bar when damaged
        if (b.Hp < b.MaxHp)
        {
            float barW = Math.Max(22f, b.Width * 0.9f) * _scale;
            float barH = Math.Max(3f, 3.8f * _scale);
            var barBg = new Rect2(baseTopLeft.X + (bodyRect.Size.X - barW) * 0.5f, roofRect.Position.Y - 7f * _scale, barW, barH);
            DrawRect(barBg, new Color("#090D16"));
            Color hpCol = hpRatio > 0.55f ? new Color("#22C55E") : hpRatio > 0.25f ? new Color("#F59E0B") : new Color("#EF4444");
            DrawRect(new Rect2(barBg.Position, new GodotVec2(barW * hpRatio, barH)), hpCol);
        }
    }

    private void DrawTank(TankState tank, bool isActive)
    {
        Color hull = new Color(tank.ColorHex);
        Color darkHull = hull.Darkened(0.35f);
        Color lightHull = hull.Lightened(0.28f);
        Color tread = new Color("#111827");
        Color outline = Palette.HighContrastMode ? new Color("#FFFFFF") : new Color("#090D16");

        GodotVec2 basePos = WorldToScreen(tank.X, tank.Y);

        // Barrel pivoting from turret center
        float rad = tank.AngleDeg * (MathF.PI / 180f);
        GodotVec2 pivot = WorldToScreen(tank.X, tank.Y - 7f);
        GodotVec2 tip = WorldToScreen(
            tank.X + MathF.Cos(rad) * SimulationConstants.BarrelLength,
            (tank.Y - 7f) - MathF.Sin(rad) * SimulationConstants.BarrelLength);
        DrawLine(pivot, tip, outline, Math.Max(4f, 6.2f * _scale));
        DrawLine(pivot, tip, new Color("#CBD5E1"), Math.Max(2.2f, 3.6f * _scale));

        // Treads
        var treadRect = new Rect2(
            basePos.X - 13f * _scale,
            basePos.Y - 6f * _scale,
            26f * _scale,
            6f * _scale);
        DrawRect(treadRect, tread);
        DrawRect(treadRect, outline, filled: false, width: Math.Max(1f, 1.4f * _scale));
        for (int w = -9; w <= 9; w += 6)
        {
            DrawCircle(new GodotVec2(basePos.X + w * _scale, basePos.Y - 3f * _scale), 1.8f * _scale, new Color("#94A3B8"));
        }

        // Chassis body (2.5D shaded trapezoid feel)
        var hullRect = new Rect2(
            basePos.X - 11f * _scale,
            basePos.Y - 11f * _scale,
            22f * _scale,
            6f * _scale);
        DrawRect(hullRect, darkHull);
        DrawRect(new Rect2(hullRect.Position, new GodotVec2(hullRect.Size.X, hullRect.Size.Y * 0.65f)), hull);
        DrawRect(hullRect, outline, filled: false, width: Math.Max(1f, 1.2f * _scale));

        // Turret dome
        DrawCircle(pivot, 6.5f * _scale, outline);
        DrawCircle(pivot, 5.4f * _scale, hull);
        DrawCircle(new GodotVec2(pivot.X - 1.2f * _scale, pivot.Y - 1.6f * _scale), 2.4f * _scale, lightHull);

        // Parachute canopy when descending
        if (tank.ParachuteDeployed)
        {
            GodotVec2 canopyCenter = WorldToScreen(tank.X, tank.Y - 29f);
            DrawLine(canopyCenter + new GodotVec2(-14f * _scale, 0), pivot, new Color("#E2E8F0"), 1.2f);
            DrawLine(canopyCenter + new GodotVec2(14f * _scale, 0), pivot, new Color("#E2E8F0"), 1.2f);
            DrawArc(canopyCenter, 15f * _scale, MathF.PI, MathF.PI * 2f, 18, new Color("#F8FAFC"), 7f * _scale);
            DrawArc(canopyCenter, 15f * _scale, MathF.PI, MathF.PI * 2f, 18, new Color("#EF4444"), 2.5f * _scale);
        }

        // Deflector shield dome
        if (tank.ShieldHp > 0)
        {
            float pulse = ReducedMotion ? 0.5f : 0.42f + 0.16f * MathF.Sin(_cloudTime * 5f);
            DrawCircle(pivot, 17.5f * _scale, new Color(0.22f, 0.74f, 0.97f, pulse * 0.25f));
            DrawArc(pivot, 17.5f * _scale, 0f, MathF.PI * 2f, 24,
                new Color(0.22f, 0.74f, 0.97f, pulse + 0.25f), Math.Max(1.5f, 2.2f * _scale));
        }

        // Active-turn chevron indicator
        if (isActive)
        {
            float bob = ReducedMotion ? 0f : MathF.Sin(_cloudTime * 6f) * 3.5f;
            GodotVec2 c = WorldToScreen(tank.X, tank.Y - 40f + bob);
            float sz = 5.5f * _scale;
            DrawColoredPolygon([
                c + new GodotVec2(-sz, -sz),
                c + new GodotVec2(sz, -sz),
                c + new GodotVec2(0f, sz * 0.7f)
            ], Palette.Accent);
        }

        // Floating compact Name + Emblem + HP bar
        int fontSize = Math.Max(10, (int)(11 * _scale));
        string label = $"{GameTheme.GetEmblemGlyph(tank.Emblem)} {tank.Name}";
        GodotVec2 labelPos = new GodotVec2(basePos.X - 30f * _scale, basePos.Y - 27f * _scale);
        DrawString(_font, labelPos + new GodotVec2(1, 1), label, HorizontalAlignment.Left, -1, fontSize, new Color(0, 0, 0, 0.85f));
        DrawString(_font, labelPos, label, HorizontalAlignment.Left, -1, fontSize,
            Palette.HighContrastMode ? new Color("#FFFFFF") : lightHull);

        float barW = 34f * _scale;
        float barH = Math.Max(3.5f, 4.5f * _scale);
        var barBg = new Rect2(basePos.X - barW * 0.5f, basePos.Y - 23f * _scale, barW, barH);
        DrawRect(barBg, new Color("#090D16"));
        float hpRatio = Math.Clamp(tank.Hp / (float)Math.Max(1, tank.MaxHp), 0f, 1f);
        Color hpCol = hpRatio > 0.55f ? new Color("#22C55E") : hpRatio > 0.25f ? new Color("#F59E0B") : new Color("#EF4444");
        DrawRect(new Rect2(barBg.Position, new GodotVec2(barW * hpRatio, barH)), hpCol);

        if (tank.ShieldHp > 0)
        {
            float shRatio = Math.Clamp(tank.ShieldHp / 100f, 0f, 1f);
            DrawRect(new Rect2(barBg.Position.X, barBg.Position.Y - 3f * _scale, barW * shRatio, 2.2f * _scale),
                new Color("#38BDF8"));
        }
    }

    private void DrawProjectile(ProjectileState p)
    {
        Color trailColor = p.Weapon switch
        {
            WeaponId.RailRifle => new Color(0.22f, 0.74f, 0.97f, 0.8f),
            WeaponId.Napalm => new Color(0.98f, 0.45f, 0.09f, 0.78f),
            WeaponId.TacticalNuke => new Color(0.75f, 0.95f, 0.35f, 0.85f),
            WeaponId.MirvCluster => new Color(0.96f, 0.62f, 0.04f, 0.78f),
            _ => new Color(0.95f, 0.95f, 0.95f, 0.55f)
        };

        for (int i = 1; i < p.Trail.Count; i++)
        {
            float f = i / (float)p.Trail.Count;
            Color c = new Color(trailColor.R, trailColor.G, trailColor.B, trailColor.A * f);
            DrawLine(WorldToScreen(p.Trail[i - 1].X, p.Trail[i - 1].Y),
                WorldToScreen(p.Trail[i].X, p.Trail[i].Y), c, Math.Max(1.2f, 2.6f * f * _scale));
        }

        GodotVec2 pos = WorldToScreen(p.X, p.Y);
        float r = p.Weapon == WeaponId.TacticalNuke ? 5.2f : p.Weapon == WeaponId.HeavyMortar ? 4.4f : 3.2f;
        DrawCircle(pos, r * 1.6f * _scale, new Color(trailColor.R, trailColor.G, trailColor.B, 0.35f));
        DrawCircle(pos, r * _scale, new Color("#FEF08A"));
    }

    private void DrawNapalmParticle(NapalmParticle n)
    {
        float lifeRatio = Math.Clamp(1f - n.Life / n.MaxLife, 0f, 1f);
        GodotVec2 pos = WorldToScreen(n.X, n.Y);
        DrawCircle(pos, (2.6f + lifeRatio * 2.5f) * _scale, new Color(0.94f, 0.27f, 0.08f, 0.75f * lifeRatio));
        DrawCircle(pos + new GodotVec2(0, -1.5f * _scale), (1.8f + lifeRatio * 1.4f) * _scale,
            new Color(0.99f, 0.85f, 0.25f, 0.85f * lifeRatio));
    }

    private void DrawLaserBeam(LaserBeamEffect beam)
    {
        float alpha = Math.Clamp(1f - (beam.Age / beam.Duration), 0f, 1f);
        GodotVec2 p1 = WorldToScreen(beam.X1, beam.Y1);
        GodotVec2 p2 = WorldToScreen(beam.X2, beam.Y2);
        DrawLine(p1, p2, new Color(0.94f, 0.27f, 0.27f, alpha * 0.45f), 11f * _scale);
        DrawLine(p1, p2, new Color(0.99f, 0.55f, 0.55f, alpha * 0.85f), 5f * _scale);
        DrawLine(p1, p2, new Color(1f, 1f, 1f, alpha), 2f * _scale);
    }

    private void DrawExplosion(ExplosionEffect exp)
    {
        float t = Math.Clamp(exp.Age / exp.Duration, 0f, 1f);
        float inv = 1f - t;
        GodotVec2 center = WorldToScreen(exp.X, exp.Y);
        float r = exp.Radius * (0.35f + 0.78f * MathF.Sin(t * MathF.PI * 0.65f)) * _scale;

        if (exp.Weapon == WeaponId.TacticalNuke)
        {
            DrawCircle(center, r * 1.15f, new Color(0.95f, 0.98f, 0.55f, inv * 0.35f));
            DrawArc(center, exp.Radius * t * 1.6f * _scale, 0f, MathF.PI * 2f, 36,
                new Color(1f, 1f, 1f, inv * 0.75f), Math.Max(2f, 4f * _scale * inv));
        }

        DrawCircle(center, r, new Color(0.94f, 0.27f, 0.08f, inv * 0.62f));
        DrawCircle(center, r * 0.72f, new Color(0.98f, 0.57f, 0.14f, inv * 0.82f));
        DrawCircle(center, r * 0.40f, new Color(1f, 0.96f, 0.72f, inv * 0.95f));
    }

    private GodotVec2 WorldToScreen(float wx, float wy) =>
        new(_worldRect.Position.X + wx * _scale, _worldRect.Position.Y + wy * _scale);
}
