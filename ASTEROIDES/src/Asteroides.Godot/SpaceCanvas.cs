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
    private const int NebulaWidth = 480;
    private const int NebulaHeight = 270;

    private readonly record struct Star(float X, float Y, float Size, float Phase, bool Bright, int Layer, float TintMix);
    private readonly record struct CraterDef(float LocalX, float LocalY, float Radius, float Depth);

    private static readonly GodotVec2 LightDir = new(-0.68f, -0.73f); // Luz direccional arriba-izquierda

    private readonly List<Star> _stars = new();
    private readonly List<Vec2> _shipTrail = new(24);
    private readonly Dictionary<SpacePaletteId, ImageTexture> _nebulaCache = new();
    private readonly Dictionary<(int Seed, AsteroidSize Size), CraterDef[]> _craterCache = new();
    private readonly Random _shakeRng = new(9001);

    private SpacePalette _palette = GameTheme.NeonCyan;
    private AsteroidesSession? _session;
    private float _animTime;
    private float _trailAccum;
    private Vec2 _parallaxAccum = Vec2.Zero;
    private Vec2 _lastShipPos;
    private bool _hasLastShipPos;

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

    public override void _ExitTree()
    {
        foreach (var tex in _nebulaCache.Values)
        {
            tex.Dispose();
        }
        _nebulaCache.Clear();
    }

    public void AttachSession(AsteroidesSession? session)
    {
        _session = session;
        _shipTrail.Clear();
        _hasLastShipPos = false;
        _parallaxAccum = Vec2.Zero;
    }

    public void ApplyPalette(SpacePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!ReducedMotion)
        {
            _animTime += dt;
            if (_session != null)
            {
                var shipPos = _session.Ship.Position;
                if (_hasLastShipPos)
                {
                    float dx = shipPos.X - _lastShipPos.X;
                    float dy = shipPos.Y - _lastShipPos.Y;
                    if (MathF.Abs(dx) < AsteroidesSession.ArenaWidth * 0.5f &&
                        MathF.Abs(dy) < AsteroidesSession.ArenaHeight * 0.5f)
                    {
                        _parallaxAccum = new Vec2(_parallaxAccum.X - dx, _parallaxAccum.Y - dy);
                    }
                }
                _lastShipPos = shipPos;
                _hasLastShipPos = true;

                // Registrar estela de plasma sutil detrás de la nave en movimiento
                _trailAccum += dt;
                if (_trailAccum >= 0.022f)
                {
                    _trailAccum = 0f;
                    if (_session.Ship.Velocity.Length > 36f)
                    {
                        _shipTrail.Add(shipPos);
                        if (_shipTrail.Count > 20)
                        {
                            _shipTrail.RemoveAt(0);
                        }
                    }
                    else if (_shipTrail.Count > 0)
                    {
                        _shipTrail.RemoveAt(0);
                    }
                }
            }
            else
            {
                _parallaxAccum = new Vec2(_parallaxAccum.X - dt * 14f, _parallaxAccum.Y - dt * 6f);
            }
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

        // Fondo de nebulosa espacial procedural en caché
        var nebula = GetOrCreateNebulaTexture(_palette);
        DrawTextureRect(nebula, new Rect2(GodotVec2.Zero, Size), tile: false);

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

    private ImageTexture GetOrCreateNebulaTexture(SpacePalette palette)
    {
        if (_nebulaCache.TryGetValue(palette.Id, out var existing))
        {
            return existing;
        }

        var img = Image.CreateEmpty(NebulaWidth, NebulaHeight, useMipmaps: false, Image.Format.Rgba8);

        if (palette.Id == SpacePaletteId.HighContrast)
        {
            // En Alto Contraste, fondo limpio y minimalista para máxima legibilidad
            img.Fill(palette.Background);
            var hcTex = ImageTexture.CreateFromImage(img);
            _nebulaCache[palette.Id] = hcTex;
            return hcTex;
        }

        static float Hash2(int x, int y, int seed)
        {
            unchecked
            {
                int n = x * 374761393 + y * 668265263 + seed * 1442695041;
                n = (n ^ (n >> 13)) * 1274126177;
                return ((n ^ (n >> 16)) & 0x7FFFFFFF) / (float)0x7FFFFFFF;
            }
        }

        static float SmoothNoise(float x, float y, int seed)
        {
            int ix = (int)MathF.Floor(x);
            int iy = (int)MathF.Floor(y);
            float fx = x - ix;
            float fy = y - iy;
            float ux = fx * fx * (3f - 2f * fx);
            float uy = fy * fy * (3f - 2f * fy);

            float a = Hash2(ix, iy, seed);
            float b = Hash2(ix + 1, iy, seed);
            float c = Hash2(ix, iy + 1, seed);
            float d = Hash2(ix + 1, iy + 1, seed);
            return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy;
        }

        static float Fbm(float x, float y, int seed)
        {
            float val = 0f;
            float amp = 0.55f;
            float freq = 1f;
            for (int i = 0; i < 4; i++)
            {
                val += amp * SmoothNoise(x * freq, y * freq, seed + i * 31);
                freq *= 2.02f;
                amp *= 0.48f;
            }
            return val;
        }

        // Tonos armónicos según la paleta activa
        Color cloudA = palette.Id == SpacePaletteId.PhosphorP31
            ? new Color("#0D3B22")
            : new Color("#0C274E");
        Color cloudB = palette.Id == SpacePaletteId.PhosphorP31
            ? new Color("#0F4C3A")
            : new Color("#281A4D");
        Color coreDust = palette.Id == SpacePaletteId.PhosphorP31
            ? palette.Accent.Darkened(0.55f)
            : palette.IceFill.Lightened(0.05f);

        int seedBase = palette.Id == SpacePaletteId.PhosphorP31 ? 771 : 313;

        for (int py = 0; py < NebulaHeight; py++)
        {
            float v = py / (float)NebulaHeight;
            for (int px = 0; px < NebulaWidth; px++)
            {
                float u = px / (float)NebulaWidth;

                // Banda diagonal suave tipo Vía Láctea
                float diag = MathF.Abs((u - 0.18f) * 0.72f - (v - 0.22f) * 0.95f);
                float band = MathF.Exp(-diag * diag * 7.5f);

                // Dos capas fBM ligeramente desplazadas
                float n1 = Fbm(u * 4.2f, v * 2.8f, seedBase);
                float n2 = Fbm(u * 6.5f + n1 * 1.4f, v * 4.5f - n1 * 0.9f, seedBase + 101);

                // Viñeta suave en las esquinas
                float ex = (u - 0.5f) * 2f;
                float ey = (v - 0.5f) * 2f;
                float vignette = Math.Clamp(1.12f - (ex * ex * 0.38f + ey * ey * 0.38f), 0.25f, 1f);

                float wA = Math.Clamp((n1 - 0.34f) * 1.65f, 0f, 1f) * (0.42f + 0.58f * band) * vignette;
                float wB = Math.Clamp((n2 - 0.44f) * 1.85f, 0f, 1f) * (0.35f + 0.65f * band) * vignette;
                float wDust = Math.Clamp((n1 * n2 - 0.28f) * 2.4f, 0f, 1f) * band * vignette;

                Color col = palette.Background;
                col = col.Lerp(cloudA, wA * 0.44f);
                col = col.Lerp(cloudB, wB * 0.32f);
                col = col.Lerp(coreDust, wDust * 0.26f);
                col.A = 1f;

                img.SetPixel(px, py, col);
            }
        }

        var tex = ImageTexture.CreateFromImage(img);
        _nebulaCache[palette.Id] = tex;
        return tex;
    }

    private void GenerateStars()
    {
        var rng = new Random(2026);
        // Capa 0: lejana (dim, pequeña)
        for (int i = 0; i < 110; i++)
        {
            _stars.Add(new Star(
                X: (float)rng.NextDouble() * AsteroidesSession.ArenaWidth,
                Y: (float)rng.NextDouble() * AsteroidesSession.ArenaHeight,
                Size: 0.9f + (float)rng.NextDouble() * 0.7f,
                Phase: (float)rng.NextDouble() * MathF.Tau,
                Bright: false,
                Layer: 0,
                TintMix: (float)rng.NextDouble()));
        }
        // Capa 1: media
        for (int i = 0; i < 64; i++)
        {
            _stars.Add(new Star(
                X: (float)rng.NextDouble() * AsteroidesSession.ArenaWidth,
                Y: (float)rng.NextDouble() * AsteroidesSession.ArenaHeight,
                Size: 1.3f + (float)rng.NextDouble() * 0.9f,
                Phase: (float)rng.NextDouble() * MathF.Tau,
                Bright: rng.NextDouble() < 0.35,
                Layer: 1,
                TintMix: (float)rng.NextDouble()));
        }
        // Capa 2: cercana (más grande y brillante)
        for (int i = 0; i < 32; i++)
        {
            _stars.Add(new Star(
                X: (float)rng.NextDouble() * AsteroidesSession.ArenaWidth,
                Y: (float)rng.NextDouble() * AsteroidesSession.ArenaHeight,
                Size: 2.0f + (float)rng.NextDouble() * 1.1f,
                Phase: (float)rng.NextDouble() * MathF.Tau,
                Bright: true,
                Layer: 2,
                TintMix: (float)rng.NextDouble()));
        }
    }

    private static float Wrap(float value, float max)
    {
        float m = value % max;
        return m < 0f ? m + max : m;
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
        float aw = AsteroidesSession.ArenaWidth;
        float ah = AsteroidesSession.ArenaHeight;
        bool hc = _palette.Id == SpacePaletteId.HighContrast;

        foreach (var s in _stars)
        {
            float parallaxFactor = s.Layer switch
            {
                0 => 0.03f,
                1 => 0.08f,
                _ => 0.16f
            };
            float driftX = ReducedMotion ? 0f : _animTime * (s.Layer + 1) * 1.8f;
            float sx = Wrap(s.X + _parallaxAccum.X * parallaxFactor - driftX, aw);
            float sy = Wrap(s.Y + _parallaxAccum.Y * parallaxFactor, ah);

            float twinkle = ReducedMotion ? 1f : (0.68f + 0.32f * MathF.Sin(_animTime * (1.4f + s.Layer * 0.7f) + s.Phase));
            Color baseCol = s.Bright ? _palette.StarBright : _palette.StarDim;
            if (!hc && s.TintMix > 0.72f)
            {
                baseCol = baseCol.Lerp(_palette.Accent, 0.30f);
            }
            float alpha = baseCol.A * twinkle * (s.Layer == 0 ? 0.70f : 1f);
            Color col = new(baseCol.R, baseCol.G, baseCol.B, alpha);
            var screenPos = ToScreen(new Vec2(sx, sy), offset, scale);
            float r = MathF.Max(0.9f, s.Size * scale);

            if (!hc && s.Layer == 2 && s.Size > 2.5f)
            {
                // Destello sutil en estrellas cercanas más brillantes
                DrawCircle(screenPos, r * 2.2f, new Color(col.R, col.G, col.B, alpha * 0.18f));
                DrawLine(screenPos + new GodotVec2(-r * 2.4f, 0), screenPos + new GodotVec2(r * 2.4f, 0), new Color(col.R, col.G, col.B, alpha * 0.40f), 1f);
                DrawLine(screenPos + new GodotVec2(0, -r * 2.4f), screenPos + new GodotVec2(0, r * 2.4f), new Color(col.R, col.G, col.B, alpha * 0.40f), 1f);
            }
            DrawCircle(screenPos, r, col);
        }
    }

    private void DrawArenaFrame(GodotVec2 offset, float w, float h)
    {
        Color gridCol = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.17f);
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

        DrawRect(new Rect2(offset, new GodotVec2(w, h)), new Color(_palette.Border, 0.72f), filled: false, width: 1.8f);

        // Soportes angulares luminosos en las 4 esquinas tácticas
        float br = MathF.Min(w, h) * 0.032f;
        var accent = new Color(_palette.Accent, 0.65f);
        DrawPolyline(new[] { offset + new GodotVec2(0, br), offset, offset + new GodotVec2(br, 0) }, accent, 2.4f);
        DrawPolyline(new[] { offset + new GodotVec2(w - br, 0), offset + new GodotVec2(w, 0), offset + new GodotVec2(w, br) }, accent, 2.4f);
        DrawPolyline(new[] { offset + new GodotVec2(0, h - br), offset + new GodotVec2(0, h), offset + new GodotVec2(br, h) }, accent, 2.4f);
        DrawPolyline(new[] { offset + new GodotVec2(w - br, h), offset + new GodotVec2(w, h), offset + new GodotVec2(w, h - br) }, accent, 2.4f);
    }

    private void DrawIdleDemoShip(GodotVec2 offset, float scale)
    {
        var center = new Vec2(AsteroidesSession.ArenaWidth * 0.5f, AsteroidesSession.ArenaHeight * 0.5f);
        var p = ToScreen(center, offset, scale);
        float r = 28f * scale;
        float angle = ReducedMotion ? -MathF.PI * 0.5f : _animTime * 0.35f;

        DrawCircle(p, r * 2.2f, new Color(_palette.ShieldRing, 0.06f));
        DrawDashedRing(p, r * 1.9f, new Color(_palette.ShieldRing, 0.30f), 24, angle * 0.6f, 4.5f);
        DrawDashedRing(p, r * 1.9f, _palette.ShieldRing, 24, angle * 0.6f, 1.8f);
        DrawDetailedShipHull(p, angle, r * 1.15f);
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

        // Estela sutil de plasma tras la nave en movimiento
        if (!ReducedMotion && _shipTrail.Count > 1)
        {
            for (int i = 1; i < _shipTrail.Count; i++)
            {
                if (AsteroidesSession.ToroidalDistance(_shipTrail[i - 1], _shipTrail[i]) > 200f)
                {
                    continue;
                }
                float t = i / (float)_shipTrail.Count;
                var a = ToScreen(_shipTrail[i - 1], offset, scale);
                var b = ToScreen(_shipTrail[i], offset, scale);
                DrawLine(a, b, new Color(_palette.Accent, t * 0.14f), MathF.Max(1.8f, r * 0.72f * t));
                DrawLine(a, b, new Color(_palette.ShipStroke, t * 0.28f), MathF.Max(1f, r * 0.28f * t));
            }
        }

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

        // Llama de propulsión multicapa (halo + cono exterior naranja/acento + núcleo azul-blanco)
        if (ship.IsThrusting)
        {
            Vec2 exhaustDir = -ship.ActiveThrust.Normalized();
            Vec2 perp = exhaustDir.Perpendicular();
            float flicker = ReducedMotion ? 0.65f : MathF.Abs(MathF.Sin(_animTime * 44f));
            float outerLen = (24f + 13f * flicker) * scale;
            float midLen = (17f + 8f * flicker) * scale;
            float coreLen = (10f + 5f * flicker) * scale;

            GodotVec2 exG = new(exhaustDir.X, exhaustDir.Y);
            GodotVec2 prG = new(perp.X, perp.Y);
            GodotVec2 nozzle = pos + exG * (r * 0.72f);

            // Halo difuso exterior
            DrawCircle(nozzle + exG * (outerLen * 0.42f), MathF.Max(4f, r * 0.78f), new Color(_palette.ThrustFlame, 0.22f));

            // Cono exterior cálido
            DrawColoredPolygon(new[]
            {
                nozzle + prG * (r * 0.44f),
                nozzle + exG * outerLen,
                nozzle - prG * (r * 0.44f)
            }, new Color(_palette.ThrustFlame, 0.85f));

            // Cono medio brillante
            DrawColoredPolygon(new[]
            {
                nozzle + prG * (r * 0.28f),
                nozzle + exG * midLen,
                nozzle - prG * (r * 0.28f)
            }, _palette.Warning);

            // Núcleo azul-blanco de alta temperatura
            Color coreBlue = _palette.Id == SpacePaletteId.PhosphorP31 ? new Color("#E0FFF0") : new Color("#E0F7FF");
            DrawColoredPolygon(new[]
            {
                nozzle + prG * (r * 0.16f),
                nozzle + exG * coreLen,
                nozzle - prG * (r * 0.16f)
            }, coreBlue);
        }

        // Chispas de freno inercial (Shift)
        if (ship.Braking && speed > 10f)
        {
            Vec2 velDir = ship.Velocity.Normalized();
            var brakePos = pos + new GodotVec2(velDir.X, velDir.Y) * (r * 1.18f);
            DrawCircle(brakePos, 8.5f * scale, new Color(_palette.Warning, 0.28f));
            DrawCircle(brakePos, 4.5f * scale, _palette.Warning);
            DrawCircle(brakePos, 2.1f * scale, Colors.White);
        }

        // Anillo de escudo giratorio punteado con resplandor
        if (ship.ShieldActive)
        {
            DrawCircle(pos, r * 1.62f, new Color(_palette.ShieldRing, 0.06f));
            float ringPhase = ReducedMotion ? 0f : _animTime * 1.4f;
            DrawDashedRing(pos, r * 1.65f, new Color(_palette.ShieldRing, 0.28f), 24, ringPhase, 4.8f);
            DrawDashedRing(pos, r * 1.65f, _palette.ShieldRing, 24, ringPhase, 2f);
        }

        bool blinkHide = !ReducedMotion && ship.IsInvulnerable && ((int)(_animTime * 16f) % 2 == 0);
        if (!blinkHide)
        {
            DrawDetailedShipHull(pos, ship.FacingAngle, r * 1.25f);
        }
        else
        {
            DrawDashedRing(pos, r * 1.35f, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.48f), 16, 0f, 1.6f);
        }
    }

    private void DrawDetailedShipHull(GodotVec2 center, float angle, float radius)
    {
        float c = MathF.Cos(angle);
        float s = MathF.Sin(angle);
        GodotVec2 Rot(float lx, float ly) =>
            new(center.X + (lx * c - ly * s) * radius, center.Y + (lx * s + ly * c) * radius);

        bool hc = _palette.Id == SpacePaletteId.HighContrast;

        // Góndolas motoras laterales traseras con boquilla brillante
        var nacPort = new[] { Rot(-0.12f, -0.44f), Rot(-0.82f, -0.48f), Rot(-0.88f, -0.26f), Rot(-0.18f, -0.24f) };
        var nacStbd = new[] { Rot(-0.12f, 0.44f), Rot(-0.82f, 0.48f), Rot(-0.88f, 0.26f), Rot(-0.18f, 0.24f) };
        DrawColoredPolygon(nacPort, _palette.ShipFill.Darkened(0.18f));
        DrawColoredPolygon(nacStbd, _palette.ShipFill.Darkened(0.32f));
        DrawCircle(Rot(-0.86f, -0.37f), radius * 0.14f, new Color(_palette.Accent, 0.55f));
        DrawCircle(Rot(-0.86f, 0.37f), radius * 0.14f, new Color(_palette.Accent, 0.55f));
        DrawCircle(Rot(-0.86f, -0.37f), radius * 0.06f, Colors.White);
        DrawCircle(Rot(-0.86f, 0.37f), radius * 0.06f, Colors.White);

        // Alas barridas sombreadas (babor iluminado, estribor sombreado)
        var wingPort = new[] { Rot(0.38f, -0.14f), Rot(-0.56f, -0.88f), Rot(-0.82f, -0.78f), Rot(-0.46f, -0.18f) };
        var wingStbd = new[] { Rot(0.38f, 0.14f), Rot(-0.56f, 0.88f), Rot(-0.82f, 0.78f), Rot(-0.46f, 0.18f) };
        DrawColoredPolygon(wingPort, hc ? _palette.ShipFill : _palette.ShipFill.Lightened(0.18f));
        DrawColoredPolygon(wingStbd, hc ? _palette.ShipFill : _palette.ShipFill.Darkened(0.18f));

        // Franjas de acento en las puntas de las alas
        DrawLine(Rot(-0.46f, -0.78f), Rot(-0.74f, -0.72f), _palette.ShipStroke, MathF.Max(1.8f, radius * 0.08f));
        DrawLine(Rot(-0.46f, 0.78f), Rot(-0.74f, 0.72f), _palette.ShipStroke, MathF.Max(1.8f, radius * 0.08f));

        // Fuselaje central principal
        var hull = new[]
        {
            Rot(1.18f, 0f),
            Rot(0.32f, -0.28f),
            Rot(-0.58f, -0.30f),
            Rot(-0.44f, 0f),
            Rot(-0.58f, 0.30f),
            Rot(0.32f, 0.28f)
        };
        DrawColoredPolygon(hull, _palette.ShipFill);

        // Sombreado facetado del fuselaje
        if (!hc)
        {
            DrawColoredPolygon(new[] { Rot(1.18f, 0f), Rot(0.32f, -0.28f), Rot(-0.58f, -0.30f), Rot(-0.44f, 0f) }, _palette.ShipFill.Lightened(0.24f));
            DrawColoredPolygon(new[] { Rot(1.18f, 0f), Rot(-0.44f, 0f), Rot(-0.58f, 0.30f), Rot(0.32f, 0.28f) }, _palette.ShipFill.Darkened(0.16f));
        }

        // Contorno exterior nítido del perfil completo
        var outline = new[]
        {
            Rot(1.18f, 0f),
            Rot(0.38f, -0.14f),
            Rot(-0.56f, -0.88f),
            Rot(-0.82f, -0.78f),
            Rot(-0.54f, -0.30f),
            Rot(-0.44f, 0f),
            Rot(-0.54f, 0.30f),
            Rot(-0.82f, 0.78f),
            Rot(-0.56f, 0.88f),
            Rot(0.38f, 0.14f)
        };
        DrawClosedPolyline(outline, _palette.ShipStroke, hc ? 2.6f : 2.1f);

        // Cabina tintada con reflejo especular
        var canopy = new[]
        {
            Rot(0.56f, 0f),
            Rot(0.18f, -0.16f),
            Rot(-0.18f, -0.11f),
            Rot(-0.22f, 0f),
            Rot(-0.18f, 0.11f),
            Rot(0.18f, 0.16f)
        };
        Color glassBase = hc ? _palette.Accent : _palette.Accent.Darkened(0.38f);
        DrawColoredPolygon(canopy, glassBase);
        DrawClosedPolyline(canopy, _palette.Accent.Lightened(0.25f), 1.3f);
        DrawLine(Rot(0.36f, -0.06f), Rot(0.02f, -0.09f), new Color(Colors.White, 0.65f), MathF.Max(1.2f, radius * 0.055f));
    }

    private CraterDef[] GetOrCreateCraters(Asteroid a)
    {
        var key = (a.ShapeSeed, a.Size);
        if (_craterCache.TryGetValue(key, out var cached))
        {
            return cached;
        }
        if (_craterCache.Count > 512)
        {
            _craterCache.Clear();
        }

        // Generar cráteres deterministas anclados al ShapeSeed del asteroide
        var rng = new Random(a.ShapeSeed ^ 0x5A3C9);
        int count = a.Size switch
        {
            AsteroidSize.Colosal => 6,
            AsteroidSize.Grande => 4,
            AsteroidSize.Mediano => 3,
            _ => 1
        };

        var list = new List<CraterDef>(count);
        for (int attempt = 0; attempt < count * 8 && list.Count < count; attempt++)
        {
            float ang = (float)rng.NextDouble() * MathF.Tau;
            float dist = (float)rng.NextDouble() * 0.44f;
            float lx = MathF.Cos(ang) * dist;
            float ly = MathF.Sin(ang) * dist;
            float cr = a.Size switch
            {
                AsteroidSize.Colosal => 0.11f + (float)rng.NextDouble() * 0.11f,
                AsteroidSize.Grande => 0.12f + (float)rng.NextDouble() * 0.11f,
                AsteroidSize.Mediano => 0.14f + (float)rng.NextDouble() * 0.10f,
                _ => 0.18f + (float)rng.NextDouble() * 0.08f
            };

            bool overlap = false;
            foreach (var existing in list)
            {
                float dx = existing.LocalX - lx;
                float dy = existing.LocalY - ly;
                if (dx * dx + dy * dy < (existing.Radius + cr + 0.06f) * (existing.Radius + cr + 0.06f))
                {
                    overlap = true;
                    break;
                }
            }
            if (!overlap)
            {
                list.Add(new CraterDef(lx, ly, cr, 0.55f + (float)rng.NextDouble() * 0.35f));
            }
        }

        var arr = list.ToArray();
        _craterCache[key] = arr;
        return arr;
    }

    private void DrawAsteroids(GodotVec2 offset, float scale)
    {
        if (_session == null)
        {
            return;
        }
        bool hc = _palette.Id == SpacePaletteId.HighContrast;

        foreach (var a in _session.Asteroids)
        {
            if (!a.Alive)
            {
                continue;
            }

            // Estela azul resplandeciente para asteroides Helados
            if (a.Kind == AsteroidKind.Helado && a.IceTrail.Count > 1)
            {
                for (int i = 1; i < a.IceTrail.Count; i++)
                {
                    if (AsteroidesSession.ToroidalDistance(a.IceTrail[i - 1], a.IceTrail[i]) > 200f)
                    {
                        continue;
                    }
                    float ratio = i / (float)a.IceTrail.Count;
                    float alpha = ratio * 0.42f;
                    Color trailCol = new(_palette.IceStroke.R, _palette.IceStroke.G, _palette.IceStroke.B, alpha);
                    DrawLine(
                        ToScreen(a.IceTrail[i - 1], offset, scale),
                        ToScreen(a.IceTrail[i], offset, scale),
                        trailCol,
                        MathF.Max(1.5f, a.Radius * scale * 0.28f * ratio));
                }
            }

            var pos = ToScreen(a.Position, offset, scale);
            float r = a.Radius * scale;
            int vertCount = a.VertexOffsets.Count;
            var poly = new GodotVec2[vertCount];
            float c = MathF.Cos(a.Rotation);
            float s = MathF.Sin(a.Rotation);
            for (int i = 0; i < vertCount; i++)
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

            // Resplandor ambiental sutil para rocas especiales
            if (!hc && a.Kind == AsteroidKind.Volatil)
            {
                float pGlow = ReducedMotion ? 0.55f : 0.45f + 0.35f * MathF.Sin(a.PulsePhase);
                DrawCircle(pos, r * 1.24f, new Color(_palette.VolatileCore, 0.14f * pGlow));
            }
            else if (!hc && a.Kind == AsteroidKind.Helado)
            {
                DrawCircle(pos, r * 1.15f, new Color(_palette.IceStroke, 0.10f));
            }

            // Cuerpo facetado con iluminación direccional arriba-izquierda
            DrawColoredPolygon(poly, fill);
            if (!hc)
            {
                // Vértice interior desplazado hacia la luz para simular relieve rocoso 3D
                var apex = pos + LightDir * (r * 0.22f);
                for (int i = 0; i < vertCount; i++)
                {
                    var p0 = poly[i];
                    var p1 = poly[(i + 1) % vertCount];
                    var mid = (p0 + p1) * 0.5f - pos;
                    float len = mid.Length();
                    var normal = len > 1e-4f ? mid / len : new GodotVec2(1, 0);
                    float ndotl = normal.Dot(LightDir); // [-1, 1]

                    Color facetCol = ndotl >= 0f
                        ? fill.Lightened(0.08f + ndotl * (a.Kind == AsteroidKind.Metalico ? 0.34f : 0.24f))
                        : fill.Darkened(0.08f + (-ndotl) * 0.32f);
                    DrawColoredPolygon(new[] { apex, p0, p1 }, facetCol);
                }
            }

            // Cráteres procedurales anclados al asteroide que giran con él
            if (a.Kind != AsteroidKind.Helado)
            {
                var craters = GetOrCreateCraters(a);
                foreach (var cr in craters)
                {
                    float rx = cr.LocalX * c - cr.LocalY * s;
                    float ry = cr.LocalX * s + cr.LocalY * c;
                    var cp = new GodotVec2(pos.X + rx * r, pos.Y + ry * r);
                    float crR = MathF.Max(2.2f, cr.Radius * r);

                    // Cuenco sombreado (la pared superior-izquierda interior recibe sombra)
                    DrawCircle(cp, crR, fill.Darkened(hc ? 0.0f : 0.34f * cr.Depth));
                    if (!hc)
                    {
                        DrawCircle(cp + LightDir * (crR * 0.22f), crR * 0.80f, fill.Darkened(0.48f * cr.Depth));
                    }
                    // Borde inferior-derecho iluminado por luz direccional
                    float shadowRimAngle = MathF.Atan2(-LightDir.Y, -LightDir.X);
                    DrawArc(cp, crR * 0.92f, shadowRimAngle - 1.1f, shadowRimAngle + 1.1f, 10, stroke.Lightened(0.10f) * new Color(1, 1, 1, 0.45f), MathF.Max(1.0f, 1.4f * scale));
                }
            }

            // Iluminación de contorno (rim light arriba-izquierda + sombra abajo-derecha)
            DrawClosedPolyline(poly, stroke, a.Kind == AsteroidKind.Metalico ? 2.4f : 1.8f);
            if (!hc)
            {
                for (int i = 0; i < vertCount; i++)
                {
                    var p0 = poly[i];
                    var p1 = poly[(i + 1) % vertCount];
                    var mid = (p0 + p1) * 0.5f - pos;
                    float len = mid.Length();
                    var normal = len > 1e-4f ? mid / len : new GodotVec2(1, 0);
                    float ndotl = normal.Dot(LightDir);
                    if (ndotl > 0.25f)
                    {
                        var rimCol = a.Kind == AsteroidKind.Helado
                            ? Colors.White
                            : stroke.Lightened(0.42f);
                        DrawLine(p0, p1, new Color(rimCol, 0.55f + ndotl * 0.35f), MathF.Max(1.8f, 2.8f * scale));
                    }
                    else if (ndotl < -0.35f)
                    {
                        DrawLine(p0, p1, new Color(0f, 0f, 0f, 0.42f), MathF.Max(1.5f, 2.4f * scale));
                    }
                }
            }

            // Detalles específicos por tipo de asteroide
            if (a.Kind == AsteroidKind.Metalico)
            {
                // Brillo especular metálico
                Color sheen = new(1f, 1f, 1f, 0.28f);
                DrawLine(pos + new GodotVec2(-r * 0.46f, -r * 0.34f), pos + new GodotVec2(r * 0.24f, -r * 0.12f), sheen, MathF.Max(1.5f, 3.2f * scale));
                // Grietas incandescentes según DamageRatio
                int cracks = (int)MathF.Ceiling(a.DamageRatio * 4f);
                for (int k = 0; k < cracks; k++)
                {
                    float ang = a.Rotation + k * (MathF.Tau / 4f) + 0.3f;
                    var p1 = pos + new GodotVec2(MathF.Cos(ang), MathF.Sin(ang)) * (r * 0.12f);
                    var p2 = pos + new GodotVec2(MathF.Cos(ang + 0.22f), MathF.Sin(ang + 0.22f)) * (r * 0.46f);
                    var p3 = pos + new GodotVec2(MathF.Cos(ang - 0.1f), MathF.Sin(ang - 0.1f)) * (r * 0.78f);
                    var pts = new[] { p1, p2, p3 };
                    DrawPolyline(pts, new Color(_palette.MetalCrack, 0.38f), 4.2f);
                    DrawPolyline(pts, _palette.MetalCrack, 1.8f);
                }
            }
            else if (a.Kind == AsteroidKind.Helado)
            {
                // Brillo cristalino interno
                DrawLine(pos + new GodotVec2(-r * 0.32f, -r * 0.42f), pos + new GodotVec2(r * 0.12f, -r * 0.06f), new Color(Colors.White, 0.42f), MathF.Max(1.2f, 2.2f * scale));
                DrawLine(pos + new GodotVec2(-r * 0.10f, -r * 0.50f), pos + new GodotVec2(r * 0.26f, -r * 0.22f), new Color(_palette.IceStroke, 0.55f), MathF.Max(1f, 1.5f * scale));
            }
            else if (a.Kind == AsteroidKind.Volatil)
            {
                float pulse = ReducedMotion ? 0.46f : (0.34f + 0.18f * MathF.Sin(a.PulsePhase));
                // Fisuras de magma radiales
                for (int k = 0; k < 3; k++)
                {
                    float ang = a.Rotation + k * (MathF.Tau / 3f);
                    var vEnd = pos + new GodotVec2(MathF.Cos(ang), MathF.Sin(ang)) * (r * 0.72f);
                    DrawLine(pos, vEnd, new Color(_palette.VolatileStroke, 0.48f), 3.0f);
                    DrawLine(pos, vEnd, _palette.VolatileCore, 1.2f);
                }
                DrawCircle(pos, r * (pulse + 0.20f), new Color(_palette.VolatileCore, 0.26f));
                DrawCircle(pos, r * pulse, _palette.VolatileCore);
                DrawCircle(pos, r * pulse * 0.50f, _palette.Warning);
                DrawArc(pos, r * (pulse + 0.18f), 0f, MathF.Tau, 18, _palette.VolatileStroke, 1.5f);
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
            float len = p.Piercing ? 32f : 18f;
            var a = ToScreen(p.Position - dir * len, offset, scale);
            var b = ToScreen(p.Position, offset, scale);
            float baseW = p.Piercing ? 4.4f * scale : 3.0f * scale;

            if (AsteroidesSession.ToroidalDistance(p.Position - dir * len, p.Position) < 200f)
            {
                // Halo exterior difuso + haz saturado + núcleo blanco candente
                DrawLine(a, b, new Color(col, 0.22f), baseW * 3.1f);
                DrawLine(a, b, new Color(col, 0.55f), baseW * 1.65f);
                DrawLine(a, b, col, baseW);
                DrawLine(a + (b - a) * 0.25f, b, Colors.White, MathF.Max(1.2f, baseW * 0.42f));
            }
            float tipR = MathF.Max(2.2f, p.Radius * scale * 0.85f);
            DrawCircle(b, tipR * 2.1f, new Color(col, 0.26f));
            DrawCircle(b, tipR * 1.1f, col);
            DrawCircle(b, tipR * 0.58f, Colors.White);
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

            // Halo exterior + anillo giratorio
            DrawCircle(pos, r * 1.55f, new Color(col.R, col.G, col.B, 0.12f));
            DrawCircle(pos, r, new Color(col.R, col.G, col.B, 0.26f));
            float rot = ReducedMotion ? 0f : _animTime * 1.6f + p.Id;
            DrawDashedRing(pos, r * 1.18f, new Color(col, 0.55f), 12, rot, 1.5f);
            DrawArc(pos, r, 0f, MathF.Tau, 22, col, 2.2f);
            if (font != null)
            {
                int fontSize = Math.Max(10, (int)(13 * scale));
                DrawString(font, pos + new GodotVec2(-r * 0.55f, fontSize * 0.35f), tag, HorizontalAlignment.Left, -1, fontSize, col.Lightened(0.25f));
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
            float t = e.Progress;
            float alpha = 1f - t;
            Color col = e.IsPulse
                ? _palette.PowerPulse
                : e.Kind switch
                {
                    AsteroidKind.Volatil => _palette.VolatileCore,
                    AsteroidKind.Helado => _palette.IceStroke,
                    AsteroidKind.Metalico => _palette.MetalCrack,
                    _ => _palette.Accent
                };
            float rad = e.Radius * scale;

            if (e.IsShockwave)
            {
                // Anillos de choque concéntricos con halo de bloom
                float ringAlpha = alpha * (ReducedMotion ? 0.55f : 0.92f);
                DrawArc(pos, rad, 0f, MathF.Tau, 40, new Color(col, ringAlpha * 0.24f), MathF.Max(3f, (e.IsPulse ? 14f : 10f) * alpha));
                DrawArc(pos, rad, 0f, MathF.Tau, 40, new Color(col, ringAlpha), MathF.Max(1.6f, (e.IsPulse ? 4.4f : 3.0f) * alpha));
                DrawArc(pos, rad * 0.78f, 0f, MathF.Tau, 32, new Color(Colors.White, ringAlpha * 0.52f), MathF.Max(1f, 1.8f * alpha));
            }
            else if (!ReducedMotion)
            {
                DrawCircle(pos, rad * 0.65f, new Color(col, alpha * 0.22f));
                DrawArc(pos, rad, 0f, MathF.Tau, 28, new Color(col, alpha * 0.30f), 6.5f * alpha + 1.5f);
                DrawArc(pos, rad, 0f, MathF.Tau, 28, new Color(col, alpha * 0.85f), 2.2f);
                if (t < 0.35f)
                {
                    float flash = 1f - t / 0.35f;
                    DrawCircle(pos, rad * 0.42f * flash, new Color(Colors.White, flash * 0.72f));
                }

                // Destellos de chispas calientes deterministas que irradian hacia afuera
                int seed = ((int)e.Position.X * 73856093) ^ ((int)e.Position.Y * 19349663) ^ (int)(e.MaxRadius * 13f);
                for (int i = 0; i < 8; i++)
                {
                    float ang = ((seed + i * 131) & 0x3FF) / 1024f * MathF.Tau;
                    float spd = 0.72f + (i % 3) * 0.22f;
                    float r0 = rad * (0.48f + t * 0.42f) * spd;
                    float r1 = r0 + MathF.Max(3f, 9f * scale * alpha);
                    var dir = new GodotVec2(MathF.Cos(ang), MathF.Sin(ang));
                    DrawLine(pos + dir * r0, pos + dir * r1, new Color(_palette.Warning, alpha * 0.82f), MathF.Max(1.2f, 2.0f * scale * alpha));
                }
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
                float r = MathF.Max(1.2f, d.Size * scale);
                DrawCircle(pos, r * 2.1f, new Color(col.R, col.G, col.B, d.Alpha * 0.28f));
                DrawCircle(pos, r, col);
                DrawCircle(pos, r * 0.48f, new Color(Colors.White, d.Alpha * 0.85f));
            }
            else
            {
                float r = d.Size * scale;
                float c = MathF.Cos(d.Rotation);
                float s = MathF.Sin(d.Rotation);
                var p1 = pos + new GodotVec2(c * r, s * r);
                var p2 = pos + new GodotVec2(-s * r * 0.7f, c * r * 0.7f);
                var p3 = pos + new GodotVec2(-c * r * 0.8f, -s * r * 0.6f);
                DrawColoredPolygon(new[] { p1, p2, p3 }, col.Darkened(0.20f));
                DrawLine(p1, p2, col, 1.3f);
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
            col.A = 0.88f;
            float sz = MathF.Max(4.5f, 6.5f * scale);
            DrawCircle(markerPos, sz * 1.5f, new Color(col.R, col.G, col.B, 0.24f));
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
