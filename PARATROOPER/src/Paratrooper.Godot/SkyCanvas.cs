using System;
using System.Collections.Generic;
using Godot;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Paratrooper.GodotUi;

public partial class SkyCanvas : Control
{
    private readonly struct VisualParticle
    {
        public GodotVec2 Pos { get; init; }
        public GodotVec2 Vel { get; init; }
        public Color Color { get; init; }
        public float Age { get; init; }
        public float Life { get; init; }
        public float Radius { get; init; }
        public bool IsSmoke { get; init; }
    }

    private const int MaxParticles = 140;

    private readonly SkyVisuals _visuals = new();
    private readonly Random _fxRng = new(1982);
    private readonly List<VisualParticle> _particles = new(MaxParticles);
    private readonly Dictionary<int, GodotVec2> _prevBulletPositions = new();
    private readonly HashSet<int> _seenExplosionIds = new();
    private readonly HashSet<int> _activeBulletIdsBuffer = new();

    private ParatrooperPalette _palette = GameTheme.CgaClasico1982;
    private ParatrooperSnapshot? _snapshot;
    private float _uiScale = 1.0f;
    private bool _reducedMotion;
    private bool _useMouseAim = true;
    private double _animTime;
    private double _lastElapsedSeconds = -1.0;

    // Purely visual turret recoil & muzzle flash state
    private float _barrelRecoil;
    private float _muzzleFlashTimer;
    private double _muzzleFlashAngleDeg;
    private bool _muzzleFlashDouble;
    private bool _muzzleFlashFlak;

    public Rect2 BoardRect { get; private set; } = new(0, 0, 960, 600);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        FocusMode = FocusModeEnum.None;
    }

    public void ApplyPalette(ParatrooperPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void SetUiScale(float scale)
    {
        _uiScale = Mathf.Clamp(scale, 1.0f, 2.0f);
        QueueRedraw();
    }

    public void SetReducedMotion(bool reduced)
    {
        _reducedMotion = reduced;
        if (reduced)
        {
            _particles.Clear();
            _barrelRecoil = 0f;
        }
        QueueRedraw();
    }

    public void SetUseMouseAim(bool useMouse)
    {
        _useMouseAim = useMouse;
        QueueRedraw();
    }

    public void UpdateSnapshot(ParatrooperSnapshot snapshot, double dt)
    {
        float fdt = (float)Math.Clamp(dt, 0.0, 0.05);

        // Reset FX trackers on new match restart
        if (_lastElapsedSeconds >= 0.0 && snapshot.ElapsedSeconds + 0.1 < _lastElapsedSeconds)
        {
            _particles.Clear();
            _prevBulletPositions.Clear();
            _seenExplosionIds.Clear();
            _barrelRecoil = 0f;
            _muzzleFlashTimer = 0f;
        }
        _lastElapsedSeconds = snapshot.ElapsedSeconds;

        // Detect newly fired bullets for visual recoil kick & muzzle flash bloom
        _activeBulletIdsBuffer.Clear();
        bool sawNewBullet = false;
        foreach (Bullet b in snapshot.Bullets)
        {
            _activeBulletIdsBuffer.Add(b.Id);
            if (!_prevBulletPositions.ContainsKey(b.Id))
            {
                sawNewBullet = true;
                _muzzleFlashFlak = b.IsFlak;
            }
        }
        if (sawNewBullet)
        {
            _muzzleFlashTimer = _reducedMotion ? 0.045f : 0.09f;
            _muzzleFlashAngleDeg = snapshot.BarrelAngleDegrees;
            _muzzleFlashDouble = snapshot.DoubleCannonRemaining > 0.0;
            if (!_reducedMotion)
            {
                _barrelRecoil = 1.0f;
            }
        }

        // Remove expired bullet positions
        if (_prevBulletPositions.Count > 0)
        {
            var stale = new List<int>();
            foreach (int id in _prevBulletPositions.Keys)
            {
                if (!_activeBulletIdsBuffer.Contains(id))
                    stale.Add(id);
            }
            for (int i = 0; i < stale.Count; i++)
                _prevBulletPositions.Remove(stale[i]);
        }

        // Detect newly triggered explosions for persistent visual smoke/debris sparks
        foreach (ExplosionEvent ex in snapshot.Explosions)
        {
            if (_seenExplosionIds.Add(ex.Id) && !_reducedMotion)
            {
                SpawnExplosionParticles(ex);
            }
        }
        if (_seenExplosionIds.Count > 256)
        {
            _seenExplosionIds.Clear();
            foreach (ExplosionEvent ex in snapshot.Explosions)
                _seenExplosionIds.Add(ex.Id);
        }

        // Advance visual timers & particles
        _animTime += dt;
        _barrelRecoil = MathF.Max(0f, _barrelRecoil - fdt * 9.5f);
        _muzzleFlashTimer = MathF.Max(0f, _muzzleFlashTimer - fdt);

        if (!_reducedMotion)
        {
            foreach (CloudLayerItem c in _visuals.Clouds)
            {
                c.X += c.Speed * fdt;
                if (c.X > ParatrooperSession.ArenaWidth + 110f)
                    c.X = -110f;
            }
            UpdateParticles(fdt);
        }

        _snapshot = snapshot;
        QueueRedraw();

        // Update previous bullet coordinates after drawing current tick? No, keep snapshot before next call:
        // record current positions for next frame tracer line segment.
        foreach (Bullet b in snapshot.Bullets)
        {
            _prevBulletPositions[b.Id] = new GodotVec2((float)b.Position.X, (float)b.Position.Y);
        }
    }

    private void SpawnExplosionParticles(ExplosionEvent ex)
    {
        var origin = new GodotVec2((float)ex.Position.X, (float)ex.Position.Y);
        Color sparkColor = ex.Kind switch
        {
            "flak" => _palette.FlakColor,
            "shield" => _palette.ShieldColor,
            "powerup" => _palette.AccentAlt,
            "base" or "bomb" or "jet" => _palette.Danger,
            _ => _palette.Accent
        };

        int sparks = ex.Kind is "base" or "bomb" or "jet" ? 18 : 11;
        for (int i = 0; i < sparks; i++)
        {
            if (_particles.Count >= MaxParticles)
                _particles.RemoveAt(0);

            float ang = (float)(_fxRng.NextDouble() * Math.PI * 2.0);
            float spd = 55f + (float)_fxRng.NextDouble() * 195f;
            _particles.Add(new VisualParticle
            {
                Pos = origin,
                Vel = new GodotVec2(MathF.Cos(ang) * spd, MathF.Sin(ang) * spd - 20f),
                Color = _fxRng.NextDouble() > 0.35 ? sparkColor : _palette.Text,
                Age = 0f,
                Life = 0.28f + (float)_fxRng.NextDouble() * 0.42f,
                Radius = 1.6f + (float)_fxRng.NextDouble() * 2.0f,
                IsSmoke = false
            });
        }

        // Persistent rising smoke puffs
        int smoke = ex.Kind is "base" or "bomb" or "jet" or "flak" ? 6 : 3;
        for (int i = 0; i < smoke; i++)
        {
            if (_particles.Count >= MaxParticles)
                _particles.RemoveAt(0);

            float spreadX = ((float)_fxRng.NextDouble() - 0.5f) * 28f;
            float spreadY = ((float)_fxRng.NextDouble() - 0.5f) * 18f;
            _particles.Add(new VisualParticle
            {
                Pos = origin + new GodotVec2(spreadX, spreadY),
                Vel = new GodotVec2(((float)_fxRng.NextDouble() - 0.5f) * 22f, -18f - (float)_fxRng.NextDouble() * 28f),
                Color = _palette.SurfaceAlt.Lerp(_palette.TextMuted, 0.25f),
                Age = 0f,
                Life = 0.75f + (float)_fxRng.NextDouble() * 0.70f,
                Radius = 8f + (float)_fxRng.NextDouble() * 11f,
                IsSmoke = true
            });
        }
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            float age = p.Age + dt;
            if (age >= p.Life)
            {
                _particles.RemoveAt(i);
                continue;
            }

            if (p.IsSmoke)
            {
                _particles[i] = new VisualParticle
                {
                    Pos = p.Pos + p.Vel * dt,
                    Vel = p.Vel * MathF.Pow(0.65f, dt),
                    Color = p.Color,
                    Age = age,
                    Life = p.Life,
                    Radius = p.Radius + dt * 14f,
                    IsSmoke = true
                };
            }
            else
            {
                _particles[i] = new VisualParticle
                {
                    Pos = p.Pos + p.Vel * dt,
                    Vel = p.Vel * MathF.Pow(0.32f, dt) + new GodotVec2(0f, 165f * dt),
                    Color = p.Color,
                    Age = age,
                    Life = p.Life,
                    Radius = p.Radius,
                    IsSmoke = false
                };
            }
        }
    }

    public double ScreenToAimAngleDegrees(GodotVec2 localPos)
    {
        if (BoardRect.Size.X <= 1f || BoardRect.Size.Y <= 1f)
            return 0.0;

        float scaleX = (float)ParatrooperSession.ArenaWidth / BoardRect.Size.X;
        float scaleY = (float)ParatrooperSession.ArenaHeight / BoardRect.Size.Y;
        float worldX = (localPos.X - BoardRect.Position.X) * scaleX;
        float worldY = (localPos.Y - BoardRect.Position.Y) * scaleY;

        double dx = worldX - ParatrooperSession.TurretPivotX;
        double dy = ParatrooperSession.TurretPivotY - worldY;
        if (dy < 8.0) dy = 8.0;

        double angleRad = Math.Atan2(dx, dy);
        double angleDeg = angleRad * (180.0 / Math.PI);
        return Math.Clamp(angleDeg, ParatrooperSession.MinBarrelAngle, ParatrooperSession.MaxBarrelAngle);
    }

    private GodotVec2 ToScreen(double worldX, double worldY)
    {
        float sx = BoardRect.Size.X / (float)ParatrooperSession.ArenaWidth;
        float sy = BoardRect.Size.Y / (float)ParatrooperSession.ArenaHeight;
        return new GodotVec2(
            BoardRect.Position.X + ((float)worldX * sx),
            BoardRect.Position.Y + ((float)worldY * sy));
    }

    private float ScaleLen(double worldLen)
    {
        return (float)worldLen * (BoardRect.Size.X / (float)ParatrooperSession.ArenaWidth);
    }

    private void DrawGlow(GodotVec2 center, float radius, Color color)
    {
        if (color.A <= 0.005f || radius <= 1f) return;
        var tex = _visuals.GetGlowTexture();
        DrawTextureRect(tex, new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f), false, color);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg, filled: true);

        float aspect = (float)(ParatrooperSession.ArenaWidth / ParatrooperSession.ArenaHeight);
        float margin = 12f;
        float availW = Math.Max(64f, Size.X - (margin * 2f));
        float availH = Math.Max(64f, Size.Y - (margin * 2f));
        float boardW = availW;
        float boardH = boardW / aspect;
        if (boardH > availH)
        {
            boardH = availH;
            boardW = boardH * aspect;
        }

        float offsetX = (Size.X - boardW) * 0.5f;
        float offsetY = (Size.Y - boardH) * 0.5f;
        BoardRect = new Rect2(offsetX, offsetY, boardW, boardH);

        ParatrooperSnapshot? snap = _snapshot;
        SkyCycle sky = snap?.Sky ?? SkyCycle.Dia;
        bool hc = _palette.Id == ParatrooperPaletteId.AltoContraste;
        bool isNightOrRadar = sky == SkyCycle.NocheRadar || _palette.Id == ParatrooperPaletteId.RadarNocturnoP31;

        // 1. Procedural smooth atmospheric sky texture
        var skyTex = _visuals.GetSkyTexture(_palette, sky);
        DrawTextureRect(skyTex, BoardRect, tile: false);

        // 2. Twinkling stars
        DrawStars(sky, hc);

        // 3. Night/Radar searchlight beams & phosphor range rings
        if (isNightOrRadar)
        {
            DrawRadarAndSearchlights(hc);
        }

        // 4. Parallax background layers (clouds, distant mountains, midground skyline)
        if (!hc)
        {
            DrawClouds(sky);
        }
        DrawParallaxHorizons(sky, hc);

        // 5. Armored concrete bunker ground texture & sandbag parapets
        DrawBunkerGround(hc);

        if (snap != null)
        {
            DrawPowerUps(snap, hc);
            DrawHelicopters(snap, hc);
            DrawJets(snap, hc);
            DrawParatroopers(snap, hc);
            DrawLandedAndPyramid(snap);
            DrawBombs(snap, hc);
            DrawBullets(snap, hc);
            DrawVisualParticles(isSmokePass: true);
            DrawTurret(snap, hc);
            DrawExplosions(snap, hc);
            DrawVisualParticles(isSmokePass: false);
            DrawArenaHud(snap);
        }

        // Crisp border around arena
        DrawRect(BoardRect, _palette.Border, filled: false, width: 2f);
    }

    private void DrawStars(SkyCycle sky, bool hc)
    {
        float baseAlpha = sky == SkyCycle.Dia ? 0.22f : sky == SkyCycle.Atardecer ? 0.48f : 0.82f;
        if (hc) baseAlpha *= 0.65f;

        for (int i = 0; i < _visuals.Stars.Count; i++)
        {
            GodotVec2 s = _visuals.Stars[i];
            float twinkle = _reducedMotion ? 1f : (0.62f + 0.38f * Mathf.Sin((float)_animTime * (1.4f + (i % 5) * 0.4f) + i * 1.9f));
            float r = ScaleLen(i % 7 == 0 ? 1.9 : 1.3);
            DrawCircle(ToScreen(s.X, s.Y), r, new Color(1f, 1f, 1f, baseAlpha * twinkle));
        }
    }

    private void DrawRadarAndSearchlights(bool hc)
    {
        GodotVec2 radarOrigin = ToScreen(ParatrooperSession.TurretPivotX, ParatrooperSession.TurretPivotY);
        float ringAlpha = hc ? 0.14f : 0.17f;
        Color ringColor = new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, ringAlpha);
        for (int r = 1; r <= 4; r++)
        {
            DrawArc(radarOrigin, ScaleLen(r * 135.0), Mathf.Pi, Mathf.Tau, 56, ringColor, 1.2f);
        }

        // Sweep line
        if (!_reducedMotion)
        {
            double sweepAngle = Mathf.Pi + ((_animTime * 0.85) % Mathf.Pi);
            GodotVec2 sweepEnd = radarOrigin + new GodotVec2(Mathf.Cos((float)sweepAngle), Mathf.Sin((float)sweepAngle)) * ScaleLen(540.0);
            DrawLine(radarOrigin, sweepEnd, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.26f), 2f);
        }

        // Two sweeping translucent anti-aircraft searchlight cones
        if (hc) return;

        float sweep1 = _reducedMotion ? -0.34f : -0.30f + Mathf.Sin((float)_animTime * 0.65f) * 0.38f;
        float sweep2 = _reducedMotion ? 0.32f : 0.26f + Mathf.Cos((float)_animTime * 0.52f + 1.1f) * 0.42f;
        Color beamCol = _palette.Id == ParatrooperPaletteId.RadarNocturnoP31
            ? _palette.Accent
            : _palette.Accent.Lerp(_palette.Text, 0.62f);

        DrawSearchlightBeam(new GodotVec2(126f, (float)ParatrooperSession.GroundY - 8f), sweep1, beamCol);
        DrawSearchlightBeam(new GodotVec2(834f, (float)ParatrooperSession.GroundY - 8f), sweep2, beamCol);
    }

    private void DrawSearchlightBeam(GodotVec2 worldBase, float tiltRad, Color tint)
    {
        GodotVec2 baseScreen = ToScreen(worldBase.X, worldBase.Y);
        float len = 640f;
        float halfOuter = 0.135f;
        float halfInner = 0.052f;
        float centerAng = -Mathf.Pi * 0.5f + tiltRad;

        var outerPts = new[]
        {
            baseScreen,
            ToScreen(worldBase.X + MathF.Cos(centerAng - halfOuter) * len, worldBase.Y + MathF.Sin(centerAng - halfOuter) * len),
            ToScreen(worldBase.X + MathF.Cos(centerAng + halfOuter) * len, worldBase.Y + MathF.Sin(centerAng + halfOuter) * len)
        };
        var innerPts = new[]
        {
            baseScreen,
            ToScreen(worldBase.X + MathF.Cos(centerAng - halfInner) * len, worldBase.Y + MathF.Sin(centerAng - halfInner) * len),
            ToScreen(worldBase.X + MathF.Cos(centerAng + halfInner) * len, worldBase.Y + MathF.Sin(centerAng + halfInner) * len)
        };

        DrawColoredPolygon(outerPts, new Color(tint, 0.06f));
        DrawColoredPolygon(innerPts, new Color(tint, 0.08f));
        DrawGlow(baseScreen, ScaleLen(22.0), new Color(tint, 0.34f));
    }

    private void DrawClouds(SkyCycle sky)
    {
        Color cloudTint = sky switch
        {
            SkyCycle.Atardecer => _palette.AccentAlt.Lerp(_palette.Text, 0.35f),
            SkyCycle.NocheRadar => _palette.SurfaceAlt.Lightened(0.18f),
            _ => _palette.Text.Lerp(_palette.Accent, 0.15f)
        };

        foreach (CloudLayerItem cl in _visuals.Clouds)
        {
            float alpha = cl.Alpha * (sky == SkyCycle.NocheRadar ? 0.55f : 1.0f);
            Color col = new Color(cloudTint, alpha);
            GodotVec2 p = ToScreen(cl.X, cl.Y);
            float s = ScaleLen(cl.Scale);

            // Soft multi-puff cloud cluster
            DrawCircle(p + new GodotVec2(-28f * s, 4f * s), 16f * s, col);
            DrawCircle(p + new GodotVec2(-8f * s, -6f * s), 22f * s, col);
            DrawCircle(p + new GodotVec2(18f * s, -2f * s), 19f * s, col);
            DrawCircle(p + new GodotVec2(38f * s, 6f * s), 13f * s, col);
        }
    }

    private void DrawParallaxHorizons(SkyCycle sky, bool hc)
    {
        (Color _, Color skyBottom) = _palette.GetSkyColors(sky);
        Color mountainCol = hc
            ? _palette.Surface.Darkened(0.2f)
            : skyBottom.Lerp(_palette.Ground, 0.38f).Darkened(0.25f);
        Color skylineCol = hc
            ? _palette.Surface
            : skyBottom.Lerp(_palette.Bg, 0.58f).Darkened(0.20f);

        // Distant mountain ridge polygon
        var ridge = _visuals.MountainRidge;
        var poly = new GodotVec2[ridge.Count + 2];
        for (int i = 0; i < ridge.Count; i++)
            poly[i] = ToScreen(ridge[i].X, ridge[i].Y);
        poly[ridge.Count] = ToScreen(ParatrooperSession.ArenaWidth, ParatrooperSession.GroundY);
        poly[ridge.Count + 1] = ToScreen(0, ParatrooperSession.GroundY);
        DrawColoredPolygon(poly, mountainCol);

        // Subtle atmospheric rim on mountain peaks
        if (!hc)
        {
            var ridgePts = new GodotVec2[ridge.Count];
            for (int i = 0; i < ridge.Count; i++) ridgePts[i] = poly[i];
            DrawPolyline(ridgePts, new Color(_palette.Accent, 0.14f), 1.2f, true);
        }

        // Midground city/base skyline blocks
        foreach (Rect2 b in _visuals.SkylineBlocks)
        {
            var tl = ToScreen(b.Position.X, b.Position.Y);
            var br = ToScreen(b.End.X, b.End.Y);
            DrawRect(new Rect2(tl, br - tl), skylineCol, filled: true);
        }

        // Comms antennas & aviation beacon lights
        foreach (GodotVec2 tip in _visuals.AntennaPositions)
        {
            var top = ToScreen(tip.X, tip.Y);
            var bot = ToScreen(tip.X, tip.Y + 26f);
            DrawLine(top, bot, skylineCol, 1.5f);
            if (!hc)
            {
                float blink = _reducedMotion ? 0.65f : (0.35f + 0.65f * Mathf.Max(0f, Mathf.Sin((float)_animTime * 2.8f + tip.X)));
                DrawCircle(top, ScaleLen(2.0), new Color(_palette.Danger, blink * 0.85f));
            }
        }

        // Tiny lit windows in Dusk / Night cycles
        if (!hc && sky != SkyCycle.Dia)
        {
            Color winCol = sky == SkyCycle.Atardecer
                ? new Color(_palette.FlakColor, 0.42f)
                : new Color(_palette.Accent, 0.30f);
            foreach (GodotVec2 w in _visuals.Windows)
            {
                var wp = ToScreen(w.X, w.Y);
                DrawRect(new Rect2(wp, new GodotVec2(ScaleLen(2.5), ScaleLen(3.5))), winCol, filled: true);
            }
        }
    }

    private void DrawBunkerGround(bool hc)
    {
        GodotVec2 groundTL = ToScreen(0, ParatrooperSession.GroundY);
        float groundH = BoardRect.Position.Y + BoardRect.Size.Y - groundTL.Y;
        var groundRect = new Rect2(groundTL.X, groundTL.Y, BoardRect.Size.X, groundH);

        // Cached concrete bunker slab texture
        var groundTex = _visuals.GetGroundTexture(_palette);
        DrawTextureRect(groundTex, groundRect, tile: false);

        // Sandbag parapet stacks flanking the central turret apron
        DrawSandbagCluster(ParatrooperSession.TurretPivotX - ParatrooperSession.TurretBaseHalfWidth - 36.0, ParatrooperSession.GroundY, hc);
        DrawSandbagCluster(ParatrooperSession.TurretPivotX + ParatrooperSession.TurretBaseHalfWidth + 6.0, ParatrooperSession.GroundY, hc);

        // Armored lip line
        DrawLine(ToScreen(0, ParatrooperSession.GroundY), ToScreen(ParatrooperSession.ArenaWidth, ParatrooperSession.GroundY), _palette.GroundLine, 2.5f);
        if (!hc)
        {
            DrawLine(ToScreen(0, ParatrooperSession.GroundY + 2.5), ToScreen(ParatrooperSession.ArenaWidth, ParatrooperSession.GroundY + 2.5), new Color(1f, 1f, 1f, 0.16f), 1.0f);
        }
    }

    private void DrawSandbagCluster(double startX, double groundY, bool hc)
    {
        Color bagBase = hc ? _palette.SurfaceAlt : _palette.Ground.Lerp(_palette.TextMuted, 0.28f);
        Color bagHi = bagBase.Lightened(0.18f);
        Color bagLine = bagBase.Darkened(0.45f);

        // Bottom row (3 bags) + top row (2 bags)
        for (int row = 0; row < 2; row++)
        {
            int count = row == 0 ? 3 : 2;
            double offsetX = row == 0 ? 0.0 : 5.5;
            double y = groundY - 4.0 - row * 5.2;
            for (int i = 0; i < count; i++)
            {
                GodotVec2 center = ToScreen(startX + offsetX + i * 10.5 + 5.0, y);
                float rx = ScaleLen(5.4);
                float ry = ScaleLen(3.1);
                var bagPts = new GodotVec2[8];
                for (int k = 0; k < 8; k++)
                {
                    float a = k * (Mathf.Tau / 8f);
                    bagPts[k] = center + new GodotVec2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry);
                }
                DrawColoredPolygon(bagPts, bagBase);
                DrawLine(center + new GodotVec2(-rx * 0.5f, -ry * 0.45f), center + new GodotVec2(rx * 0.5f, -ry * 0.45f), bagHi, 1.0f);
                DrawPolyline(new[] { bagPts[0], bagPts[1], bagPts[2], bagPts[3], bagPts[4], bagPts[5], bagPts[6], bagPts[7], bagPts[0] }, bagLine, 1.0f);
            }
        }
    }

    private void DrawTurret(ParatrooperSnapshot snap, bool hc)
    {
        GodotVec2 pivot = ToScreen(snap.TurretPivot.X, snap.TurretPivot.Y);
        float halfW = ScaleLen(ParatrooperSession.TurretBaseHalfWidth);
        float baseH = ScaleLen(24.0);
        GodotVec2 baseBottomLeft = ToScreen(snap.TurretPivot.X - ParatrooperSession.TurretBaseHalfWidth, snap.GroundY);
        GodotVec2 baseBottomRight = ToScreen(snap.TurretPivot.X + ParatrooperSession.TurretBaseHalfWidth, snap.GroundY);

        // Sloped armored bunker casemate polygon
        float topInset = halfW * 0.24f;
        var casemate = new[]
        {
            new GodotVec2(baseBottomLeft.X - ScaleLen(6.0), baseBottomLeft.Y + ScaleLen(2.0)),
            new GodotVec2(baseBottomLeft.X + topInset, baseBottomLeft.Y - baseH),
            new GodotVec2(baseBottomRight.X - topInset, baseBottomRight.Y - baseH),
            new GodotVec2(baseBottomRight.X + ScaleLen(6.0), baseBottomRight.Y + ScaleLen(2.0))
        };

        if (snap.Lives <= 0 || snap.Phase == GamePhase.GameOver)
        {
            // Destroyed scorched bunker turret
            DrawColoredPolygon(casemate, _palette.Surface.Darkened(0.25f));
            DrawPolyline(new[] { casemate[0], casemate[1], casemate[2], casemate[3] }, _palette.Danger, 2.0f);
            DrawLine(casemate[1] + new GodotVec2(halfW * 0.2f, 0f), casemate[1] + new GodotVec2(halfW * 0.45f, baseH * 0.65f), _palette.Danger, 2.2f);
            DrawLine(casemate[2] - new GodotVec2(halfW * 0.22f, 0f), casemate[2] - new GodotVec2(halfW * 0.40f, -baseH * 0.72f), _palette.Danger, 2.2f);

            // Broken barrels
            DrawLine(pivot + new GodotVec2(-ScaleLen(8.0), ScaleLen(2.0)), pivot + new GodotVec2(-ScaleLen(32.0), ScaleLen(12.0)), _palette.Danger, ScaleLen(6.0), true);
            DrawLine(pivot + new GodotVec2(ScaleLen(6.0), ScaleLen(3.0)), pivot + new GodotVec2(ScaleLen(26.0), ScaleLen(13.0)), _palette.TextMuted, ScaleLen(5.0), true);

            // Glowing ember & smoke
            if (!hc)
                DrawGlow(pivot + new GodotVec2(0f, -ScaleLen(4.0)), ScaleLen(26.0), new Color(_palette.Danger, 0.35f));
            DrawCircle(pivot + new GodotVec2(0f, -ScaleLen(6.0)), ScaleLen(14.0), new Color(_palette.Danger, 0.28f));
            DrawCircle(pivot + new GodotVec2(0f, -ScaleLen(18.0)), ScaleLen(10.0), new Color(_palette.TextMuted, 0.26f));
            return;
        }

        // Aim guide dashed ray
        Vec2 dir = Vec2.FromAngleDegrees(snap.BarrelAngleDegrees);
        GodotVec2 guideStart = ToScreen(snap.TurretPivot.X + (dir.X * 38.0), snap.TurretPivot.Y + (dir.Y * 38.0));
        GodotVec2 guideEnd = ToScreen(snap.TurretPivot.X + (dir.X * 155.0), snap.TurretPivot.Y + (dir.Y * 155.0));
        Color guideCol = new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, _useMouseAim ? 0.34f : 0.24f);
        DrawDashedLine(guideStart, guideEnd, guideCol, 1.4f, 8f);

        // Barrel(s) with recoil kick
        float recoilOffset = _reducedMotion ? 0f : ScaleLen(_barrelRecoil * 7.5);
        float barrelLen = ScaleLen(ParatrooperSession.BarrelLength) - recoilOffset;
        GodotVec2 dirScreen = new GodotVec2((float)dir.X, (float)dir.Y);
        GodotVec2 perp = new GodotVec2(-dirScreen.Y, dirScreen.X) * ScaleLen(6.5);
        Color barrelCore = snap.FlakRemaining > 0.0 ? _palette.FlakColor : _palette.Turret;

        if (snap.DoubleCannonRemaining > 0.0)
        {
            DrawSingleBarrel(pivot + perp, dirScreen, barrelLen, _palette.AccentAlt, hc);
            DrawSingleBarrel(pivot - perp, dirScreen, barrelLen, _palette.AccentAlt, hc);
        }
        else
        {
            DrawSingleBarrel(pivot, dirScreen, barrelLen, barrelCore, hc);
        }

        // Muzzle flash bloom
        if (_muzzleFlashTimer > 0f)
        {
            float mfFrac = _muzzleFlashTimer / (_reducedMotion ? 0.045f : 0.09f);
            Vec2 fdir = Vec2.FromAngleDegrees(_muzzleFlashAngleDeg);
            var fdirScreen = new GodotVec2((float)fdir.X, (float)fdir.Y);
            var fperp = new GodotVec2(-fdirScreen.Y, fdirScreen.X) * ScaleLen(6.5);
            Color flashCol = _muzzleFlashFlak ? _palette.FlakColor : _palette.BulletColor;

            if (_muzzleFlashDouble)
            {
                DrawMuzzleFlash(pivot + fperp + fdirScreen * (barrelLen + ScaleLen(3.0)), fdirScreen, mfFrac, flashCol, hc);
                DrawMuzzleFlash(pivot - fperp + fdirScreen * (barrelLen + ScaleLen(3.0)), fdirScreen, mfFrac, flashCol, hc);
            }
            else
            {
                DrawMuzzleFlash(pivot + fdirScreen * (barrelLen + ScaleLen(3.0)), fdirScreen, mfFrac, flashCol, hc);
            }
        }

        // Sloped armored bunker base
        DrawColoredPolygon(casemate, _palette.SurfaceAlt);
        if (!hc)
        {
            // Darker lower shadow band + light top bevel
            var bevel = new[] { casemate[1], casemate[2] };
            DrawLine(bevel[0], bevel[1], _palette.Text.Lerp(_palette.TurretAccent, 0.5f), 2.0f);
            // Embrasure slit
            GodotVec2 slitCenter = new GodotVec2(pivot.X, baseBottomLeft.Y - baseH * 0.42f);
            DrawRect(new Rect2(slitCenter.X - halfW * 0.36f, slitCenter.Y - ScaleLen(2.5), halfW * 0.72f, ScaleLen(5.0)), _palette.Bg, filled: true);
            DrawLine(new GodotVec2(slitCenter.X - halfW * 0.34f, slitCenter.Y), new GodotVec2(slitCenter.X + halfW * 0.34f, slitCenter.Y), new Color(_palette.Accent, 0.38f), 1.4f);
        }
        DrawPolyline(new[] { casemate[0], casemate[1], casemate[2], casemate[3] }, _palette.TurretAccent, 2.0f, true);

        // Armor rivets along bunker apron
        for (int i = -2; i <= 2; i++)
        {
            GodotVec2 riv = new GodotVec2(pivot.X + i * ScaleLen(12.0), baseBottomLeft.Y - ScaleLen(5.0));
            DrawCircle(riv, ScaleLen(1.4), _palette.TurretAccent.Darkened(0.2f));
        }

        // Sculpted cupola dome
        float domeR = ScaleLen(15.0);
        DrawCircle(pivot, domeR + ScaleLen(1.5), _palette.Bg.Lerp(_palette.Turret, 0.25f));
        DrawCircle(pivot, domeR, _palette.Turret.Darkened(hc ? 0f : 0.22f));
        DrawArc(pivot, domeR, Mathf.Pi, Mathf.Tau, 24, _palette.TurretAccent, 1.8f);
        DrawCircle(pivot + new GodotVec2(-domeR * 0.28f, -domeR * 0.30f), domeR * 0.42f, _palette.Turret.Lightened(hc ? 0f : 0.28f));
        DrawCircle(pivot, ScaleLen(4.5), _palette.Bg);
        DrawCircle(pivot, ScaleLen(2.2), _palette.Accent);

        // Shield forcefield ring if active
        if (snap.HasShield)
        {
            float pulse = _reducedMotion ? 1.0f : (0.88f + (0.12f * Mathf.Sin((float)_animTime * 6f)));
            float sr = ScaleLen(36.0 * pulse);
            if (!hc)
                DrawGlow(pivot, sr * 1.35f, new Color(_palette.ShieldColor, 0.18f));
            DrawArc(pivot, sr, 0f, Mathf.Tau, 36, _palette.ShieldColor, 2.6f);
            DrawArc(pivot, sr * 0.86f, 0f, Mathf.Tau, 28, new Color(_palette.ShieldColor, 0.42f), 1.4f);
        }
    }

    private void DrawSingleBarrel(GodotVec2 start, GodotVec2 dir, float length, Color coreColor, bool hc)
    {
        GodotVec2 end = start + dir * length;
        GodotVec2 perp = new GodotVec2(-dir.Y, dir.X);

        // Dark outer mantle
        DrawLine(start, end, _palette.Bg.Lerp(coreColor, 0.25f), ScaleLen(8.6), true);
        // Main steel tube
        DrawLine(start, end, coreColor, ScaleLen(5.4), true);
        // Specular highlight ridge
        if (!hc)
        {
            DrawLine(start - perp * ScaleLen(1.4), end - perp * ScaleLen(1.4), new Color(1f, 1f, 1f, 0.52f), ScaleLen(1.5), true);
        }

        // Breech collar & rivets
        GodotVec2 collar = start + dir * ScaleLen(18.0);
        DrawLine(collar - perp * ScaleLen(5.5), collar + perp * ScaleLen(5.5), _palette.TurretAccent, ScaleLen(3.6), true);
        // Flared muzzle brake
        GodotVec2 brake = end - dir * ScaleLen(4.0);
        DrawLine(brake - perp * ScaleLen(5.0), brake + perp * ScaleLen(5.0), _palette.TurretAccent, ScaleLen(4.2), true);
    }

    private void DrawMuzzleFlash(GodotVec2 tip, GodotVec2 dir, float frac, Color tint, bool hc)
    {
        float radius = ScaleLen(16.0 + 18.0 * frac);
        if (!hc)
            DrawGlow(tip + dir * ScaleLen(6.0), radius * 1.45f, new Color(tint, frac * 0.72f));

        GodotVec2 perp = new GodotVec2(-dir.Y, dir.X);
        var spikePts = new[]
        {
            tip + dir * (radius * 1.15f),
            tip + perp * (radius * 0.35f),
            tip - dir * (radius * 0.25f),
            tip - perp * (radius * 0.35f)
        };
        DrawColoredPolygon(spikePts, new Color(tint, frac * 0.92f));
        DrawCircle(tip + dir * ScaleLen(3.0), ScaleLen(6.5 * frac + 2.0), new Color(1f, 1f, 1f, frac));
    }

    private void DrawHelicopters(ParatrooperSnapshot snap, bool hc)
    {
        foreach (Helicopter h in snap.Helicopters)
        {
            GodotVec2 c = ToScreen(h.Position.X, h.Position.Y);
            float dir = h.Direction;
            float rx = ScaleLen(20.0);
            float ry = ScaleLen(10.5);

            // Tail boom tapered
            GodotVec2 tailBaseTop = c + new GodotVec2(-dir * rx * 0.6f, -ry * 0.45f);
            GodotVec2 tailBaseBot = c + new GodotVec2(-dir * rx * 0.6f, ry * 0.35f);
            GodotVec2 tailEnd = c + new GodotVec2(-dir * ScaleLen(36.0), -ScaleLen(2.5));
            DrawColoredPolygon(new[] { tailBaseTop, tailEnd + new GodotVec2(0f, -ScaleLen(2.2)), tailEnd + new GodotVec2(0f, ScaleLen(2.0)), tailBaseBot }, _palette.HelicopterColor.Darkened(hc ? 0f : 0.14f));

            // Tail vertical stabilizer fin
            var fin = new[]
            {
                tailEnd + new GodotVec2(dir * ScaleLen(4.0), -ScaleLen(1.0)),
                tailEnd + new GodotVec2(-dir * ScaleLen(3.0), -ScaleLen(11.0)),
                tailEnd + new GodotVec2(-dir * ScaleLen(5.0), ScaleLen(1.5))
            };
            DrawColoredPolygon(fin, _palette.HelicopterColor.Darkened(hc ? 0f : 0.22f));

            // Tail rotor motion-blur disc + blades
            if (!hc)
                DrawCircle(tailEnd, ScaleLen(7.2), new Color(_palette.AccentAlt, 0.22f));
            float tailSpan = ScaleLen(7.5) * (_reducedMotion ? 1f : (0.35f + 0.65f * Mathf.Abs(Mathf.Sin((float)h.RotorPhase * 1.4f))));
            DrawLine(tailEnd + new GodotVec2(0f, -tailSpan), tailEnd + new GodotVec2(0f, tailSpan), _palette.AccentAlt, 2.0f, true);

            // Shaded landing skids
            float skidY = c.Y + ry + ScaleLen(5.0);
            DrawLine(new GodotVec2(c.X - ScaleLen(10.0), c.Y + ry * 0.7f), new GodotVec2(c.X - ScaleLen(9.0), skidY), _palette.TextMuted, 1.8f);
            DrawLine(new GodotVec2(c.X + ScaleLen(9.0), c.Y + ry * 0.7f), new GodotVec2(c.X + ScaleLen(8.0), skidY), _palette.TextMuted, 1.8f);
            DrawLine(new GodotVec2(c.X - ScaleLen(16.0), skidY), new GodotVec2(c.X + ScaleLen(17.0), skidY), _palette.TextMuted.Darkened(0.2f), 2.5f, true);
            DrawLine(new GodotVec2(c.X + dir * ScaleLen(16.0), skidY), new GodotVec2(c.X + dir * ScaleLen(20.0), skidY - ScaleLen(3.0)), _palette.TextMuted, 2.0f, true);

            // 2.5D shaded fuselage (underbelly -> main hull -> dorsal highlight)
            Color hullDark = _palette.HelicopterColor.Darkened(hc ? 0f : 0.28f);
            Color hullHi = _palette.HelicopterColor.Lightened(hc ? 0f : 0.26f);
            DrawCircle(c + new GodotVec2(dir * ScaleLen(8.0), ScaleLen(1.0)), ry, hullDark);
            DrawCircle(c + new GodotVec2(-dir * ScaleLen(5.0), ScaleLen(1.0)), ry * 0.92f, hullDark);
            DrawRect(new Rect2(c.X - ScaleLen(10.0), c.Y - ry, ScaleLen(20.0), ry * 2f), _palette.HelicopterColor, filled: true);
            DrawCircle(c + new GodotVec2(dir * ScaleLen(8.0), -ScaleLen(0.5)), ry * 0.92f, _palette.HelicopterColor);
            DrawCircle(c + new GodotVec2(-dir * ScaleLen(5.0), -ScaleLen(0.5)), ry * 0.84f, _palette.HelicopterColor);

            // Dorsal engine hump & top sheen
            DrawRect(new Rect2(c.X - ScaleLen(7.0), c.Y - ry - ScaleLen(3.2), ScaleLen(14.0), ScaleLen(4.2)), hullHi, filled: true);
            if (!hc)
            {
                DrawLine(c + new GodotVec2(-ScaleLen(8.0), -ry * 0.65f), c + new GodotVec2(ScaleLen(8.0), -ry * 0.65f), new Color(1f, 1f, 1f, 0.35f), 1.6f, true);
            }

            // Glass cockpit canopy with diagonal gleam
            GodotVec2 glass = c + new GodotVec2(dir * ScaleLen(11.5), -ScaleLen(2.0));
            DrawCircle(glass, ScaleLen(5.8), hc ? _palette.Bg : _palette.Bg.Lerp(_palette.Accent, 0.38f));
            DrawArc(glass, ScaleLen(5.8), 0f, Mathf.Tau, 16, _palette.Border.Lightened(0.1f), 1.0f);
            DrawLine(glass + new GodotVec2(-dir * ScaleLen(2.2), -ScaleLen(2.6)), glass + new GodotVec2(dir * ScaleLen(1.5), ScaleLen(0.8)), new Color(1f, 1f, 1f, 0.72f), 1.4f, true);

            // Navigation lights (red left/tail, green nose/starboard)
            float navBlink = _reducedMotion ? 0.85f : (0.5f + 0.5f * Mathf.Sin((float)_animTime * 8f + h.Id));
            GodotVec2 redPos = tailEnd + new GodotVec2(-dir * ScaleLen(2.0), -ScaleLen(9.0));
            GodotVec2 greenPos = c + new GodotVec2(dir * ScaleLen(16.5), ScaleLen(4.5));
            if (!hc)
            {
                DrawGlow(redPos, ScaleLen(6.0), new Color(1f, 0.2f, 0.2f, 0.55f * navBlink));
                DrawGlow(greenPos, ScaleLen(6.0), new Color(0.2f, 1f, 0.45f, 0.55f * navBlink));
            }
            DrawCircle(redPos, ScaleLen(1.6), new Color(1f, 0.25f, 0.25f, 0.9f));
            DrawCircle(greenPos, ScaleLen(1.6), new Color(0.25f, 1f, 0.45f, 0.9f));

            // Main rotor mast & translucent motion-blur disc
            GodotVec2 mastTop = c + new GodotVec2(0f, -ry - ScaleLen(8.0));
            DrawLine(c + new GodotVec2(0f, -ry - ScaleLen(2.0)), mastTop, _palette.TextMuted, 2.2f);
            float discHalfW = ScaleLen(32.0);
            if (!hc)
            {
                DrawLine(mastTop + new GodotVec2(-discHalfW, 0f), mastTop + new GodotVec2(discHalfW, 0f), new Color(_palette.Accent, 0.22f), ScaleLen(4.0), true);
            }
            float rotorHalf = ScaleLen(31.0) * (_reducedMotion ? 0.92f : (0.38f + (0.62f * Mathf.Abs(Mathf.Cos((float)h.RotorPhase)))));
            DrawLine(mastTop + new GodotVec2(-rotorHalf, 0f), mastTop + new GodotVec2(rotorHalf, 0f), _palette.Accent, 2.4f, true);
        }
    }

    private void DrawJets(ParatrooperSnapshot snap, bool hc)
    {
        foreach (JetBomber j in snap.Jets)
        {
            GodotVec2 c = ToScreen(j.Position.X, j.Position.Y);
            float dir = j.Direction;

            // Subtle vapor contrail fading behind aircraft
            if (!hc)
            {
                float trailLen = _reducedMotion ? 65f : 120f;
                GodotVec2 tailTip = c + new GodotVec2(-dir * ScaleLen(28.0), 0f);
                GodotVec2 farEnd = tailTip + new GodotVec2(-dir * ScaleLen(trailLen), 0f);
                DrawLine(tailTip + new GodotVec2(0f, -ScaleLen(2.0)), farEnd + new GodotVec2(0f, -ScaleLen(3.0)), new Color(1f, 1f, 1f, 0.14f), ScaleLen(3.2), true);
                DrawLine(tailTip + new GodotVec2(0f, ScaleLen(2.0)), farEnd + new GodotVec2(0f, ScaleLen(3.0)), new Color(1f, 1f, 1f, 0.10f), ScaleLen(2.4), true);
            }

            // Swept delta shaded hull
            GodotVec2[] hull =
            {
                c + new GodotVec2(dir * ScaleLen(30.0), 0f),
                c + new GodotVec2(dir * ScaleLen(7.0), -ScaleLen(5.5)),
                c + new GodotVec2(-dir * ScaleLen(20.0), -ScaleLen(13.0)),
                c + new GodotVec2(-dir * ScaleLen(14.0), -ScaleLen(3.0)),
                c + new GodotVec2(-dir * ScaleLen(27.0), 0f),
                c + new GodotVec2(-dir * ScaleLen(14.0), ScaleLen(5.5)),
                c + new GodotVec2(dir * ScaleLen(11.0), ScaleLen(5.5))
            };
            DrawColoredPolygon(hull, _palette.JetColor);

            // Dorsal shading & ventral intake shadow
            if (!hc)
            {
                GodotVec2[] shadowStrip =
                {
                    c + new GodotVec2(dir * ScaleLen(28.0), ScaleLen(1.0)),
                    c + new GodotVec2(-dir * ScaleLen(25.0), ScaleLen(1.0)),
                    c + new GodotVec2(-dir * ScaleLen(14.0), ScaleLen(5.5)),
                    c + new GodotVec2(dir * ScaleLen(11.0), ScaleLen(5.5))
                };
                DrawColoredPolygon(shadowStrip, _palette.JetColor.Darkened(0.32f));
            }
            DrawPolyline(hull, _palette.Border, 1.2f, true);

            // Tail fin stripe
            DrawLine(c + new GodotVec2(-dir * ScaleLen(15.0), -ScaleLen(10.0)), c + new GodotVec2(-dir * ScaleLen(17.0), -ScaleLen(3.0)), _palette.Danger, 2.0f);

            // Glass canopy gleam
            GodotVec2 canopy = c + new GodotVec2(dir * ScaleLen(10.0), -ScaleLen(2.5));
            DrawLine(canopy + new GodotVec2(-dir * ScaleLen(5.5), 0f), canopy + new GodotVec2(dir * ScaleLen(5.5), 0f), hc ? _palette.Bg : _palette.Bg.Lerp(_palette.Accent, 0.55f), ScaleLen(3.8), true);
            DrawLine(canopy + new GodotVec2(-dir * ScaleLen(2.0), -ScaleLen(1.0)), canopy + new GodotVec2(dir * ScaleLen(2.5), -ScaleLen(1.0)), new Color(1f, 1f, 1f, 0.8f), 1.2f, true);

            // Multi-layer glowing afterburner cone
            float flicker = _reducedMotion ? 1.0f : (0.82f + 0.32f * Mathf.Sin((float)_animTime * 36f + j.Id));
            GodotVec2 nozzle = c + new GodotVec2(-dir * ScaleLen(27.0), 0f);
            if (!hc)
                DrawGlow(nozzle + new GodotVec2(-dir * ScaleLen(8.0), 0f), ScaleLen(18.0 * flicker), new Color(_palette.Danger, 0.52f));

            var outerCone = new[]
            {
                nozzle + new GodotVec2(0f, -ScaleLen(3.5)),
                nozzle + new GodotVec2(-dir * ScaleLen(22.0 * flicker), 0f),
                nozzle + new GodotVec2(0f, ScaleLen(3.5))
            };
            var innerCone = new[]
            {
                nozzle + new GodotVec2(0f, -ScaleLen(1.8)),
                nozzle + new GodotVec2(-dir * ScaleLen(12.0 * flicker), 0f),
                nozzle + new GodotVec2(0f, ScaleLen(1.8))
            };
            DrawColoredPolygon(outerCone, _palette.Danger);
            DrawColoredPolygon(innerCone, new Color(1f, 0.96f, 0.72f, 0.95f));
        }
    }

    private void DrawParatroopers(ParatrooperSnapshot snap, bool hc)
    {
        foreach (ParatrooperUnit p in snap.Paratroopers)
        {
            GodotVec2 body = ToScreen(p.Position.X, p.Position.Y);

            if (p.HasParachute)
            {
                float sway = _reducedMotion ? 0f : (float)(Math.Sin(p.SwayPhase) * 8.5);
                GodotVec2 canopy = ToScreen(p.Position.X + sway, p.Position.Y + ParatrooperSession.CanopyOffsetY);
                float r = ScaleLen(17.5);
                float domeRy = r * 0.78f;

                // Segmented multi-panel canopy dome (5 shaded fabric panels)
                const int panels = 5;
                Color cLight = _palette.ParachuteColor;
                Color cShade = hc ? _palette.ParachuteColor : _palette.ParachuteColor.Lerp(_palette.Accent, 0.24f).Darkened(0.16f);
                var hemPts = new GodotVec2[11];

                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Pi + (Mathf.Pi * (i / 10f));
                    hemPts[i] = canopy + new GodotVec2(Mathf.Cos(a) * r, Mathf.Sin(a) * domeRy);
                }

                // Draw gore panels meeting near peak
                GodotVec2 peak = canopy + new GodotVec2(0f, -domeRy);
                for (int k = 0; k < panels; k++)
                {
                    int i0 = k * 2;
                    int i1 = i0 + 1;
                    int i2 = i0 + 2;
                    Color panelCol = (k % 2 == 0) ? cLight : cShade;
                    DrawColoredPolygon(new[] { peak, hemPts[i0], hemPts[i1], hemPts[i2] }, panelCol);
                }
                DrawPolyline(hemPts, _palette.Border, 1.3f, true);
                // Bottom scalloped hem line
                DrawLine(hemPts[0], hemPts[10], new Color(_palette.Border, 0.6f), 1.1f);
                // Top vent cap dot
                DrawCircle(peak, ScaleLen(1.8), _palette.Border);

                // Suspension rigging lines converging to harness
                GodotVec2 harness = body + new GodotVec2(0f, -ScaleLen(4.5));
                for (int i = 0; i <= 10; i += 2)
                {
                    DrawLine(hemPts[i], harness, new Color(_palette.TextMuted, 0.85f), 1.0f, true);
                }

                DrawSoldierFigure(body, _palette.SoldierColor, pose: 1);
            }
            else
            {
                // Accessible falling indicator + screaming flailing pose when chute is shot
                GodotVec2 warn = body + new GodotVec2(0f, -ScaleLen(18.0));
                DrawLine(warn + new GodotVec2(-ScaleLen(5.5), -ScaleLen(4.5)), warn, _palette.Danger, 2.2f);
                DrawLine(warn + new GodotVec2(ScaleLen(5.5), -ScaleLen(4.5)), warn, _palette.Danger, 2.2f);
                DrawSoldierFigure(body, _palette.Danger, pose: 2);
            }
        }
    }

    private void DrawLandedAndPyramid(ParatrooperSnapshot snap)
    {
        bool leftClimbing = snap.PyramidState == PyramidPhase.Climbing && snap.PyramidSide == TurretSide.Left;
        bool rightClimbing = snap.PyramidState == PyramidPhase.Climbing && snap.PyramidSide == TurretSide.Right;

        for (int i = 0; i < snap.LeftLanded.Count; i++)
        {
            LandedSoldier s = snap.LeftLanded[i];
            Color color = leftClimbing
                ? (i == 3 ? _palette.AccentAlt : _palette.Danger)
                : _palette.SoldierColor;
            DrawSoldierFigure(ToScreen(s.X, s.Y), color, pose: 0);
        }

        for (int i = 0; i < snap.RightLanded.Count; i++)
        {
            LandedSoldier s = snap.RightLanded[i];
            Color color = rightClimbing
                ? (i == 3 ? _palette.AccentAlt : _palette.Danger)
                : _palette.SoldierColor;
            DrawSoldierFigure(ToScreen(s.X, s.Y), color, pose: 0);
        }
    }

    /// <summary>
    /// pose: 0 = landed/standing, 1 = parachuting (arms holding risers), 2 = falling (flailing limbs + screaming head)
    /// </summary>
    private void DrawSoldierFigure(GodotVec2 center, Color color, int pose)
    {
        float headR = ScaleLen(3.9);
        GodotVec2 headPos = center + new GodotVec2(0f, -ScaleLen(6.8));

        // Backpack silhouette
        DrawRect(new Rect2(center.X - ScaleLen(4.6), center.Y - ScaleLen(2.5), ScaleLen(2.2), ScaleLen(6.8)), color.Darkened(0.28f), filled: true);

        // Torso
        DrawRect(new Rect2(center.X - ScaleLen(3.2), center.Y - ScaleLen(2.8), ScaleLen(6.4), ScaleLen(9.2)), color, filled: true);

        // Helmeted head with slight highlight
        DrawCircle(headPos, headR, color);
        DrawArc(headPos, headR, Mathf.Pi, Mathf.Tau, 10, color.Lightened(0.35f), 1.3f);

        if (pose == 2)
        {
            // Screaming open mouth dot & wildly flailing arms/legs
            float flap = _reducedMotion ? 0.5f : Mathf.Sin((float)_animTime * 28f + center.X);
            DrawCircle(headPos + new GodotVec2(0f, ScaleLen(1.2)), ScaleLen(1.4), _palette.Bg);
            DrawLine(center + new GodotVec2(-ScaleLen(3.0), -ScaleLen(1.5)), center + new GodotVec2(-ScaleLen(8.5), -ScaleLen(6.5 + 3.0 * flap)), color, 1.9f, true);
            DrawLine(center + new GodotVec2(ScaleLen(3.0), -ScaleLen(1.5)), center + new GodotVec2(ScaleLen(8.5), -ScaleLen(6.5 - 3.0 * flap)), color, 1.9f, true);
            DrawLine(center + new GodotVec2(-ScaleLen(2.2), ScaleLen(6.2)), center + new GodotVec2(-ScaleLen(6.5), ScaleLen(11.5 - 2.5 * flap)), color, 2.0f, true);
            DrawLine(center + new GodotVec2(ScaleLen(2.2), ScaleLen(6.2)), center + new GodotVec2(ScaleLen(6.5), ScaleLen(11.5 + 2.5 * flap)), color, 2.0f, true);
        }
        else if (pose == 1)
        {
            // Arms gripping risers upward
            DrawLine(center + new GodotVec2(-ScaleLen(3.0), -ScaleLen(1.5)), center + new GodotVec2(-ScaleLen(5.5), -ScaleLen(6.5)), color, 1.8f, true);
            DrawLine(center + new GodotVec2(ScaleLen(3.0), -ScaleLen(1.5)), center + new GodotVec2(ScaleLen(5.5), -ScaleLen(6.5)), color, 1.8f, true);
            // Legs braced for landing
            DrawLine(center + new GodotVec2(-ScaleLen(2.2), ScaleLen(6.2)), center + new GodotVec2(-ScaleLen(3.5), ScaleLen(12.2)), color, 2.0f, true);
            DrawLine(center + new GodotVec2(ScaleLen(2.2), ScaleLen(6.2)), center + new GodotVec2(ScaleLen(3.5), ScaleLen(12.2)), color, 2.0f, true);
        }
        else
        {
            // Grounded/climbing silhouette
            DrawLine(center + new GodotVec2(-ScaleLen(2.4), ScaleLen(6.4)), center + new GodotVec2(-ScaleLen(4.0), ScaleLen(12.2)), color, 2.0f, true);
            DrawLine(center + new GodotVec2(ScaleLen(2.4), ScaleLen(6.4)), center + new GodotVec2(ScaleLen(4.0), ScaleLen(12.2)), color, 2.0f, true);
        }
    }

    private void DrawBombs(ParatrooperSnapshot snap, bool hc)
    {
        foreach (BombProjectile b in snap.Bombs)
        {
            GodotVec2 pos = ToScreen(b.Position.X, b.Position.Y);
            Vec2 dir = b.Velocity.Normalized();
            Vec2 back = dir * -24.0;
            GodotVec2 tail = ToScreen(b.Position.X + back.X, b.Position.Y + back.Y);

            if (!hc)
                DrawGlow(pos, ScaleLen(14.0), new Color(_palette.BombColor, 0.36f));

            DrawLine(tail, pos, new Color(_palette.BombColor, 0.58f), 2.8f, true);
            DrawCircle(pos, ScaleLen(ParatrooperSession.BombRadius), _palette.BombColor);
            DrawCircle(pos + new GodotVec2(-ScaleLen(1.6), -ScaleLen(1.6)), ScaleLen(ParatrooperSession.BombRadius * 0.38), new Color(1f, 1f, 1f, 0.65f));
            DrawArc(pos, ScaleLen(ParatrooperSession.BombRadius + 3.0), 0f, Mathf.Tau, 14, _palette.Text, 1.3f);
        }
    }

    private void DrawBullets(ParatrooperSnapshot snap, bool hc)
    {
        foreach (Bullet b in snap.Bullets)
        {
            GodotVec2 pos = ToScreen(b.Position.X, b.Position.Y);
            Vec2 velDir = b.Velocity.Normalized();
            GodotVec2 tailWorld = new GodotVec2(
                (float)(b.Position.X - velDir.X * (b.IsFlak ? 20.0 : 18.0)),
                (float)(b.Position.Y - velDir.Y * (b.IsFlak ? 20.0 : 18.0)));
            GodotVec2 tail = _prevBulletPositions.TryGetValue(b.Id, out var prevWorld)
                ? ToScreen(prevWorld.X, prevWorld.Y)
                : ToScreen(tailWorld.X, tailWorld.Y);

            if (b.IsFlak)
            {
                if (!hc)
                    DrawGlow(pos, ScaleLen(16.0), new Color(_palette.FlakColor, 0.52f));
                DrawLine(tail, pos, new Color(_palette.FlakColor, 0.85f), ScaleLen(4.2), true);
                DrawCircle(pos, ScaleLen(5.5), _palette.FlakColor);
                DrawCircle(pos, ScaleLen(2.6), _palette.Text);
                DrawArc(pos, ScaleLen(8.5), 0f, Mathf.Tau, 10, _palette.Text, 1.2f);
            }
            else
            {
                // Glowing tracer streak
                if (!hc)
                    DrawGlow(pos, ScaleLen(9.0), new Color(_palette.BulletColor, 0.42f));
                DrawLine(tail, pos, new Color(_palette.BulletColor, 0.85f), ScaleLen(2.8), true);
                DrawCircle(pos, ScaleLen(3.4), _palette.BulletColor);
            }
        }
    }

    private void DrawPowerUps(ParatrooperSnapshot snap, bool hc)
    {
        Font? font = ThemeDB.FallbackFont;
        foreach (PowerUpDrop pu in snap.PowerUps)
        {
            GodotVec2 pos = ToScreen(pu.Position.X, pu.Position.Y);
            Color col = pu.Type switch
            {
                PowerUpType.Flak => _palette.FlakColor,
                PowerUpType.DobleCanon => _palette.AccentAlt,
                _ => _palette.ShieldColor
            };
            string tag = pu.Type switch
            {
                PowerUpType.Flak => "FLK",
                PowerUpType.DobleCanon => "2X",
                _ => "ESC"
            };

            if (!hc)
                DrawGlow(pos, ScaleLen(26.0), new Color(col, 0.34f));

            DrawCircle(pos, ScaleLen(16.5), _palette.Surface);
            DrawArc(pos, ScaleLen(16.5), 0f, Mathf.Tau, 24, col, 2.5f);
            DrawArc(pos, ScaleLen(13.0), 0f, Mathf.Tau, 20, new Color(col, 0.45f), 1.0f);
            if (font != null)
            {
                DrawString(font, pos + new GodotVec2(-ScaleLen(13.0), ScaleLen(4.5)), tag, HorizontalAlignment.Center, ScaleLen(26.0), (int)Mathf.Max(10, ScaleLen(11.0)), col);
            }
        }
    }

    private void DrawExplosions(ParatrooperSnapshot snap, bool hc)
    {
        foreach (ExplosionEvent ex in snap.Explosions)
        {
            float t = (float)Math.Clamp(ex.Age / Math.Max(0.01, ex.Duration), 0.0, 1.0);
            float alpha = 1f - t;
            GodotVec2 center = ToScreen(ex.Position.X, ex.Position.Y);
            float radius = ScaleLen(ex.Radius * (_reducedMotion ? 0.7 : (0.35 + (0.65 * t))));
            Color col = ex.Kind switch
            {
                "flak" => _palette.FlakColor,
                "shield" => _palette.ShieldColor,
                "powerup" => _palette.AccentAlt,
                "base" or "bomb" or "jet" => _palette.Danger,
                _ => _palette.Accent
            };

            if (!hc && !_reducedMotion)
            {
                DrawGlow(center, radius * 1.45f, new Color(col, alpha * 0.55f));
                DrawCircle(center, radius * 0.36f, new Color(1f, 0.96f, 0.85f, alpha * 0.70f));
            }
            DrawArc(center, radius, 0f, Mathf.Tau, 28, new Color(col.R, col.G, col.B, alpha), 3.0f);
            if (!_reducedMotion)
            {
                DrawArc(center, radius * 0.68f, 0f, Mathf.Tau, 20, new Color(col.R, col.G, col.B, alpha * 0.55f), 1.8f);
            }
        }
    }

    private void DrawVisualParticles(bool isSmokePass)
    {
        foreach (VisualParticle p in _particles)
        {
            if (p.IsSmoke != isSmokePass) continue;
            float t = p.Age / p.Life;
            float alpha = 1f - t;
            GodotVec2 pos = ToScreen(p.Pos.X, p.Pos.Y);

            if (p.IsSmoke)
            {
                DrawCircle(pos, ScaleLen(p.Radius), new Color(p.Color, alpha * 0.34f));
            }
            else
            {
                GodotVec2 tail = ToScreen(p.Pos.X - p.Vel.X * 0.025f, p.Pos.Y - p.Vel.Y * 0.025f);
                DrawLine(tail, pos, new Color(p.Color, alpha * 0.92f), ScaleLen(p.Radius), true);
            }
        }
    }

    private void DrawArenaHud(ParatrooperSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        if (font == null) return;

        int fontSize = (int)Mathf.Clamp(14f * Math.Min(_uiScale, 1.5f), 12f, 22f);
        float pad = 10f;

        // Top-left tactical counter: IZQ x/4 | DER x/4
        Color leftCol = snap.LeftLanded.Count >= 3 ? _palette.Danger : _palette.Text;
        Color rightCol = snap.RightLanded.Count >= 3 ? _palette.Danger : _palette.Text;
        bool warning = snap.LeftLanded.Count >= 3 || snap.RightLanded.Count >= 3;
        Color counterCol = warning ? (snap.LeftLanded.Count >= snap.RightLanded.Count ? leftCol : rightCol) : _palette.Accent;
        string sideText = $"IZQ {snap.LeftLanded.Count}/4  |  DER {snap.RightLanded.Count}/4";
        var leftBox = new Rect2(BoardRect.Position.X + pad, BoardRect.Position.Y + pad, 230f * Math.Min(_uiScale, 1.3f), fontSize + 14f);
        DrawRect(leftBox, new Color(_palette.Surface, 0.84f), filled: true);
        DrawRect(leftBox, new Color(warning ? _palette.Danger : _palette.Border, 0.65f), filled: false, width: 1.0f);
        DrawString(font, new GodotVec2(leftBox.Position.X + 10f, leftBox.Position.Y + fontSize + 3f), sideText, HorizontalAlignment.Left, -1, fontSize, counterCol);

        // Top-right power-ups & sky cycle
        var tags = new List<string>();
        if (snap.FlakRemaining > 0.0) tags.Add($"FLAK {snap.FlakRemaining:0.0}s");
        if (snap.DoubleCannonRemaining > 0.0) tags.Add($"2X {snap.DoubleCannonRemaining:0.0}s");
        if (snap.HasShield) tags.Add("ESCUDO ON");
        string skyLabel = snap.Sky switch
        {
            SkyCycle.Atardecer => "Atardecer",
            SkyCycle.NocheRadar => "Noche Radar",
            _ => "Día"
        };
        string rightHud = tags.Count > 0 ? $"{string.Join(" · ", tags)}  |  {skyLabel}" : $"Cielo: {skyLabel}";
        float boxW = Math.Max(180f, rightHud.Length * (fontSize * 0.6f) + 22f);
        var rightBox = new Rect2(BoardRect.Position.X + BoardRect.Size.X - boxW - pad, BoardRect.Position.Y + pad, boxW, fontSize + 14f);
        DrawRect(rightBox, new Color(_palette.Surface, 0.84f), filled: true);
        DrawRect(rightBox, new Color(_palette.Border, 0.65f), filled: false, width: 1.0f);
        DrawString(font, new GodotVec2(rightBox.Position.X + 10f, rightBox.Position.Y + fontSize + 3f), rightHud, HorizontalAlignment.Left, -1, fontSize, _palette.Text);

        // Bottom subtle status note
        if (!string.IsNullOrEmpty(snap.StatusNote))
        {
            DrawString(font, new GodotVec2(BoardRect.Position.X + 12f, BoardRect.Position.Y + BoardRect.Size.Y - 12f), snap.StatusNote, HorizontalAlignment.Left, -1, fontSize - 1, _palette.TextMuted);
        }
    }
}
