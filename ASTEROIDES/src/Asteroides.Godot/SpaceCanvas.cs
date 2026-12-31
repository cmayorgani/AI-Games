using System;
using System.Collections.Generic;
using Asteroides.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Asteroides.GodotUi;

/// <summary>
/// Lienzo vectorial táctico 1920x1080 escalado proporcionalmente a la pantalla.
/// </summary>
public partial class SpaceCanvas : Control
{
    private readonly record struct Star(float X, float Y, float Size, float Phase, bool Bright);

    private readonly List<Star> _stars = new();
    private readonly Random _shakeRng = new(9001);
    private SpacePalette _palette = GameTheme.NeonCyan;
    private AsteroidesSession? _session;
    private float _animTime;

    public bool ReducedMotion { get; set; }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
        ClipContents = true;
        GenerateStars();
    }

    public void AttachSession(AsteroidesSession? session) => _session = session;

    public void ApplyPalette(SpacePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!ReducedMotion)
        {
            _animTime += (float)delta;
        }
        QueueRedraw();
    }

    public bool TryGetMouseAimAngle(out float angle)
    {
        angle = 0f;
        if (_session == null)
        {
            return false;
        }

        var (offset, scale) = ComputeTransform();
        if (scale <= 1e-4f)
        {
            return false;
        }

        GodotVec2 mouseLocal = GetLocalMousePosition();
        float arenaX = (mouseLocal.X - offset.X) / scale;
        float arenaY = (mouseLocal.Y - offset.Y) / scale;
        var shipPos = _session.Ship.Position;
        float dx = arenaX - shipPos.X;
        float dy = arenaY - shipPos.Y;
        if (dx * dx + dy * dy < 100f)
        {
            return false;
        }
        angle = MathF.Atan2(dy, dx);
        return true;
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background, filled: true);

        var (baseOffset, scale) = ComputeTransform();
        GodotVec2 shake = GodotVec2.Zero;
        if (!ReducedMotion && _session != null && _session.ScreenShakeIntensity > 0.01f)
        {
            float amp = _session.ScreenShakeIntensity * 12f;
            shake = new GodotVec2(
                ((float)_shakeRng.NextDouble() * 2f - 1f) * amp,
                ((float)_shakeRng.NextDouble() * 2f - 1f) * amp);
        }

        GodotVec2 offset = baseOffset + shake;
        float arenaW = AsteroidesSession.ArenaWidth * scale;
        float arenaH = AsteroidesSession.ArenaHeight * scale;

        DrawStars(offset, scale);
        DrawArenaFrame(offset, arenaW, arenaH);

        if (_session == null)
        {
            DrawIdleDemoShip(offset, scale);
            return;
        }

        DrawExplosions(offset, scale);
        DrawDebris(offset, scale);
        DrawPowerUps(offset, scale);
        DrawAsteroids(offset, scale);
        DrawProjectiles(offset, scale);
        DrawEdgeThreatIndicators(offset, scale);
        DrawShip(offset, scale);

        if (_session.InWaveBreather)
        {
            DrawWaveBanner(offset, arenaW, arenaH, $"OLEADA {_session.Wave + 1} EN {_session.WaveBreatherTimer:0.0}s");
        }
    }

    private void GenerateStars()
    {
        var rng = new Random(2026);
        for (int i = 0; i < 140; i++)
        {
            _stars.Add(new Star(
                X: (float)rng.NextDouble() * AsteroidesSession.ArenaWidth,
                Y: (float)rng.NextDouble() * AsteroidesSession.ArenaHeight,
                Size: rng.NextDouble() < 0.25 ? 2.2f : 1.2f,
                Phase: (float)rng.NextDouble() * MathF.Tau,
                Bright: rng.NextDouble() < 0.28));
        }
    }

    private (GodotVec2 Offset, float Scale) ComputeTransform()
    {
        float sx = Size.X / AsteroidesSession.ArenaWidth;
        float sy = Size.Y / AsteroidesSession.ArenaHeight;
        float scale = MathF.Min(sx, sy);
        if (scale <= 0f)
        {
            return (GodotVec2.Zero, 1f);
        }
        float ox = (Size.X - AsteroidesSession.ArenaWidth * scale) * 0.5f;
        float oy = (Size.Y - AsteroidesSession.ArenaHeight * scale) * 0.5f;
        return (new GodotVec2(ox, oy), scale);
    }

    private GodotVec2 ToScreen(Vec2 p, GodotVec2 offset, float scale) =>
        new(offset.X + p.X * scale, offset.Y + p.Y * scale);

    private void DrawStars(GodotVec2 offset, float scale)
    {
        foreach (var s in _stars)
        {
            float twinkle = ReducedMotion ? 1f : 0.72f + 0.28f * MathF.Sin(_animTime * 2.1f + s.Phase);
            Color baseCol = s.Bright ? _palette.StarBright : _palette.StarDim;
            Color col = new(baseCol.R, baseCol.G, baseCol.B, baseCol.A * twinkle);
            DrawCircle(ToScreen(new Vec2(s.X, s.Y), offset, scale), MathF.Max(1f, s.Size * scale), col);
        }
    }

    private void DrawArenaFrame(GodotVec2 offset, float w, float h)
    {
        Color gridCol = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.22f);
        for (int gx = 1; gx < 6; gx++)
        {
            float x = offset.X + w * (gx / 6f);
            DrawLine(new GodotVec2(x, offset.Y), new GodotVec2(x, offset.Y + h), gridCol, 1f);
        }
        for (int gy = 1; gy < 4; gy++)
        {
            float y = offset.Y + h * (gy / 4f);
            DrawLine(new GodotVec2(offset.X, y), new GodotVec2(offset.X + w, y), gridCol, 1f);
        }

        DrawRect(new Rect2(offset, new GodotVec2(w, h)), _palette.Border, filled: false, width: 2f);
    }

    private void DrawIdleDemoShip(GodotVec2 offset, float scale)
    {
        var center = new Vec2(AsteroidesSession.ArenaWidth * 0.5f, AsteroidesSession.ArenaHeight * 0.5f);
        var p = ToScreen(center, offset, scale);
        float r = 28f * scale;
        float angle = ReducedMotion ? -MathF.PI * 0.5f : _animTime * 0.35f;
        var poly = BuildShipPoly(p, angle, r);
        DrawColoredPolygon(poly, _palette.ShipFill);
        DrawClosedPolyline(poly, _palette.ShipStroke, 2.5f);
        DrawDashedRing(p, r * 1.9f, _palette.ShieldRing, 24, angle * 0.6f, 1.8f);
    }

    private void DrawShip(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }
        var ship = _session.Ship;
        var pos = ToScreen(ship.Position, offset, scale);
        float r = ship.Radius * scale;

        // Vector de deriva 0G punteado
        float speed = ship.Velocity.Length;
        if (speed > 12f)
        {
            Vec2 dir = ship.Velocity / speed;
            float vecLen = MathF.Min(130f, speed * 0.28f) * scale;
            GodotVec2 end = pos + new GodotVec2(dir.X * vecLen, dir.Y * vecLen);
            DrawDashedLine(pos, end, _palette.DriftVector, 2f, dash: 6f);
            GodotVec2 perp = new(-dir.Y, dir.X);
            DrawLine(end, end - new GodotVec2(dir.X, dir.Y) * 8f * scale + perp * 4.5f * scale, _palette.DriftVector, 2f);
            DrawLine(end, end - new GodotVec2(dir.X, dir.Y) * 8f * scale - perp * 4.5f * scale, _palette.DriftVector, 2f);
        }

        // Llamas de propulsión en la boquilla opuesta al empuje activo
        if (ship.IsThrusting)
        {
            Vec2 exhaustDir = -ship.ActiveThrust.Normalized();
            Vec2 perp = exhaustDir.Perpendicular();
            float flameLen = (ReducedMotion ? 22f : 20f + 10f * MathF.Abs(MathF.Sin(_animTime * 42f))) * scale;
            GodotVec2 tip = pos + new GodotVec2(exhaustDir.X * (ship.Radius * 0.9f + flameLen / scale), exhaustDir.Y * (ship.Radius * 0.9f + flameLen / scale)) * scale;
            GodotVec2 baseA = pos + new GodotVec2((exhaustDir.X * 10f + perp.X * 7f) * scale, (exhaustDir.Y * 10f + perp.Y * 7f) * scale);
            GodotVec2 baseB = pos + new GodotVec2((exhaustDir.X * 10f - perp.X * 7f) * scale, (exhaustDir.Y * 10f - perp.Y * 7f) * scale);
            DrawColoredPolygon(new[] { baseA, tip, baseB }, _palette.ThrustFlame);
        }

        // Chispas de freno inercial (Shift)
        if (ship.Braking && speed > 10f)
        {
            Vec2 velDir = ship.Velocity.Normalized();
            DrawCircle(pos + new GodotVec2(velDir.X, velDir.Y) * (r * 1.15f), 5f * scale, _palette.Warning);
        }

        // Anillo de escudo giratorio punteado
        if (ship.ShieldActive)
        {
            float ringPhase = ReducedMotion ? 0f : _animTime * 1.4f;
            DrawDashedRing(pos, r * 1.65f, _palette.ShieldRing, 24, ringPhase, 2f);
        }

        bool blinkHide = !ReducedMotion && ship.IsInvulnerable && ((int)(_animTime * 16f) % 2 == 0);
        if (!blinkHide)
        {
            var poly = BuildShipPoly(pos, ship.FacingAngle, r * 1.25f);
            DrawColoredPolygon(poly, _palette.ShipFill);
            DrawClosedPolyline(poly, _palette.ShipStroke, 2.4f);

            // Detalle de cabina
            Vec2 fwd = Vec2.FromAngle(ship.FacingAngle);
            DrawCircle(pos + new GodotVec2(fwd.X, fwd.Y) * (r * 0.25f), MathF.Max(2f, r * 0.20f), _palette.Accent);
        }
        else
        {
            // Mantener anillo guía sutil cuando parpadea por invulnerabilidad
            DrawDashedRing(pos, r * 1.35f, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.45f), 16, 0f, 1.5f);
        }
    }

    private static GodotVec2[] BuildShipPoly(GodotVec2 center, float angle, float radius)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        GodotVec2 Rot(float lx, float ly) =>
            new(center.X + (lx * c - ly * s) * radius, center.Y + (lx * s + ly * c) * radius);

        return new[]
        {
            Rot(1.15f, 0f),
            Rot(-0.78f, -0.78f),
            Rot(-0.42f, 0f),
            Rot(-0.78f, 0.78f)
        };
    }

    private void DrawAsteroids(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var a in _session.Asteroids)
        {
            if (!a.Alive)
            {
                continue;
            }

            // Estela azul para asteroides Helados
            if (a.Kind == AsteroidKind.Helado && a.IceTrail.Count > 1)
            {
                for (int i = 1; i < a.IceTrail.Count; i++)
                {
                    if (AsteroidesSession.ToroidalDistance(a.IceTrail[i - 1], a.IceTrail[i]) > 200f)
                    {
                        continue;
                    }
                    float alpha = i / (float)a.IceTrail.Count * 0.42f;
                    Color trailCol = new(_palette.IceStroke.R, _palette.IceStroke.G, _palette.IceStroke.B, alpha);
                    DrawLine(
                        ToScreen(a.IceTrail[i - 1], offset, scale),
                        ToScreen(a.IceTrail[i], offset, scale),
                        trailCol,
                        MathF.Max(1.5f, a.Radius * scale * 0.25f * (i / (float)a.IceTrail.Count)));
                }
            }

            var pos = ToScreen(a.Position, offset, scale);
            float r = a.Radius * scale;
            var poly = new GodotVec2[a.VertexOffsets.Count];
            float c = MathF.Cos(a.Rotation);
            float s = MathF.Sin(a.Rotation);
            for (int i = 0; i < a.VertexOffsets.Count; i++)
            {
                var v = a.VertexOffsets[i];
                float rx = v.X * c - v.Y * s;
                float ry = v.X * s + v.Y * c;
                poly[i] = new GodotVec2(pos.X + rx * r, pos.Y + ry * r);
            }

            var (fill, stroke) = a.Kind switch
            {
                AsteroidKind.Metalico => (_palette.MetalFill, _palette.MetalStroke),
                AsteroidKind.Helado => (_palette.IceFill, _palette.IceStroke),
                AsteroidKind.Volatil => (_palette.VolatileFill, _palette.VolatileStroke),
                _ => (_palette.RockFill, _palette.RockStroke)
            };

            DrawColoredPolygon(poly, fill);
            DrawClosedPolyline(poly, stroke, a.Kind == AsteroidKind.Metalico ? 2.6f : 2.0f);

            if (a.Kind == AsteroidKind.Metalico)
            {
                // Brillo metálico diagonal
                Color sheen = new(1f, 1f, 1f, 0.26f);
                DrawLine(pos + new GodotVec2(-r * 0.45f, -r * 0.35f), pos + new GodotVec2(r * 0.28f, -r * 0.1f), sheen, MathF.Max(1.5f, 3f * scale));
                // Grietas progresivas según DamageRatio
                int cracks = (int)MathF.Ceiling(a.DamageRatio * 4f);
                for (int k = 0; k < cracks; k++)
                {
                    float ang = a.Rotation + k * (MathF.Tau / 4f) + 0.3f;
                    var p1 = pos + new GodotVec2(MathF.Cos(ang), MathF.Sin(ang)) * (r * 0.12f);
                    var p2 = pos + new GodotVec2(MathF.Cos(ang + 0.22f), MathF.Sin(ang + 0.22f)) * (r * 0.46f);
                    var p3 = pos + new GodotVec2(MathF.Cos(ang - 0.1f), MathF.Sin(ang - 0.1f)) * (r * 0.78f);
                    DrawLine(p1, p2, _palette.MetalCrack, 2f);
                    DrawLine(p2, p3, _palette.MetalCrack, 1.5f);
                }
            }
            else if (a.Kind == AsteroidKind.Volatil)
            {
                float pulse = ReducedMotion ? 0.45f : 0.32f + 0.18f * MathF.Sin(a.PulsePhase);
                DrawCircle(pos, r * pulse, _palette.VolatileCore);
                DrawArc(pos, r * (pulse + 0.18f), 0f, MathF.Tau, 18, _palette.VolatileStroke, 1.6f);
            }
        }
    }

    private void DrawProjectiles(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var p in _session.Projectiles)
        {
            if (!p.Alive)
            {
                continue;
            }
            Color col = p.Piercing ? _palette.LaserPiercing : _palette.LaserNormal;
            Vec2 dir = p.Velocity.Normalized();
            float len = p.Piercing ? 26f : 14f;
            var a = ToScreen(p.Position - dir * len, offset, scale);
            var b = ToScreen(p.Position, offset, scale);
            if (AsteroidesSession.ToroidalDistance(p.Position - dir * len, p.Position) < 200f)
            {
                DrawLine(a, b, col, p.Piercing ? 4.2f * scale : 2.8f * scale);
            }
            DrawCircle(b, MathF.Max(2f, p.Radius * scale * 0.7f), Colors.White);
        }
    }

    private void DrawPowerUps(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        var font = ThemeDB.FallbackFont;
        foreach (var p in _session.PowerUps)
        {
            if (!p.Alive)
            {
                continue;
            }
            var (col, tag) = p.Kind switch
            {
                PowerUpKind.DobleDisparo => (_palette.PowerDouble, "2X"),
                PowerUpKind.LaserPerforante => (_palette.PowerLaser, "PF"),
                PowerUpKind.EscudoExtra => (_palette.PowerShield, "ES"),
                _ => (_palette.PowerPulse, "PC")
            };

            var pos = ToScreen(p.Position, offset, scale);
            float pulse = ReducedMotion ? 1f : 0.92f + 0.12f * MathF.Sin(p.PulsePhase);
            float r = p.Radius * scale * pulse;
            DrawCircle(pos, r, new Color(col.R, col.G, col.B, 0.22f));
            DrawArc(pos, r, 0f, MathF.Tau, 20, col, 2.2f);
            if (font != null)
            {
                int fontSize = Math.Max(10, (int)(13 * scale));
                DrawString(font, pos + new GodotVec2(-r * 0.55f, fontSize * 0.35f), tag, HorizontalAlignment.Left, -1, fontSize, col);
            }
        }
    }

    private void DrawExplosions(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var e in _session.Explosions)
        {
            var pos = ToScreen(e.Position, offset, scale);
            float alpha = 1f - e.Progress;
            Color col = e.IsPulse
                ? _palette.PowerPulse
                : e.Kind switch
                {
                    AsteroidKind.Volatil => _palette.VolatileCore,
                    AsteroidKind.Helado => _palette.IceStroke,
                    AsteroidKind.Metalico => _palette.MetalCrack,
                    _ => _palette.Accent
                };

            if (e.IsShockwave)
            {
                Color ringCol = new(col.R, col.G, col.B, alpha * (ReducedMotion ? 0.55f : 0.9f));
                DrawArc(pos, e.Radius * scale, 0f, MathF.Tau, 36, ringCol, MathF.Max(1.5f, (e.IsPulse ? 4.5f : 3.2f) * alpha));
            }
            else if (!ReducedMotion)
            {
                DrawCircle(pos, e.Radius * scale * 0.55f, new Color(col.R, col.G, col.B, alpha * 0.25f));
                DrawArc(pos, e.Radius * scale, 0f, MathF.Tau, 24, new Color(col.R, col.G, col.B, alpha * 0.7f), 2f);
            }
        }
    }

    private void DrawDebris(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        foreach (var d in _session.Debris)
        {
            var pos = ToScreen(d.Position, offset, scale);
            Color col = d.Kind switch
            {
                AsteroidKind.Volatil => _palette.VolatileStroke,
                AsteroidKind.Helado => _palette.IceStroke,
                AsteroidKind.Metalico => _palette.MetalStroke,
                _ => d.IsSpark ? _palette.Warning : _palette.RockStroke
            };
            col.A = d.Alpha;

            if (d.IsSpark)
            {
                DrawCircle(pos, MathF.Max(1.2f, d.Size * scale), col);
            }
            else
            {
                float r = d.Size * scale;
                float c = MathF.Cos(d.Rotation);
                float s = MathF.Sin(d.Rotation);
                var p1 = pos + new GodotVec2(c * r, s * r);
                var p2 = pos + new GodotVec2(-s * r * 0.7f, c * r * 0.7f);
                var p3 = pos + new GodotVec2(-c * r * 0.8f, -s * r * 0.6f);
                DrawColoredPolygon(new[] { p1, p2, p3 }, col);
            }
        }
    }

    private void DrawEdgeThreatIndicators(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }

        const float margin = 95f;
        foreach (var a in _session.Asteroids)
        {
            if (!a.Alive)
            {
                continue;
            }
            bool isThreat = a.Size == AsteroidSize.Colosal || a.Size == AsteroidSize.Grande || a.Kind == AsteroidKind.Helado || a.Kind == AsteroidKind.Volatil;
            if (!isThreat)
            {
                continue;
            }

            bool nearEdge = a.Position.X < margin || a.Position.X > AsteroidesSession.ArenaWidth - margin
                         || a.Position.Y < margin || a.Position.Y > AsteroidesSession.ArenaHeight - margin;
            if (!nearEdge)
            {
                continue;
            }

            float cx = Math.Clamp(a.Position.X, 18f, AsteroidesSession.ArenaWidth - 18f);
            float cy = Math.Clamp(a.Position.Y, 18f, AsteroidesSession.ArenaHeight - 18f);
            var markerPos = ToScreen(new Vec2(cx, cy), offset, scale);
            Color col = a.Kind == AsteroidKind.Volatil ? _palette.Critical : _palette.Warning;
            col.A = 0.85f;
            float sz = MathF.Max(4f, 6f * scale);
            DrawColoredPolygon(new[]
            {
                markerPos + new GodotVec2(0, -sz),
                markerPos + new GodotVec2(sz, 0),
                markerPos + new GodotVec2(0, sz),
                markerPos + new GodotVec2(-sz, 0)
            }, col);
        }
    }

    private void DrawWaveBanner(GodotVec2 offset, float w, float h, string text)
    {
        var font = ThemeDB.FallbackFont;
        if (font == null)
        {
            return;
        }
        int fontSize = 28;
        DrawString(font, new GodotVec2(offset.X + w * 0.5f - 140f, offset.Y + h * 0.22f), text, HorizontalAlignment.Left, -1, fontSize, _palette.Accent);
    }

    private void DrawDashedRing(GodotVec2 center, float radius, Color color, int segments, float startPhase, float width)
    {
        for (int i = 0; i < segments; i += 2)
        {
            float a0 = startPhase + i / (float)segments * MathF.Tau;
            float a1 = startPhase + (i + 1) / (float)segments * MathF.Tau;
            DrawArc(center, radius, a0, a1, 4, color, width);
        }
    }

    private void DrawClosedPolyline(GodotVec2[] pts, Color color, float width)
    {
        if (pts.Length < 2)
        {
            return;
        }
        for (int i = 0; i < pts.Length; i++)
        {
            DrawLine(pts[i], pts[(i + 1) % pts.Length], color, width);
        }
    }
}
