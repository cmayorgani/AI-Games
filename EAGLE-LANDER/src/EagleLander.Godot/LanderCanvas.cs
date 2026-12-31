using System;
using System.Collections.Generic;
using EagleLander.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace EagleLander.GodotUi;

/// <summary>
/// Lienzo 2D principal de Eagle Lander: cielo/atmósfera por astro, terreno y plataformas,
/// minimapa superior con flecha hacia el pad más cercano, arco balístico, PathHistory,
/// polvo de regolito &lt; 30 m, niebla en Titán, LEM vectorial detallado y partículas de explosión.
/// </summary>
public partial class LanderCanvas : Control
{
    private sealed class Particle
    {
        public float X;
        public float Y;
        public float Vx;
        public float Vy;
        public float Radius;
        public float Life;
        public float MaxLife;
        public Color Color;
        public bool IsDebris;
        public float Rotation;
        public float Spin;
    }

    private sealed class StarPoint
    {
        public float Nx;
        public float Ny;
        public float Radius;
        public float Alpha;
        public float Phase;
    }

    private LanderSession? _session;
    private GamePalette _palette = GameTheme.ApolloP31;
    private readonly List<StarPoint> _stars = new();
    private readonly List<Particle> _explosionParticles = new();
    private readonly List<Particle> _dustParticles = new();
    private readonly Random _rng = new(1969);

    private double _cameraX = LanderSession.WorldWidth * 0.5;
    private double _cameraGroundY = 1900.0;
    private double _cameraZoom = LanderSession.FarZoom;
    private double _userZoomFactor = 1.0;
    private double _explosionElapsed;
    private float _animTime;
    private bool _explosionTriggered;

    public bool ReducedMotion { get; set; }
    public double UserZoomFactor => _userZoomFactor;

    public override void _Ready()
    {
        ClipContents = true;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.Click;

        var starRng = new Random(12);
        for (int i = 0; i < 110; i++)
        {
            _stars.Add(new StarPoint
            {
                Nx = (float)starRng.NextDouble(),
                Ny = (float)(starRng.NextDouble() * 0.72),
                Radius = starRng.Next(3) == 0 ? 2.0f : 1.1f,
                Alpha = 0.35f + (float)starRng.NextDouble() * 0.6f,
                Phase = (float)(starRng.NextDouble() * Math.Tau)
            });
        }
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void AttachSession(LanderSession session)
    {
        _session = session;
        _explosionParticles.Clear();
        _dustParticles.Clear();
        _explosionTriggered = false;
        _explosionElapsed = 0.0;
        _userZoomFactor = 1.0;
        _cameraZoom = LanderSession.FarZoom;
        _cameraX = LanderSession.CameraXForView(session.X, _cameraZoom);
        _cameraGroundY = session.GroundAt(session.X);
        QueueRedraw();
    }

    public void ResetViewZoom()
    {
        _userZoomFactor = 1.0;
        QueueRedraw();
    }

    public void UpdateVisuals(float dt)
    {
        _animTime += dt;
        if (_session == null)
        {
            return;
        }

        double autoZoom = LanderSession.ZoomForAltitude(_session.AltitudeUnits, _session.InitialAltitudeUnits);
        double targetZoom = Math.Clamp(autoZoom * _userZoomFactor, 0.16, 1.45);
        double targetX = LanderSession.CameraXForView(_session.X, targetZoom);
        double targetGround = _session.SurfaceYAt(_session.X);

        double smooth = ReducedMotion ? 1.0 : (1.0 - Math.Exp(-3.4 * dt));
        _cameraZoom += (targetZoom - _cameraZoom) * smooth;
        _cameraX += (targetX - _cameraX) * smooth;
        _cameraGroundY += (targetGround - _cameraGroundY) * smooth;

        // Polvo de regolito / rocío marino bajo 30 m con motor encendido
        if (_session.Phase == LanderPhase.Running && _session.RegolithDustIntensity > 0.02 && !ReducedMotion)
        {
            int spawnCount = Math.Max(1, (int)Math.Round(_session.RegolithDustIntensity * 4));
            double groundY = _session.SurfaceYAt(_session.X);
            Color dustColor = _session.Body.HasOcean
                ? new Color("#BAE6FD")
                : new Color(_session.Body.TerrainRidgeHex);

            for (int i = 0; i < spawnCount; i++)
            {
                float dir = _rng.Next(2) == 0 ? -1.0f : 1.0f;
                float speed = (float)(45.0 + _rng.NextDouble() * 145.0 * _session.RegolithDustIntensity);
                float life = 0.35f + (float)_rng.NextDouble() * 0.45f;
                _dustParticles.Add(new Particle
                {
                    X = (float)_session.X + dir * (float)(_rng.NextDouble() * 18.0),
                    Y = (float)groundY - 3.0f,
                    Vx = dir * speed,
                    Vy = -(float)(12.0 + _rng.NextDouble() * 48.0 * _session.RegolithDustIntensity),
                    Radius = 2.5f + (float)(_rng.NextDouble() * 4.5),
                    Life = life,
                    MaxLife = life,
                    Color = dustColor
                });
            }
        }

        UpdateParticles(_dustParticles, dt, gravityUnits: 38.0f, drag: 1.2f);

        // Explosión al estrellarse
        if (_session.Phase == LanderPhase.Crashed)
        {
            if (!_explosionTriggered)
            {
                _explosionTriggered = true;
                SpawnExplosion(_session.X, _session.Y);
            }
            _explosionElapsed += dt;
            UpdateParticles(_explosionParticles, dt, gravityUnits: (float)(_session.Body.GravityMps2 * LanderSession.Scale * 0.25), drag: 0.55f);
        }

        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelUp)
            {
                _userZoomFactor = Math.Clamp(_userZoomFactor * 1.12, 0.50, 2.50);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.Pressed && mb.ButtonIndex == MouseButton.WheelDown)
            {
                _userZoomFactor = Math.Clamp(_userZoomFactor / 1.12, 0.50, 2.50);
                QueueRedraw();
                AcceptEvent();
            }
            else if (mb.DoubleClick && mb.ButtonIndex == MouseButton.Left)
            {
                ResetViewZoom();
                AcceptEvent();
            }
        }
    }

    private void SpawnExplosion(double x, double y)
    {
        _explosionElapsed = 0.0;
        _explosionParticles.Clear();
        int count = ReducedMotion ? 22 : 110;
        Color[] colors =
        {
            new("#FFE07A"),
            new("#FF7A2B"),
            new("#F23817"),
            new("#BFCFC7"),
            new("#73B8BF")
        };

        for (int i = 0; i < count; i++)
        {
            double angle = _rng.NextDouble() * Math.Tau;
            double speed = 85.0 + _rng.NextDouble() * (ReducedMotion ? 240.0 : 540.0);
            float life = (ReducedMotion ? 0.35f : 0.60f) + (float)_rng.NextDouble() * (ReducedMotion ? 0.30f : 1.05f);
            _explosionParticles.Add(new Particle
            {
                X = (float)x,
                Y = (float)y,
                Vx = (float)(Math.Cos(angle) * speed),
                Vy = (float)(Math.Sin(angle) * speed),
                Radius = 2.5f + (float)_rng.NextDouble() * 5.8f,
                Life = life,
                MaxLife = life,
                Color = colors[_rng.Next(colors.Length)],
                IsDebris = _rng.NextDouble() < 0.28,
                Rotation = (float)(_rng.NextDouble() * Math.Tau),
                Spin = (float)(_rng.NextDouble() * 18.0 - 9.0)
            });
        }
    }

    private static void UpdateParticles(List<Particle> list, float dt, float gravityUnits, float drag)
    {
        for (int i = list.Count - 1; i >= 0; i--)
        {
            var p = list[i];
            p.Life -= dt;
            if (p.Life <= 0.0f)
            {
                list.RemoveAt(i);
                continue;
            }
            p.Vy += gravityUnits * dt;
            p.Vx *= Math.Max(0.0f, 1.0f - drag * dt);
            p.X += p.Vx * dt;
            p.Y += p.Vy * dt;
            p.Rotation += p.Spin * dt;
        }
    }

    public override void _Draw()
    {
        var size = Size;
        if (size.X <= 10 || size.Y <= 10)
        {
            return;
        }

        if (_session == null)
        {
            DrawRect(new Rect2(GodotVec2.Zero, size), _palette.SpaceBackground);
            return;
        }

        float viewScaleX = size.X / (float)LanderSession.ViewWidth;
        float viewScaleY = size.Y / (float)LanderSession.ViewHeight;
        float worldToScreenScale = Math.Min(viewScaleX, viewScaleY) * (float)_cameraZoom;
        float viewWidthWorld = size.X / Math.Max(0.05f, worldToScreenScale);
        float viewHeightWorld = size.Y / Math.Max(0.05f, worldToScreenScale);
        float groundScreenRatio = 0.80f;

        // Fondo de cielo / atmósfera según astro
        var skyTop = _palette.Id == GamePaletteId.HighContrast ? new Color("#000000") : new Color(_session.Body.SkyTopHex);
        var skyBot = _palette.Id == GamePaletteId.HighContrast ? new Color("#0A0A12") : new Color(_session.Body.SkyBottomHex);
        DrawGradientSky(size, skyTop, skyBot);

        // Estrellas (tenues en atmósferas densas)
        float starVisibility = Mathf.Clamp(1.0f - (float)_session.Body.FogDensity * 1.45f, 0.12f, 1.0f);
        foreach (var s in _stars)
        {
            float twinkle = ReducedMotion ? 1.0f : (0.75f + 0.25f * Mathf.Sin(_animTime * 2.1f + s.Phase));
            var c = new Color(0.86f, 0.94f, 0.92f, s.Alpha * twinkle * starVisibility);
            DrawCircle(new GodotVec2(s.Nx * size.X, s.Ny * size.Y), s.Radius, c);
        }

        GodotVec2 WorldToScreen(double wx, double wy)
        {
            float sx = size.X * 0.5f + (float)(wx - _cameraX) * worldToScreenScale;
            float sy = size.Y * groundScreenRatio + (float)(wy - _cameraGroundY) * worldToScreenScale;
            return new GodotVec2(sx, sy);
        }

        double leftEdge = Math.Max(0.0, _cameraX - viewWidthWorld * 0.55);
        double rightEdge = Math.Min(LanderSession.WorldWidth, _cameraX + viewWidthWorld * 0.55);
        double topEdge = Math.Max(0.0, _cameraGroundY - viewHeightWorld * (groundScreenRatio + 0.1));
        double bottomEdge = Math.Min(LanderSession.WorldHeight, _cameraGroundY + viewHeightWorld * (1.0 - groundScreenRatio + 0.1));

        // Cuadrícula táctica sutil
        for (double gx = Math.Floor(leftEdge / 250.0) * 250.0; gx <= rightEdge; gx += 250.0)
        {
            var p1 = WorldToScreen(gx, topEdge);
            var p2 = WorldToScreen(gx, bottomEdge);
            DrawLine(p1, p2, _palette.GridLine, 1.0f);
        }
        for (double gy = Math.Floor(topEdge / 250.0) * 250.0; gy <= bottomEdge; gy += 250.0)
        {
            var p1 = WorldToScreen(leftEdge, gy);
            var p2 = WorldToScreen(rightEdge, gy);
            DrawLine(p1, p2, _palette.GridLine, 1.0f);
        }

        // Océano / lagos de metano (Tierra / Titán)
        if (_session.Body.HasOcean)
        {
            float oceanLevel = 2050.0f;
            var oceanLeft = WorldToScreen(leftEdge, oceanLevel);
            var oceanRight = WorldToScreen(rightEdge, oceanLevel);
            Color oceanFill = _session.Body.Id == "titan"
                ? new Color(0.24f, 0.16f, 0.07f, 0.85f)
                : new Color(0.06f, 0.24f, 0.42f, 0.90f);
            DrawRect(new Rect2(oceanLeft.X, oceanLeft.Y, oceanRight.X - oceanLeft.X, size.Y - oceanLeft.Y + 40.0f), oceanFill);

            // Olas sutiles
            Color waveColor = _session.Body.Id == "titan"
                ? new Color(0.85f, 0.65f, 0.30f, 0.45f)
                : new Color(0.55f, 0.86f, 1.0f, 0.55f);
            float waveStep = 42.0f;
            for (double wx = Math.Floor(leftEdge / waveStep) * waveStep; wx < rightEdge; wx += waveStep)
            {
                double phase = ReducedMotion ? 0.0 : _animTime * 2.4;
                double dy1 = Math.Sin(wx * 0.025 + phase) * 5.0;
                double dy2 = Math.Sin((wx + waveStep) * 0.025 + phase) * 5.0;
                DrawLine(WorldToScreen(wx, oceanLevel + dy1), WorldToScreen(wx + waveStep, oceanLevel + dy2), waveColor, 2.0f);
            }
        }

        // Polígono del terreno y cresta nítida
        var terrain = _session.Terrain;
        int firstIdx = Math.Max(0, (int)(leftEdge / LanderSession.TerrainStep) - 1);
        int lastIdx = Math.Min(terrain.Count - 1, (int)(rightEdge / LanderSession.TerrainStep) + 2);
        if (lastIdx > firstIdx && !_session.Body.HasMovingBarge)
        {
            var poly = new GodotVec2[(lastIdx - firstIdx + 1) + 2];
            var ridge = new GodotVec2[lastIdx - firstIdx + 1];
            int k = 0;
            for (int i = firstIdx; i <= lastIdx; i++)
            {
                var sp = WorldToScreen(terrain[i].X, terrain[i].Y);
                poly[k] = sp;
                ridge[k] = sp;
                k++;
            }
            poly[k++] = WorldToScreen(terrain[lastIdx].X, LanderSession.WorldHeight + 300.0);
            poly[k] = WorldToScreen(terrain[firstIdx].X, LanderSession.WorldHeight + 300.0);

            DrawColoredPolygon(poly, new Color(_session.Body.TerrainFillHex));
            DrawPolyline(ridge, new Color(_session.Body.TerrainRidgeHex), 2.8f, true);
        }

        // Plataformas de aterrizaje (PAD x1/x2/x3 y BARCAZA en Tierra)
        var font = ThemeDB.FallbackFont;
        var padAccent = new Color(_session.Body.PadAccentHex);
        foreach (var pad in _session.Pads)
        {
            if (pad.X2 < leftEdge - 60 || pad.X1 > rightEdge + 60)
            {
                continue;
            }
            var pLeft = WorldToScreen(pad.X1, pad.Y);
            var pRight = WorldToScreen(pad.X2, pad.Y);
            float padW = Math.Max(8.0f, pRight.X - pLeft.X);

            if (pad.IsMovingBarge)
            {
                var hull = new Rect2(pLeft.X - 10, pLeft.Y, padW + 20, 22);
                DrawRect(hull, new Color("#1E293B"));
                DrawRect(hull, new Color("#94A3B8"), false, 2.0f);
                var deck = new Rect2(pLeft.X, pLeft.Y - 6, padW, 7);
                DrawRect(deck, new Color("#334155"));
            }

            // Halo de aproximación seguro
            var glowRect = new Rect2(pLeft.X, pLeft.Y - 20.0f, padW, 20.0f);
            DrawRect(glowRect, new Color(padAccent.R, padAccent.G, padAccent.B, 0.24f));
            DrawLine(new GodotVec2(pLeft.X, pLeft.Y - 2.0f), new GodotVec2(pRight.X, pRight.Y - 2.0f), padAccent, 4.5f);

            // Balizas laterales
            float poleH = 26.0f;
            DrawLine(new GodotVec2(pLeft.X, pLeft.Y - poleH), new GodotVec2(pLeft.X, pLeft.Y + 4.0f), padAccent.Lightened(0.3f), 2.5f);
            DrawLine(new GodotVec2(pRight.X, pRight.Y - poleH), new GodotVec2(pRight.X, pRight.Y + 4.0f), padAccent.Lightened(0.3f), 2.5f);

            float beaconAlpha = ReducedMotion ? 0.9f : (0.55f + 0.45f * MathF.Sin(_animTime * 4.2f + pad.Index));
            var beaconColor = new Color(padAccent.R, padAccent.G, padAccent.B, beaconAlpha);
            DrawCircle(new GodotVec2(pLeft.X, pLeft.Y - poleH), 4.0f, beaconColor);
            DrawCircle(new GodotVec2(pRight.X, pRight.Y - poleH), 4.0f, beaconColor);

            // Etiqueta legible PAD x1 / x2 / x3
            string label = pad.Label;
            int fontSize = 13;
            float textW = font.GetStringSize(label, HorizontalAlignment.Left, -1, fontSize).X;
            DrawString(font, new GodotVec2((pLeft.X + pRight.X - textW) * 0.5f, pLeft.Y - 26.0f), label, HorizontalAlignment.Left, -1, fontSize, _palette.TextPrimary);
        }

        // Ruta histórica (PathHistory)
        if (_session.PathHistory.Count >= 2)
        {
            var pathPts = new GodotVec2[_session.PathHistory.Count];
            for (int i = 0; i < _session.PathHistory.Count; i++)
            {
                pathPts[i] = WorldToScreen(_session.PathHistory[i].X, _session.PathHistory[i].Y);
            }
            DrawPolyline(pathPts, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.55f), 2.0f, true);
        }

        // Arco balístico predictivo punteado
        if (_session.Phase == LanderPhase.Running || _session.Phase == LanderPhase.Ready)
        {
            var arc = _session.ComputeBallisticArc(28, 0.25);
            for (int i = 1; i < arc.Count; i++)
            {
                if (i % 2 == 1)
                {
                    var a = WorldToScreen(arc[i - 1].X, arc[i - 1].Y);
                    var b = WorldToScreen(arc[i].X, arc[i].Y);
                    DrawLine(a, b, new Color(_palette.Warning.R, _palette.Warning.G, _palette.Warning.B, 0.65f), 1.8f);
                }
            }
            if (arc.Count >= 2)
            {
                var impact = WorldToScreen(arc[^1].X, arc[^1].Y);
                DrawArc(impact, 6.0f, 0.0f, Mathf.Tau, 16, _palette.Warning, 1.8f);
            }
        }

        // Partículas de polvo de regolito / rocío
        foreach (var p in _dustParticles)
        {
            float alpha = Math.Clamp(p.Life / p.MaxLife, 0.0f, 1.0f) * 0.62f;
            var sp = WorldToScreen(p.X, p.Y);
            DrawCircle(sp, Math.Max(1.8f, p.Radius * worldToScreenScale * 1.4f), new Color(p.Color.R, p.Color.G, p.Color.B, alpha));
        }

        // Módulo lunar LEM o explosión
        if (_session.Phase == LanderPhase.Crashed)
        {
            DrawExplosion(WorldToScreen(_session.X, _session.Y), worldToScreenScale);
        }
        else
        {
            DrawLander(WorldToScreen(_session.X, _session.Y), worldToScreenScale);
        }

        // Niebla atmosférica (intensa en Titán)
        if (_session.Body.FogDensity > 0.01 && _palette.Id != GamePaletteId.HighContrast)
        {
            var fog = new Color(_session.Body.HazeHex);
            DrawRect(new Rect2(GodotVec2.Zero, size), new Color(fog.R, fog.G, fog.B, Math.Clamp((float)_session.Body.FogDensity * 0.55f, 0.0f, 0.48f)));

            // Banda inferior más densa en Titán
            if (_session.Body.FogDensity >= 0.4)
            {
                float bandY = size.Y * 0.42f;
                DrawRect(new Rect2(0, bandY, size.X, size.Y - bandY), new Color(fog.R, fog.G, fog.B, 0.24f));
            }
        }

        // Minimapa superior de perfil completo con flecha al pad más cercano
        DrawMinimap(size, font);

        // Indicador discreto de zoom manual en esquina inferior izquierda
        string zoomText = Math.Abs(_userZoomFactor - 1.0) > 0.03
            ? $"Vista: {_userZoomFactor * 100:0}% (doble clic restablece)"
            : "Rueda: zoom vista · Doble clic: auto";
        DrawString(font, new GodotVec2(14, size.Y - 12), zoomText, HorizontalAlignment.Left, -1, 11, _palette.TextMuted);

        // Banner ligero cuando está en Ready
        if (_session.Phase == LanderPhase.Ready)
        {
            string readyMsg = "PULSA INICIAR O ESPACIO PARA COMENZAR EL DESCENSO";
            float tw = font.GetStringSize(readyMsg, HorizontalAlignment.Left, -1, 15).X;
            var box = new Rect2((size.X - tw) * 0.5f - 18, size.Y * 0.22f, tw + 36, 38);
            DrawRect(box, new Color(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, 0.86f));
            DrawRect(box, _palette.PrimaryPhosphor, false, 1.5f);
            DrawString(font, new GodotVec2(box.Position.X + 18, box.Position.Y + 25), readyMsg, HorizontalAlignment.Left, -1, 15, _palette.PrimaryPhosphor);
        }
    }

    private void DrawGradientSky(GodotVec2 size, Color top, Color bottom)
    {
        int bands = 10;
        float h = size.Y / bands;
        for (int i = 0; i < bands; i++)
        {
            float t = (float)i / (bands - 1);
            var c = top.Lerp(bottom, t);
            DrawRect(new Rect2(0, i * h, size.X, h + 1.0f), c);
        }
    }

    private void DrawLander(GodotVec2 screenPos, float worldScale)
    {
        if (_session == null)
        {
            return;
        }

        // Mantener el módulo claramente visible aunque el zoom sea lejano
        float lemScale = Math.Clamp(worldScale * 1.15f, 0.72f, 1.45f);
        float angleRad = (float)(_session.AngleDeg * Math.PI / 180.0);

        DrawSetTransform(screenPos, angleRad, new GodotVec2(lemScale, lemScale));

        // Llama principal proporcional al empuje
        if (_session.Phase == LanderPhase.Running && _session.MainEngineFiring && _session.Throttle > 0.01)
        {
            float thr = (float)_session.Throttle;
            float flicker = ReducedMotion ? 0.0f : (float)(_rng.NextDouble() * 8.0 * thr);
            float outerLen = 24.0f + thr * 42.0f + flicker;
            float innerLen = 14.0f + thr * 24.0f;
            float halfW = 5.5f + thr * 4.5f;

            DrawColoredPolygon(new[]
            {
                new GodotVec2(-halfW, 18.0f),
                new GodotVec2(0.0f, 18.0f + outerLen),
                new GodotVec2(halfW, 18.0f)
            }, _palette.FlameOuter);

            DrawColoredPolygon(new[]
            {
                new GodotVec2(-halfW * 0.55f, 18.0f),
                new GodotVec2(0.0f, 18.0f + innerLen),
                new GodotVec2(halfW * 0.55f, 18.0f)
            }, _palette.FlameCore);
        }

        // Propulsores RCS laterales
        if (_session.Phase == LanderPhase.Running)
        {
            if (_session.LeftThrusterFiring)
            {
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(-13.0f, -2.0f),
                    new GodotVec2(-29.0f - (ReducedMotion ? 0.0f : (float)(_rng.NextDouble() * 6.0)), -5.0f),
                    new GodotVec2(-13.0f, -8.0f)
                }, _palette.FlameCore);
            }
            if (_session.RightThrusterFiring)
            {
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(13.0f, -2.0f),
                    new GodotVec2(29.0f + (ReducedMotion ? 0.0f : (float)(_rng.NextDouble() * 6.0)), -5.0f),
                    new GodotVec2(13.0f, -8.0f)
                }, _palette.FlameCore);
            }
        }

        // Patas de aterrizaje y zapatas
        var strutColor = new Color("#CBD5E1");
        DrawLine(new GodotVec2(-11, 8), new GodotVec2(-20, 22), strutColor, 2.6f);
        DrawLine(new GodotVec2(11, 8), new GodotVec2(20, 22), strutColor, 2.6f);
        DrawLine(new GodotVec2(-14, 15), new GodotVec2(0, 12), strutColor, 1.5f);
        DrawLine(new GodotVec2(14, 15), new GodotVec2(0, 12), strutColor, 1.5f);
        DrawLine(new GodotVec2(-24, 22), new GodotVec2(-15, 22), strutColor, 3.0f);
        DrawLine(new GodotVec2(15, 22), new GodotVec2(24, 22), strutColor, 3.0f);

        // Tobera del motor de descenso
        DrawColoredPolygon(new[]
        {
            new GodotVec2(-5, 11),
            new GodotVec2(-7, 19),
            new GodotVec2(7, 19),
            new GodotVec2(5, 11)
        }, new Color("#334155"));

        // Etapa de descenso (lámina dorada Kapton)
        var descentGold = _palette.Id == GamePaletteId.HighContrast ? new Color("#FFD400") : new Color("#C89B3C");
        DrawColoredPolygon(new[]
        {
            new GodotVec2(-13, 12),
            new GodotVec2(-12, 0),
            new GodotVec2(12, 0),
            new GodotVec2(13, 12)
        }, descentGold);
        DrawLine(new GodotVec2(-13, 12), new GodotVec2(13, 12), new Color("#FEF08A"), 1.6f);

        // Etapa de ascenso (cabina alumínica)
        DrawColoredPolygon(new[]
        {
            new GodotVec2(-11, 0),
            new GodotVec2(-12, -10),
            new GodotVec2(-6, -16),
            new GodotVec2(6, -16),
            new GodotVec2(12, -10),
            new GodotVec2(11, 0)
        }, new Color("#E2E8F0"));

        // Ventanas triangulares de la cabina
        var windowColor = new Color("#0F2933");
        DrawColoredPolygon(new[] { new GodotVec2(-7, -7), new GodotVec2(-2, -10), new GodotVec2(-2, -5) }, windowColor);
        DrawColoredPolygon(new[] { new GodotVec2(7, -7), new GodotVec2(2, -10), new GodotVec2(2, -5) }, windowColor);

        // Antena superior y quads RCS
        DrawLine(new GodotVec2(0, -16), new GodotVec2(0, -23), strutColor, 1.5f);
        DrawCircle(new GodotVec2(0, -24), 2.5f, new Color("#94A3B8"));
        DrawRect(new Rect2(-14, -7, 3, 4), new Color("#64748B"));
        DrawRect(new Rect2(11, -7, 3, 4), new Color("#64748B"));

        DrawSetTransform(GodotVec2.Zero, 0.0f, GodotVec2.One);
    }

    private void DrawExplosion(GodotVec2 centerScreen, float worldScale)
    {
        if (_session == null)
        {
            return;
        }

        if (_explosionElapsed < 0.40 && !ReducedMotion)
        {
            float alpha = (float)(1.0 - _explosionElapsed / 0.40) * 0.55f;
            float r = (18.0f + (float)_explosionElapsed * 280.0f) * worldScale;
            DrawCircle(centerScreen, r, new Color(1.0f, 0.72f, 0.30f, alpha));
        }

        if (_explosionElapsed < 0.85)
        {
            float alpha = Math.Max(0.0f, 0.82f - (float)_explosionElapsed);
            float r = (24.0f + (float)_explosionElapsed * 360.0f) * worldScale;
            DrawArc(centerScreen, r, 0.0f, Mathf.Tau, 32, new Color(1.0f, 0.62f, 0.25f, alpha), 3.0f);
        }

        foreach (var p in _explosionParticles)
        {
            float alpha = Math.Clamp(p.Life / p.MaxLife, 0.0f, 1.0f);
            float sx = centerScreen.X + (float)(p.X - _session.X) * worldScale;
            float sy = centerScreen.Y + (float)(p.Y - _session.Y) * worldScale;
            var c = new Color(p.Color.R, p.Color.G, p.Color.B, alpha);
            float pr = Math.Max(2.0f, p.Radius * Math.Max(0.55f, worldScale));
            if (p.IsDebris)
            {
                DrawRect(new Rect2(sx - pr, sy - pr * 0.45f, pr * 2.0f, pr * 0.9f), c);
            }
            else
            {
                DrawCircle(new GodotVec2(sx, sy), pr, c);
            }
        }
    }

    private void DrawMinimap(GodotVec2 size, Font font)
    {
        if (_session == null)
        {
            return;
        }

        float mapW = Math.Clamp(size.X * 0.48f, 240.0f, 520.0f);
        float mapH = 54.0f;
        float mapX = (size.X - mapW) * 0.5f;
        float mapY = 12.0f;
        var rect = new Rect2(mapX, mapY, mapW, mapH);

        DrawRect(rect, new Color(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, 0.84f));
        DrawRect(rect, _palette.Border, false, 1.2f);

        // Perfil completo del terreno 0..10000
        var terrain = _session.Terrain;
        int stride = 5;
        var pts = new List<GodotVec2>(terrain.Count / stride + 2);
        for (int i = 0; i < terrain.Count; i += stride)
        {
            float px = mapX + (float)(terrain[i].X / LanderSession.WorldWidth) * mapW;
            float py = mapY + 8.0f + (float)(terrain[i].Y / LanderSession.WorldHeight) * (mapH - 12.0f);
            pts.Add(new GodotVec2(px, py));
        }
        if (pts.Count >= 2)
        {
            DrawPolyline(pts.ToArray(), new Color(_session.Body.TerrainRidgeHex), 1.4f, true);
        }

        // Pads en el minimapa
        var padColor = new Color(_session.Body.PadAccentHex);
        foreach (var pad in _session.Pads)
        {
            float px1 = mapX + (float)(pad.X1 / LanderSession.WorldWidth) * mapW;
            float px2 = mapX + (float)(pad.X2 / LanderSession.WorldWidth) * mapW;
            float py = mapY + 8.0f + (float)(pad.Y / LanderSession.WorldHeight) * (mapH - 12.0f);
            DrawLine(new GodotVec2(px1, py), new GodotVec2(Math.Max(px1 + 5.0f, px2), py), padColor, 3.0f);
        }

        // Punto de la nave en el minimapa
        float lx = mapX + (float)(_session.X / LanderSession.WorldWidth) * mapW;
        float ly = mapY + 8.0f + (float)(_session.Y / LanderSession.WorldHeight) * (mapH - 12.0f);
        DrawCircle(new GodotVec2(lx, ly), 3.6f, _palette.Accent);

        // Flecha guía al pad más cercano
        var nearest = _session.FindNearestPad();
        if (nearest != null)
        {
            double distM = (nearest.CenterX - _session.X) / LanderSession.Scale;
            string arrow = Math.Abs(distM) < 4.0 ? "▼ SOBRE PAD" : (distM > 0 ? $"PAD {nearest.Multiplier}x → {distM:0}m" : $"← PAD {nearest.Multiplier}x {Math.Abs(distM):0}m");
            float tw = font.GetStringSize(arrow, HorizontalAlignment.Left, -1, 11).X;
            DrawString(font, new GodotVec2(mapX + (mapW - tw) * 0.5f, mapY + mapH + 14.0f), arrow, HorizontalAlignment.Left, -1, 11, padColor);
        }
    }
}
