using System;
using System.Collections.Generic;
using global::Godot;
using Pong.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Pong.Godot;

/// <summary>
/// Cancha 2.5D Air Hockey / Neon Synth procedural con ImageTexture cacheada,
/// zonas de portería rebajadas, palas esculpidas con destello de impacto,
/// estela cometa escalada por velocidad, pulso en la red central y chispas.
/// </summary>
public partial class CourtCanvas : Control
{
    private sealed class Spark
    {
        public GodotVec2 Position;
        public GodotVec2 Velocity;
        public float Life;
        public float MaxLife;
        public float Size;
        public Color Color;
    }

    private sealed class TrailSample
    {
        public GodotVec2 Position;
        public float SpeedRatio;
    }

    private readonly Dictionary<int, Queue<TrailSample>> _trails = new();
    private readonly List<Spark> _sparks = new();
    private readonly Random _rng = new(42);

    private PongSnapshot? _snapshot;
    private PongPalette _palette = GameTheme.CrtRetroClasico;
    private ImageTexture? _courtTexture;
    private PongPaletteId _cachedPaletteId = (PongPaletteId)(-1);
    private int _cachedTexW;
    private int _cachedTexH;

    private bool _reducedMotion;
    private float _uiScale = 1.0f;
    private double _clockSeconds;
    private float _leftPaddleFlash;
    private float _rightPaddleFlash;
    private float _centerNetPulse;
    private float _lastBallX = (float)(PongSession.CourtWidth * 0.5);
    private string? _activeOpponentLabel;

    private static readonly bool[][] SevenSeg =
    {
        new[] { true,  true,  true,  true,  true,  true,  false }, // 0
        new[] { false, true,  true,  false, false, false, false }, // 1
        new[] { true,  true,  false, true,  true,  false, true  }, // 2
        new[] { true,  true,  true,  true,  false, false, true  }, // 3
        new[] { false, true,  true,  false, false, true,  true  }, // 4
        new[] { true,  false, true,  true,  false, true,  true  }, // 5
        new[] { true,  false, true,  true,  true,  true,  true  }, // 6
        new[] { true,  true,  true,  false, false, false, false }, // 7
        new[] { true,  true,  true,  true,  true,  true,  true  }, // 8
        new[] { true,  true,  true,  true,  false, true,  true  }  // 9
    };

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        FocusMode = FocusModeEnum.None;
    }

    public override void _ExitTree()
    {
        DisposeCourtTexture();
    }

    private void DisposeCourtTexture()
    {
        if (_courtTexture != null)
        {
            _courtTexture.Dispose();
            _courtTexture = null;
        }
    }

    public void ApplyPalette(PongPalette palette)
    {
        _palette = palette;
        _cachedPaletteId = (PongPaletteId)(-1);
        QueueRedraw();
    }

    public void SetActiveOpponentLabel(string? label)
    {
        _activeOpponentLabel = label;
        QueueRedraw();
    }

    public void SetReducedMotion(bool reducedMotion)
    {
        _reducedMotion = reducedMotion;
        if (reducedMotion)
        {
            _trails.Clear();
            _sparks.Clear();
            _centerNetPulse = 0f;
            _leftPaddleFlash = 0f;
            _rightPaddleFlash = 0f;
        }
        QueueRedraw();
    }

    public void SetUiScale(float uiScale)
    {
        _uiScale = Math.Clamp(uiScale, 1.0f, 2.0f);
        QueueRedraw();
    }

    public void ResetEffects()
    {
        _trails.Clear();
        _sparks.Clear();
        _leftPaddleFlash = 0f;
        _rightPaddleFlash = 0f;
        _centerNetPulse = 0f;
        QueueRedraw();
    }

    private void EnsureCourtTexture(int width, int height)
    {
        int w = Math.Clamp(width, 256, 1280);
        int h = Math.Clamp(height, 144, 720);
        w = ((w + 31) / 32) * 32;
        h = ((h + 31) / 32) * 32;

        if (_courtTexture != null &&
            _cachedPaletteId == _palette.Id &&
            _cachedTexW == w &&
            _cachedTexH == h)
        {
            return;
        }

        DisposeCourtTexture();
        _cachedPaletteId = _palette.Id;
        _cachedTexW = w;
        _cachedTexH = h;

        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

        if (_palette.Id == PongPaletteId.AltoContraste)
        {
            img.Fill(_palette.CourtBackground);
            _courtTexture = ImageTexture.CreateFromImage(img);
            return;
        }

        Color bg = _palette.CourtBackground;
        Color leftGlow = _palette.LeftPaddle;
        Color rightGlow = _palette.RightPaddle;
        Color accent = _palette.Accent;
        float invW = 1.0f / Math.Max(1, w - 1);
        float invH = 1.0f / Math.Max(1, h - 1);

        for (int y = 0; y < h; y++)
        {
            float vy = y * invH;
            float ny = vy * 2.0f - 1.0f;
            float edgeDark = 1.0f - (ny * ny) * 0.22f;
            bool brushedLine = (y % 3) == 0;
            bool airRow = (y % 28) == 14;

            for (int x = 0; x < w; x++)
            {
                float vx = x * invW;
                float nx = vx * 2.0f - 1.0f;

                // Subtle brushed metal / synth court sheen.
                uint hash = (uint)(x * 19349663 ^ y * 83492791);
                float grain = ((hash & 0xFF) / 255.0f - 0.5f) * 0.018f;

                // Air-hockey micro-perforation dot grid.
                bool airDot = airRow && ((x % 28) == 14);
                float dotLift = airDot ? 0.045f : 0.0f;

                // Subtle side goal crease glow tints.
                float leftProx = Math.Clamp(1.0f - vx * 5.2f, 0.0f, 1.0f);
                float rightProx = Math.Clamp(1.0f - (1.0f - vx) * 5.2f, 0.0f, 1.0f);
                float centerBand = Math.Clamp(1.0f - MathF.Abs(nx) * 7.0f, 0.0f, 1.0f);

                float r = bg.R * edgeDark + leftGlow.R * leftProx * 0.08f + rightGlow.R * rightProx * 0.08f + accent.R * (centerBand * 0.035f + dotLift) + grain;
                float g = bg.G * edgeDark + leftGlow.G * leftProx * 0.08f + rightGlow.G * rightProx * 0.08f + accent.G * (centerBand * 0.035f + dotLift) + grain;
                float b = bg.B * edgeDark + leftGlow.B * leftProx * 0.08f + rightGlow.B * rightProx * 0.08f + accent.B * (centerBand * 0.035f + dotLift) + grain;

                if (brushedLine)
                {
                    r *= 0.94f;
                    g *= 0.94f;
                    b *= 0.94f;
                }

                img.SetPixel(x, y, new Color(
                    Math.Clamp(r, 0f, 1f),
                    Math.Clamp(g, 0f, 1f),
                    Math.Clamp(b, 0f, 1f),
                    1.0f));
            }
        }

        _courtTexture = ImageTexture.CreateFromImage(img);
    }

    public void UpdateSnapshot(PongSnapshot snapshot, double dt)
    {
        _snapshot = snapshot;
        _clockSeconds += dt;
        float fdt = (float)dt;

        _leftPaddleFlash = Math.Max(0f, _leftPaddleFlash - fdt * 4.5f);
        _rightPaddleFlash = Math.Max(0f, _rightPaddleFlash - fdt * 4.5f);
        _centerNetPulse = Math.Max(0f, _centerNetPulse - fdt * 2.8f);

        // Pulse center net when primary ball crosses midline.
        if (!_reducedMotion && snapshot.Balls.Count > 0)
        {
            float bx = (float)snapshot.Balls[0].Position.X;
            float mid = (float)(snapshot.CourtWidth * 0.5);
            if ((_lastBallX < mid && bx >= mid) || (_lastBallX > mid && bx <= mid))
            {
                _centerNetPulse = 1.0f;
            }
            _lastBallX = bx;
        }

        // Update comet trails scaled by speed.
        var activeIds = new HashSet<int>();
        if (!_reducedMotion)
        {
            for (int i = 0; i < snapshot.Balls.Count; i++)
            {
                var ball = snapshot.Balls[i];
                activeIds.Add(ball.Id);
                if (!_trails.TryGetValue(ball.Id, out var trail))
                {
                    trail = new Queue<TrailSample>();
                    _trails[ball.Id] = trail;
                }
                float speedRatio = (float)Math.Clamp(
                    (ball.Speed - PongSession.BaseBallSpeed) / Math.Max(1.0, PongSession.MaxBallSpeed - PongSession.BaseBallSpeed),
                    0.0, 1.0);
                trail.Enqueue(new TrailSample
                {
                    Position = new GodotVec2((float)ball.Position.X, (float)ball.Position.Y),
                    SpeedRatio = speedRatio
                });
                int maxLen = 14 + (int)(speedRatio * 14);
                while (trail.Count > maxLen)
                {
                    trail.Dequeue();
                }
            }
        }

        var stale = new List<int>();
        foreach (var kv in _trails)
        {
            if (!activeIds.Contains(kv.Key))
            {
                stale.Add(kv.Key);
            }
        }
        foreach (int id in stale)
        {
            _trails.Remove(id);
        }

        // Emit sparks & impact flashes from simulation events.
        for (int i = 0; i < snapshot.Events.Count; i++)
        {
            var ev = snapshot.Events[i];
            switch (ev.Type)
            {
                case PongEventType.PaddleHitLeft:
                    _leftPaddleFlash = _reducedMotion ? 0f : 1.0f;
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.LeftPaddle, 14, 320f);
                    break;
                case PongEventType.PaddleHitRight:
                    _rightPaddleFlash = _reducedMotion ? 0f : 1.0f;
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.RightPaddle, 14, 320f);
                    break;
                case PongEventType.BumperHit:
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.BumperStroke, 18, 380f);
                    break;
                case PongEventType.WallBounce:
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.Spark, 8, 210f);
                    break;
                case PongEventType.PortalWrap:
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.PortalWall, 11, 240f);
                    break;
                case PongEventType.MultiballSpawned:
                    _centerNetPulse = _reducedMotion ? 0f : 1.0f;
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.Selected, 22, 420f);
                    break;
                case PongEventType.PointScoredLeft:
                case PongEventType.PointScoredRight:
                    if (!_reducedMotion) SpawnSparks(ev.Position, _palette.Warning, 26, 460f);
                    break;
            }
        }

        // Advance spark particles.
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            s.Life -= fdt;
            if (s.Life <= 0f)
            {
                _sparks.RemoveAt(i);
                continue;
            }
            s.Position += s.Velocity * fdt;
            s.Velocity *= 0.93f;
        }

        QueueRedraw();
    }

    private void SpawnSparks(Vec2 origin, Color color, int count, float maxSpeed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float speed = (0.35f + (float)(_rng.NextDouble() * 0.65f)) * maxSpeed;
            float maxLife = 0.20f + (float)(_rng.NextDouble() * 0.26f);
            _sparks.Add(new Spark
            {
                Position = new GodotVec2((float)origin.X, (float)origin.Y),
                Velocity = new GodotVec2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed),
                Life = maxLife,
                MaxLife = maxLife,
                Size = 2.5f + (float)_rng.NextDouble() * 2.5f,
                Color = i % 3 == 0 ? Colors.White : color
            });
        }

        if (_sparks.Count > 180)
        {
            _sparks.RemoveRange(0, _sparks.Count - 180);
        }
    }

    public override void _Draw()
    {
        var rect = new Rect2(GodotVec2.Zero, Size);
        DrawRect(rect, _palette.Background);

        if (_snapshot == null)
        {
            return;
        }

        bool isHc = _palette.Id == PongPaletteId.AltoContraste;
        float margin = 20f;
        float availW = Math.Max(100f, Size.X - (margin * 2f));
        float availH = Math.Max(100f, Size.Y - (margin * 2f));
        float courtW = (float)_snapshot.CourtWidth;
        float courtH = (float)_snapshot.CourtHeight;
        float scale = Math.Min(availW / courtW, availH / courtH);

        float drawW = courtW * scale;
        float drawH = courtH * scale;
        var origin = new GodotVec2((Size.X - drawW) * 0.5f, (Size.Y - drawH) * 0.5f);
        var courtRect = new Rect2(origin, new GodotVec2(drawW, drawH));

        GodotVec2 ToScreen(double x, double y) => origin + new GodotVec2((float)x * scale, (float)y * scale);

        // Outer beveled table frame.
        if (!isHc)
        {
            DrawRect(new Rect2(origin.X - 6f, origin.Y - 6f, drawW + 12f, drawH + 12f), _palette.SurfaceElevated);
        }
        DrawRect(new Rect2(origin.X - 2f, origin.Y - 2f, drawW + 4f, drawH + 4f), _palette.Border);

        // Cached procedural Air Hockey / Neon Synth court surface.
        EnsureCourtTexture((int)drawW, (int)drawH);
        if (_courtTexture != null && !isHc)
        {
            DrawTextureRect(_courtTexture, courtRect, tile: false);
        }
        else
        {
            DrawRect(courtRect, _palette.CourtBackground);
        }

        // Court markings: center face-off circle + recessed goal creases.
        float midX = origin.X + (drawW * 0.5f);
        float midY = origin.Y + (drawH * 0.5f);
        DrawCourtMarkings(origin, drawW, drawH, midX, midY, scale, isHc);

        // Top/bottom rails (or portal walls).
        float borderThick = Math.Max(2f, 4.5f * scale);
        Color wallColor = _snapshot.Modifier == PongModifier.ParedesPortal ? _palette.PortalWall : _palette.Border;

        if (_snapshot.Modifier == PongModifier.ParedesPortal)
        {
            int segs = 22;
            float segW = drawW / segs;
            float pulse = _reducedMotion ? 0.85f : (0.65f + (0.35f * Mathf.Sin((float)_clockSeconds * 6f)));
            Color portalCol = wallColor with { A = pulse };
            for (int i = 0; i < segs; i += 2)
            {
                float sx = origin.X + (i * segW);
                DrawLine(new GodotVec2(sx, origin.Y), new GodotVec2(sx + segW, origin.Y), portalCol, borderThick * 1.4f);
                DrawLine(new GodotVec2(sx, origin.Y + drawH), new GodotVec2(sx + segW, origin.Y + drawH), portalCol, borderThick * 1.4f);
            }
        }
        else
        {
            if (!isHc)
            {
                DrawLine(origin, new GodotVec2(origin.X + drawW, origin.Y), wallColor with { A = 0.28f }, borderThick * 2.4f);
                DrawLine(new GodotVec2(origin.X, origin.Y + drawH), new GodotVec2(origin.X + drawW, origin.Y + drawH), wallColor with { A = 0.28f }, borderThick * 2.4f);
            }
            DrawLine(origin, new GodotVec2(origin.X + drawW, origin.Y), wallColor, borderThick);
            DrawLine(new GodotVec2(origin.X, origin.Y + drawH), new GodotVec2(origin.X + drawW, origin.Y + drawH), wallColor, borderThick);
            if (!isHc)
            {
                DrawLine(origin, new GodotVec2(origin.X + drawW, origin.Y), Colors.White with { A = 0.35f }, Math.Max(1f, borderThick * 0.3f));
            }
        }

        // Side goal lines.
        Color sideCol = _palette.Border with { A = isHc ? 0.7f : 0.45f };
        DrawLine(origin, new GodotVec2(origin.X, origin.Y + drawH), sideCol, Math.Max(1.5f, 2f * scale));
        DrawLine(new GodotVec2(origin.X + drawW, origin.Y), new GodotVec2(origin.X + drawW, origin.Y + drawH), sideCol, Math.Max(1.5f, 2f * scale));

        // Center net with reactive energy pulse.
        float dashLen = 18f * scale;
        float gapLen = 16f * scale;
        float dashW = Math.Max(2f, 5f * scale);
        Color netColor = isHc
            ? _palette.CenterLine
            : _palette.CenterLine.Lerp(_palette.Accent, _reducedMotion ? 0f : _centerNetPulse * 0.85f);
        if (!isHc && !_reducedMotion && _centerNetPulse > 0.05f)
        {
            DrawLine(new GodotVec2(midX, origin.Y), new GodotVec2(midX, origin.Y + drawH),
                _palette.Accent with { A = _centerNetPulse * 0.22f }, dashW * 3.8f);
        }
        for (float y = origin.Y + (14f * scale); y < origin.Y + drawH - (14f * scale); y += dashLen + gapLen)
        {
            float yEnd = Math.Min(y + dashLen, origin.Y + drawH - (10f * scale));
            DrawLine(new GodotVec2(midX, y), new GodotVec2(midX, yEnd), netColor, dashW);
        }

        // Giant retro 7-segment scoreboard.
        float digitH = 88f * scale;
        float digitW = 50f * scale;
        float segThick = Math.Max(4f, 10f * scale);
        float scoreY = origin.Y + (44f * scale);
        Color leftScoreCol = _palette.LeftPaddle with { A = isHc ? 0.55f : 0.36f };
        Color rightScoreCol = _palette.RightPaddle with { A = isHc ? 0.55f : 0.36f };
        DrawRetroNumber(_snapshot.LeftScore, new GodotVec2(midX - (68f * scale), scoreY), digitW, digitH, segThick, alignRight: true, leftScoreCol);
        DrawRetroNumber(_snapshot.RightScore, new GodotVec2(midX + (68f * scale), scoreY), digitW, digitH, segThick, alignRight: false, rightScoreCol);

        // Central bumpers modifier.
        for (int i = 0; i < _snapshot.Bumpers.Count; i++)
        {
            var bumper = _snapshot.Bumpers[i];
            GodotVec2 bp = ToScreen(bumper.Position.X, bumper.Position.Y);
            float br = (float)bumper.Radius * scale;
            float flash = (float)Math.Clamp(bumper.FlashTimer / 0.22, 0.0, 1.0);
            if (!isHc)
            {
                DrawCircle(bp + new GodotVec2(0, 4f * scale), br, new Color(0f, 0f, 0f, 0.35f));
            }
            if (flash > 0f && !isHc)
            {
                DrawCircle(bp, br + (14f * scale * flash), _palette.BumperStroke with { A = 0.45f * flash });
            }
            DrawCircle(bp, br, _palette.BumperFill.Lerp(_palette.BumperStroke, flash * 0.55f));
            DrawArc(bp, br, 0f, Mathf.Tau, 40, _palette.BumperStroke, Math.Max(2f, 4f * scale));
            DrawArc(bp, br * 0.55f, 0f, Mathf.Tau, 28, _palette.Accent, Math.Max(1.5f, 2f * scale));
        }

        // Comet ball trails scaling with speed.
        if (!_reducedMotion && !isHc)
        {
            foreach (var kv in _trails)
            {
                int idx = 0;
                int count = kv.Value.Count;
                foreach (var sample in kv.Value)
                {
                    float frac = (float)(idx + 1) / Math.Max(1, count);
                    Color tc = _palette.Accent.Lerp(_palette.Ball, frac * 0.55f);
                    if (sample.SpeedRatio > 0.55f)
                    {
                        tc = tc.Lerp(_palette.Selected, (sample.SpeedRatio - 0.55f) * 1.4f);
                    }
                    tc.A = frac * (0.28f + sample.SpeedRatio * 0.28f);
                    float tr = (float)PongSession.BallRadius * scale * (0.25f + (0.72f * frac));
                    DrawCircle(ToScreen(sample.Position.X, sample.Position.Y), tr, tc);
                    idx++;
                }
            }
        }

        // Sculpted glowing balls & spin halo.
        for (int i = 0; i < _snapshot.Balls.Count; i++)
        {
            var ball = _snapshot.Balls[i];
            GodotVec2 bp = ToScreen(ball.Position.X, ball.Position.Y);
            float br = (float)ball.Radius * scale;
            float speedRatio = (float)Math.Clamp(
                (ball.Speed - PongSession.BaseBallSpeed) / Math.Max(1.0, PongSession.MaxBallSpeed - PongSession.BaseBallSpeed),
                0.0, 1.0);

            if (!isHc)
            {
                DrawCircle(bp + new GodotVec2(0, 3.5f * scale), br * 0.96f, new Color(0f, 0f, 0f, 0.42f));
                DrawCircle(bp, br * (1.55f + speedRatio * 0.55f), _palette.Accent with { A = 0.16f + speedRatio * 0.16f });
            }

            if (Math.Abs(ball.Spin) > 0.08)
            {
                Color spinCol = ball.Spin > 0 ? _palette.SpinHaloPositive : _palette.SpinHaloNegative;
                float spinNorm = (float)Math.Clamp(Math.Abs(ball.Spin) / PongSession.MaxSpin, 0.0, 1.0);
                DrawCircle(bp, br + ((5f + (7f * spinNorm)) * scale), spinCol with { A = 0.28f + (0.35f * spinNorm) });

                float arcStart = (float)_clockSeconds * (ball.Spin > 0 ? 9f : -9f);
                DrawArc(bp, br + (6f * scale), arcStart, arcStart + (Mathf.Pi * 1.1f), 16, spinCol, Math.Max(2f, 2.5f * scale));
            }

            DrawCircle(bp, br, isHc ? _palette.Ball : _palette.Ball.Darkened(0.14f));
            if (!isHc)
            {
                DrawCircle(bp + new GodotVec2(-br * 0.22f, -br * 0.22f), br * 0.58f, Colors.White);
            }
        }

        // Illuminated sculpted paddles with specular strip & impact flash.
        DrawSculptedPaddle(
            ToScreen(_snapshot.LeftPaddleX, _snapshot.LeftPaddleY),
            (float)(_snapshot.PaddleWidth * 0.5) * scale,
            (float)(_snapshot.LeftPaddleHeight * 0.5) * scale,
            _palette.LeftPaddle,
            _leftPaddleFlash,
            isLeft: true,
            scale,
            isHc);

        DrawSculptedPaddle(
            ToScreen(_snapshot.RightPaddleX, _snapshot.RightPaddleY),
            (float)(_snapshot.PaddleWidth * 0.5) * scale,
            (float)(_snapshot.RightPaddleHeight * 0.5) * scale,
            _palette.RightPaddle,
            _rightPaddleFlash,
            isLeft: false,
            scale,
            isHc);

        // Collision sparks with hot core.
        for (int i = 0; i < _sparks.Count; i++)
        {
            var s = _sparks[i];
            float alpha = Math.Clamp(s.Life / Math.Max(0.01f, s.MaxLife), 0f, 1f);
            var sp = ToScreen(s.Position.X, s.Position.Y);
            var tail = ToScreen(s.Position.X - s.Velocity.X * 0.025f, s.Position.Y - s.Velocity.Y * 0.025f);
            Color sc = s.Color with { A = alpha };
            if (!isHc)
            {
                DrawLine(tail, sp, sc, Math.Max(1.2f, s.Size * scale * 0.7f * alpha), true);
            }
            DrawCircle(sp, Math.Max(1.4f, s.Size * scale * 0.65f * alpha), sc);
        }

        // Serve countdown and directional arrow during 0.9 s pause.
        Font font = ThemeDB.FallbackFont;
        if (_snapshot.ServeTimer > 0.0 && !_snapshot.IsFinished)
        {
            float dir = _snapshot.NextServeDirection >= 0 ? 1f : -1f;
            float arrowLen = 46f * scale;
            var aStart = new GodotVec2(midX - (dir * 18f * scale), midY);
            var aEnd = new GodotVec2(midX + (dir * arrowLen), midY);
            DrawLine(aStart, aEnd, _palette.Selected, Math.Max(3f, 5f * scale));
            DrawLine(aEnd, aEnd + new GodotVec2(-dir * 14f * scale, -12f * scale), _palette.Selected, Math.Max(3f, 5f * scale));
            DrawLine(aEnd, aEnd + new GodotVec2(-dir * 14f * scale, 12f * scale), _palette.Selected, Math.Max(3f, 5f * scale));

            int serveSize = Math.Max(16, (int)(24f * scale * Math.Min(_uiScale, 1.35f)));
            string serveText = $"SAQUE {_snapshot.ServeTimer:0.0}s";
            DrawString(font, new GodotVec2(midX - (70f * scale), midY + (48f * scale)), serveText, HorizontalAlignment.Center, 140f * scale, serveSize, _palette.Selected);
        }

        // Active Tournament Rival badge inside top center of court.
        if (!string.IsNullOrWhiteSpace(_activeOpponentLabel))
        {
            int badgeSize = Math.Max(12, (int)(15f * scale * Math.Min(_uiScale, 1.3f)));
            DrawString(font, new GodotVec2(midX - 180f * scale, origin.Y + 26f * scale),
                _activeOpponentLabel, HorizontalAlignment.Center, 360f * scale, badgeSize, _palette.Selected);
        }

        // Compact bottom HUD inside court: Rally, Best Rally, Active Spin / Modifier.
        int hudSize = Math.Max(12, (int)(16f * scale * Math.Min(_uiScale, 1.35f)));
        string rallyInfo = $"RALLY {_snapshot.CurrentRally}   ·   RÉCORD {_snapshot.BestRally}   ·   META {_snapshot.TargetScore}";
        DrawString(font, new GodotVec2(origin.X + (16f * scale), origin.Y + drawH - (16f * scale)), rallyInfo, HorizontalAlignment.Left, drawW * 0.6f, hudSize, _palette.TextMuted);

        double maxSpin = 0.0;
        for (int i = 0; i < _snapshot.Balls.Count; i++)
        {
            if (Math.Abs(_snapshot.Balls[i].Spin) > Math.Abs(maxSpin))
            {
                maxSpin = _snapshot.Balls[i].Spin;
            }
        }
        string spinInfo = Math.Abs(maxSpin) > 0.08
            ? $"EFECTO {(maxSpin > 0 ? "↓" : "↑")} {Math.Abs(maxSpin):0.00}"
            : (_snapshot.Balls.Count > 1 ? "MULTIBOLA ACTIVA" : ModLabel(_snapshot.Modifier));
        Color spinHudCol = Math.Abs(maxSpin) > 0.08
            ? (maxSpin > 0 ? _palette.SpinHaloPositive : _palette.SpinHaloNegative)
            : (_snapshot.Balls.Count > 1 ? _palette.Selected : _palette.TextMuted);
        DrawString(font, new GodotVec2(origin.X + (drawW * 0.55f), origin.Y + drawH - (16f * scale)), spinInfo, HorizontalAlignment.Right, (drawW * 0.45f) - (16f * scale), hudSize, spinHudCol);
    }

    private void DrawCourtMarkings(GodotVec2 origin, float drawW, float drawH, float midX, float midY, float scale, bool isHc)
    {
        float lineW = Math.Max(1.5f, 2.2f * scale);
        Color markColor = _palette.CenterLine with { A = isHc ? 0.65f : 0.72f };
        float faceOffR = 92f * scale;

        // Center face-off circle + inner ring + drop puck dot.
        DrawArc(new GodotVec2(midX, midY), faceOffR, 0f, Mathf.Tau, 48, markColor, lineW, true);
        if (!isHc)
        {
            DrawCircle(new GodotVec2(midX, midY), faceOffR, _palette.Accent with { A = 0.035f + _centerNetPulse * 0.055f });
            DrawArc(new GodotVec2(midX, midY), faceOffR * 0.28f, 0f, Mathf.Tau, 24, _palette.Accent with { A = 0.40f }, Math.Max(1.2f, 1.8f * scale), true);
        }
        DrawCircle(new GodotVec2(midX, midY), Math.Max(3f, 5.5f * scale), _palette.Accent with { A = 0.65f });

        // Recessed left/right goal creases (D-arcs).
        float creaseR = 135f * scale;
        var leftGoal = new GodotVec2(origin.X, midY);
        var rightGoal = new GodotVec2(origin.X + drawW, midY);
        if (!isHc)
        {
            DrawCircle(leftGoal, creaseR * 0.96f, _palette.LeftPaddle with { A = 0.06f });
            DrawCircle(rightGoal, creaseR * 0.96f, _palette.RightPaddle with { A = 0.06f });
        }
        DrawArc(leftGoal, creaseR, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, 32, _palette.LeftPaddle with { A = isHc ? 0.6f : 0.38f }, lineW, true);
        DrawArc(rightGoal, creaseR, Mathf.Pi * 0.5f, Mathf.Pi * 1.5f, 32, _palette.RightPaddle with { A = isHc ? 0.6f : 0.38f }, lineW, true);
        DrawArc(leftGoal, creaseR * 0.52f, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, 24, _palette.LeftPaddle with { A = isHc ? 0.45f : 0.22f }, Math.Max(1f, 1.4f * scale), true);
        DrawArc(rightGoal, creaseR * 0.52f, Mathf.Pi * 0.5f, Mathf.Pi * 1.5f, 24, _palette.RightPaddle with { A = isHc ? 0.45f : 0.22f }, Math.Max(1f, 1.4f * scale), true);
    }

    private void DrawSculptedPaddle(GodotVec2 center, float halfW, float halfH, Color baseColor, float flash, bool isLeft, float scale, bool isHc)
    {
        var rect = new Rect2(center.X - halfW, center.Y - halfH, halfW * 2f, halfH * 2f);
        Color drawCol = isHc ? baseColor : baseColor.Lerp(Colors.White, flash * 0.65f);

        if (!isHc)
        {
            // Soft drop shadow.
            DrawRect(new Rect2(rect.Position.X + (isLeft ? 3f : -3f) * scale, rect.Position.Y + 4f * scale, rect.Size.X, rect.Size.Y),
                new Color(0f, 0f, 0f, 0.40f));
            // Glow aura (intensifies on impact flash).
            float glowPad = (4f + flash * 8f) * scale;
            DrawRect(new Rect2(rect.Position.X - glowPad, rect.Position.Y - glowPad, rect.Size.X + glowPad * 2f, rect.Size.Y + glowPad * 2f),
                baseColor with { A = 0.18f + flash * 0.32f });
        }

        // Main paddle body.
        DrawRect(rect, isHc ? drawCol : drawCol.Darkened(0.18f));
        if (!isHc)
        {
            var inner = new Rect2(rect.Position.X + 1.5f * scale, rect.Position.Y + 2f * scale, Math.Max(2f, rect.Size.X - 3f * scale), Math.Max(4f, rect.Size.Y - 4f * scale));
            DrawRect(inner, drawCol);
            // Vertical specular strip toward the center of court.
            float stripX = isLeft ? rect.End.X - 4.5f * scale : rect.Position.X + 1.5f * scale;
            DrawRect(new Rect2(stripX, rect.Position.Y + 5f * scale, Math.Max(1.8f, 3f * scale), Math.Max(4f, rect.Size.Y - 10f * scale)),
                Colors.White with { A = 0.55f + flash * 0.35f });
            // Rounded end caps.
            DrawCircle(new GodotVec2(center.X, rect.Position.Y), halfW, drawCol);
            DrawCircle(new GodotVec2(center.X, rect.End.Y), halfW, drawCol);
        }
    }

    private void DrawRetroNumber(int value, GodotVec2 anchor, float digitW, float digitH, float thick, bool alignRight, Color color)
    {
        string text = Math.Clamp(value, 0, 99).ToString();
        float spacing = digitW * 0.28f;
        float totalW = (text.Length * digitW) + ((text.Length - 1) * spacing);
        float startX = alignRight ? anchor.X - totalW : anchor.X;

        for (int i = 0; i < text.Length; i++)
        {
            int d = text[i] - '0';
            if (d < 0 || d > 9) continue;
            DrawRetroDigit(d, new GodotVec2(startX + (i * (digitW + spacing)), anchor.Y), digitW, digitH, thick, color);
        }
    }

    private void DrawRetroDigit(int digit, GodotVec2 topLeft, float w, float h, float t, Color color)
    {
        bool[] s = SevenSeg[digit];
        float halfH = h * 0.5f;
        float x = topLeft.X;
        float y = topLeft.Y;

        if (s[0]) DrawRect(new Rect2(x, y, w, t), color);                                     // top
        if (s[1]) DrawRect(new Rect2(x + w - t, y, t, halfH), color);                         // top-right
        if (s[2]) DrawRect(new Rect2(x + w - t, y + halfH, t, halfH), color);                 // bottom-right
        if (s[3]) DrawRect(new Rect2(x, y + h - t, w, t), color);                             // bottom
        if (s[4]) DrawRect(new Rect2(x, y + halfH, t, halfH), color);                         // bottom-left
        if (s[5]) DrawRect(new Rect2(x, y, t, halfH), color);                                 // top-left
        if (s[6]) DrawRect(new Rect2(x, y + halfH - (t * 0.5f), w, t), color);                // middle
    }

    private static string ModLabel(PongModifier modifier) => modifier switch
    {
        PongModifier.ClasicoPuro => "CLÁSICO PURO",
        PongModifier.BumpersCentrales => "BUMPERS CENTRALES",
        PongModifier.MultibolaRally => "MULTIBOLA RALLY (8)",
        PongModifier.PalasEncogibles => "PALAS ENCOGIBLES",
        PongModifier.ParedesPortal => "PAREDES PORTAL",
        _ => "CLÁSICO"
    };
}
