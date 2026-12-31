using System;
using System.Collections.Generic;
using global::Godot;
using Pong.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Pong.Godot;

public partial class CourtCanvas : Control
{
    private sealed class Spark
    {
        public GodotVec2 Position;
        public GodotVec2 Velocity;
        public float Life;
        public float MaxLife;
        public Color Color;
    }

    private readonly Dictionary<int, Queue<GodotVec2>> _trails = new();
    private readonly List<Spark> _sparks = new();
    private readonly Random _rng = new(42);

    private PongSnapshot? _snapshot;
    private PongPalette _palette = GameTheme.CrtRetroClasico;
    private bool _reducedMotion;
    private float _uiScale = 1.0f;
    private double _clockSeconds;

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

    public void ApplyPalette(PongPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void SetReducedMotion(bool reducedMotion)
    {
        _reducedMotion = reducedMotion;
        if (reducedMotion)
        {
            _trails.Clear();
            _sparks.Clear();
        }
        QueueRedraw();
    }

    public void SetUiScale(float uiScale)
    {
        _uiScale = Mathf.Clamp(uiScale, 1.0f, 2.0f);
        QueueRedraw();
    }

    public void ResetEffects()
    {
        _trails.Clear();
        _sparks.Clear();
        QueueRedraw();
    }

    public void UpdateSnapshot(PongSnapshot snapshot, double dt)
    {
        _snapshot = snapshot;
        _clockSeconds += dt;

        // Update ball trails unless ReducedMotion is active.
        var activeIds = new HashSet<int>();
        if (!_reducedMotion)
        {
            for (int i = 0; i < snapshot.Balls.Count; i++)
            {
                var ball = snapshot.Balls[i];
                activeIds.Add(ball.Id);
                if (!_trails.TryGetValue(ball.Id, out var trail))
                {
                    trail = new Queue<GodotVec2>();
                    _trails[ball.Id] = trail;
                }
                trail.Enqueue(new GodotVec2((float)ball.Position.X, (float)ball.Position.Y));
                while (trail.Count > 16)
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

        // Emit sparks from simulation events.
        if (!_reducedMotion)
        {
            for (int i = 0; i < snapshot.Events.Count; i++)
            {
                var ev = snapshot.Events[i];
                switch (ev.Type)
                {
                    case PongEventType.PaddleHitLeft:
                        SpawnSparks(ev.Position, _palette.LeftPaddle, 10, 260f);
                        break;
                    case PongEventType.PaddleHitRight:
                        SpawnSparks(ev.Position, _palette.RightPaddle, 10, 260f);
                        break;
                    case PongEventType.BumperHit:
                        SpawnSparks(ev.Position, _palette.BumperStroke, 14, 340f);
                        break;
                    case PongEventType.WallBounce:
                        SpawnSparks(ev.Position, _palette.Spark, 6, 170f);
                        break;
                    case PongEventType.PortalWrap:
                        SpawnSparks(ev.Position, _palette.PortalWall, 9, 210f);
                        break;
                    case PongEventType.MultiballSpawned:
                        SpawnSparks(ev.Position, _palette.Selected, 18, 380f);
                        break;
                    case PongEventType.PointScoredLeft:
                    case PongEventType.PointScoredRight:
                        SpawnSparks(ev.Position, _palette.Warning, 20, 400f);
                        break;
                }
            }
        }

        // Advance spark particles.
        float fdt = (float)dt;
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
            s.Velocity *= 0.94f;
        }

        QueueRedraw();
    }

    private void SpawnSparks(Vec2 origin, Color color, int count, float maxSpeed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
            float speed = (0.35f + (float)(_rng.NextDouble() * 0.65f)) * maxSpeed;
            float maxLife = 0.18f + (float)(_rng.NextDouble() * 0.24f);
            _sparks.Add(new Spark
            {
                Position = new GodotVec2((float)origin.X, (float)origin.Y),
                Velocity = new GodotVec2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed),
                Life = maxLife,
                MaxLife = maxLife,
                Color = color
            });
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

        float margin = 20f;
        float availW = Math.Max(100f, Size.X - (margin * 2f));
        float availH = Math.Max(100f, Size.Y - (margin * 2f));
        float courtW = (float)_snapshot.CourtWidth;
        float courtH = (float)_snapshot.CourtHeight;
        float scale = Math.Min(availW / courtW, availH / courtH);

        float drawW = courtW * scale;
        float drawH = courtH * scale;
        var origin = new GodotVec2((Size.X - drawW) * 0.5f, (Size.Y - drawH) * 0.5f);

        GodotVec2 ToScreen(double x, double y) => origin + new GodotVec2((float)x * scale, (float)y * scale);

        // Court background.
        DrawRect(new Rect2(origin, new GodotVec2(drawW, drawH)), _palette.CourtBackground);

        // Subtle left/right wall outlines and top/bottom walls (or portal walls).
        float borderThick = Math.Max(2f, 4f * scale);
        Color wallColor = _snapshot.Modifier == PongModifier.ParedesPortal ? _palette.PortalWall : _palette.Border;

        if (_snapshot.Modifier == PongModifier.ParedesPortal)
        {
            int segs = 22;
            float segW = drawW / segs;
            float pulse = _reducedMotion ? 0.85f : (0.65f + (0.35f * Mathf.Sin((float)_clockSeconds * 6f)));
            Color portalCol = wallColor;
            portalCol.A = pulse;
            for (int i = 0; i < segs; i += 2)
            {
                float sx = origin.X + (i * segW);
                DrawLine(new GodotVec2(sx, origin.Y), new GodotVec2(sx + segW, origin.Y), portalCol, borderThick * 1.4f);
                DrawLine(new GodotVec2(sx, origin.Y + drawH), new GodotVec2(sx + segW, origin.Y + drawH), portalCol, borderThick * 1.4f);
            }
        }
        else
        {
            DrawLine(origin, new GodotVec2(origin.X + drawW, origin.Y), wallColor, borderThick);
            DrawLine(new GodotVec2(origin.X, origin.Y + drawH), new GodotVec2(origin.X + drawW, origin.Y + drawH), wallColor, borderThick);
        }

        // Side goal borders (subtle dashed).
        Color sideCol = _palette.Border;
        sideCol.A = 0.35f;
        DrawLine(origin, new GodotVec2(origin.X, origin.Y + drawH), sideCol, Math.Max(1.5f, 2f * scale));
        DrawLine(new GodotVec2(origin.X + drawW, origin.Y), new GodotVec2(origin.X + drawW, origin.Y + drawH), sideCol, Math.Max(1.5f, 2f * scale));

        // Dashed center line.
        float midX = origin.X + (drawW * 0.5f);
        float dashLen = 18f * scale;
        float gapLen = 16f * scale;
        float dashW = Math.Max(2f, 5f * scale);
        for (float y = origin.Y + (14f * scale); y < origin.Y + drawH - (14f * scale); y += dashLen + gapLen)
        {
            float yEnd = Math.Min(y + dashLen, origin.Y + drawH - (10f * scale));
            DrawLine(new GodotVec2(midX, y), new GodotVec2(midX, yEnd), _palette.CenterLine, dashW);
        }

        // Giant retro 7-segment scoreboard.
        float digitH = 88f * scale;
        float digitW = 50f * scale;
        float segThick = Math.Max(4f, 10f * scale);
        float scoreY = origin.Y + (44f * scale);
        Color leftScoreCol = _palette.LeftPaddle;
        leftScoreCol.A = 0.38f;
        Color rightScoreCol = _palette.RightPaddle;
        rightScoreCol.A = 0.38f;
        DrawRetroNumber(_snapshot.LeftScore, new GodotVec2(midX - (68f * scale), scoreY), digitW, digitH, segThick, alignRight: true, leftScoreCol);
        DrawRetroNumber(_snapshot.RightScore, new GodotVec2(midX + (68f * scale), scoreY), digitW, digitH, segThick, alignRight: false, rightScoreCol);

        // Central bumpers modifier.
        for (int i = 0; i < _snapshot.Bumpers.Count; i++)
        {
            var bumper = _snapshot.Bumpers[i];
            GodotVec2 bp = ToScreen(bumper.Position.X, bumper.Position.Y);
            float br = (float)bumper.Radius * scale;
            float flash = (float)Math.Clamp(bumper.FlashTimer / 0.22, 0.0, 1.0);
            if (flash > 0f)
            {
                Color halo = _palette.BumperStroke;
                halo.A = 0.45f * flash;
                DrawCircle(bp, br + (12f * scale * flash), halo);
            }
            DrawCircle(bp, br, _palette.BumperFill.Lerp(_palette.BumperStroke, flash * 0.55f));
            DrawArc(bp, br, 0f, Mathf.Tau, 40, _palette.BumperStroke, Math.Max(2f, 4f * scale));
            DrawArc(bp, br * 0.55f, 0f, Mathf.Tau, 28, _palette.Accent, Math.Max(1.5f, 2f * scale));
        }

        // Ball trails.
        if (!_reducedMotion)
        {
            foreach (var kv in _trails)
            {
                int idx = 0;
                int count = kv.Value.Count;
                foreach (var p in kv.Value)
                {
                    float frac = (float)(idx + 1) / Math.Max(1, count);
                    Color tc = _palette.Accent;
                    tc.A = frac * 0.32f;
                    DrawCircle(ToScreen(p.X, p.Y), (float)PongSession.BallRadius * scale * (0.35f + (0.55f * frac)), tc);
                    idx++;
                }
            }
        }

        // Balls & spin indicator halo.
        for (int i = 0; i < _snapshot.Balls.Count; i++)
        {
            var ball = _snapshot.Balls[i];
            GodotVec2 bp = ToScreen(ball.Position.X, ball.Position.Y);
            float br = (float)ball.Radius * scale;

            if (Math.Abs(ball.Spin) > 0.08)
            {
                Color spinCol = ball.Spin > 0 ? _palette.SpinHaloPositive : _palette.SpinHaloNegative;
                float spinNorm = (float)Math.Clamp(Math.Abs(ball.Spin) / PongSession.MaxSpin, 0.0, 1.0);
                Color halo = spinCol;
                halo.A = 0.28f + (0.35f * spinNorm);
                DrawCircle(bp, br + ((5f + (7f * spinNorm)) * scale), halo);

                // Curved arc indicating direction of spin rotation.
                float arcStart = (float)_clockSeconds * (ball.Spin > 0 ? 9f : -9f);
                DrawArc(bp, br + (6f * scale), arcStart, arcStart + (Mathf.Pi * 1.1f), 16, spinCol, Math.Max(2f, 2.5f * scale));
            }

            DrawCircle(bp, br, _palette.Ball);
        }

        // Paddles.
        float halfPW = (float)(_snapshot.PaddleWidth * 0.5) * scale;
        float leftHalfH = (float)(_snapshot.LeftPaddleHeight * 0.5) * scale;
        float rightHalfH = (float)(_snapshot.RightPaddleHeight * 0.5) * scale;
        GodotVec2 leftCenter = ToScreen(_snapshot.LeftPaddleX, _snapshot.LeftPaddleY);
        GodotVec2 rightCenter = ToScreen(_snapshot.RightPaddleX, _snapshot.RightPaddleY);

        DrawRect(new Rect2(leftCenter.X - halfPW, leftCenter.Y - leftHalfH, halfPW * 2f, leftHalfH * 2f), _palette.LeftPaddle);
        DrawRect(new Rect2(rightCenter.X - halfPW, rightCenter.Y - rightHalfH, halfPW * 2f, rightHalfH * 2f), _palette.RightPaddle);

        // Collision sparks.
        for (int i = 0; i < _sparks.Count; i++)
        {
            var s = _sparks[i];
            float alpha = Math.Clamp(s.Life / Math.Max(0.01f, s.MaxLife), 0f, 1f);
            Color sc = s.Color;
            sc.A = alpha;
            DrawCircle(ToScreen(s.Position.X, s.Position.Y), Math.Max(1.5f, 3.5f * scale * alpha), sc);
        }

        // Serve countdown and directional arrow during 0.9 s pause.
        Font font = ThemeDB.FallbackFont;
        if (_snapshot.ServeTimer > 0.0 && !_snapshot.IsFinished)
        {
            float cy = origin.Y + (drawH * 0.5f);
            float dir = _snapshot.NextServeDirection >= 0 ? 1f : -1f;
            float arrowLen = 46f * scale;
            var aStart = new GodotVec2(midX - (dir * 18f * scale), cy);
            var aEnd = new GodotVec2(midX + (dir * arrowLen), cy);
            DrawLine(aStart, aEnd, _palette.Selected, Math.Max(3f, 5f * scale));
            DrawLine(aEnd, aEnd + new GodotVec2(-dir * 14f * scale, -12f * scale), _palette.Selected, Math.Max(3f, 5f * scale));
            DrawLine(aEnd, aEnd + new GodotVec2(-dir * 14f * scale, 12f * scale), _palette.Selected, Math.Max(3f, 5f * scale));

            int serveSize = Math.Max(16, (int)(24f * scale * Math.Min(_uiScale, 1.35f)));
            string serveText = $"SAQUE {_snapshot.ServeTimer:0.0}s";
            DrawString(font, new GodotVec2(midX - (70f * scale), cy + (48f * scale)), serveText, HorizontalAlignment.Center, 140f * scale, serveSize, _palette.Selected);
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
