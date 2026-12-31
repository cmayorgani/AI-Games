using System;
using System.Collections.Generic;
using BubbleShot.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace BubbleShot.GodotUi;

public partial class ArenaCanvas : Control
{
    private sealed class Particle
    {
        public GodotVec2 Pos;
        public GodotVec2 Vel;
        public Color Color;
        public float Life;
        public float MaxLife;
        public float Size;
    }

    private BubbleShotSnapshot? _snapshot;
    private BubbleShotSnapshot? _snapshot2;
    private bool _isVersus;
    private BubblePalette _palette = GameTheme.NeonCristal;
    private readonly List<Particle> _particles = new();
    private readonly List<Particle> _particles2 = new();
    private readonly Random _rng = new(9001);
    private float _pulseTime;
    private float _uiScale = 1.0f;
    private bool _reducedMotion;
    private bool _showSymbols = true;
    private AimGuideMode _aimGuide = AimGuideMode.Completa;

    // Cached transform for mouse aiming inside the board
    private Rect2 _boardRect = new(0, 0, (float)HexGrid.BoardWidth, (float)HexGrid.BoardHeight);
    private float _scale = 1.0f;

    public Rect2 BoardRect => _boardRect;

    public void ApplyPalette(BubblePalette palette)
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
            _particles2.Clear();
        }
        QueueRedraw();
    }

    public void SetShowSymbols(bool show)
    {
        _showSymbols = show;
        QueueRedraw();
    }

    public void SetAimGuide(AimGuideMode guide)
    {
        _aimGuide = guide;
        QueueRedraw();
    }

    public double? ScreenToAimAngleDegrees(GodotVec2 localPos)
    {
        if (!_boardRect.HasPoint(localPos))
        {
            return null;
        }

        float bx = (localPos.X - _boardRect.Position.X) / Math.Max(0.001f, _scale);
        float by = (localPos.Y - _boardRect.Position.Y) / Math.Max(0.001f, _scale);
        var dir = new Vec2(bx - HexGrid.CannonPosition.X, by - HexGrid.CannonPosition.Y);
        if (dir.Y >= -12.0)
        {
            return null;
        }

        return BubbleShotSession.DirectionToAngleDegrees(dir);
    }

    public void UpdateSnapshot(BubbleShotSnapshot snapshot, double dt)
    {
        _isVersus = false;
        _snapshot = snapshot;
        _snapshot2 = null;
        _pulseTime += (float)dt;
        SpawnAndStepParticles(snapshot, _particles, dt);
        QueueRedraw();
    }

    public void UpdateVersusSnapshots(BubbleShotSnapshot p1, BubbleShotSnapshot p2, double dt)
    {
        _isVersus = true;
        _snapshot = p1;
        _snapshot2 = p2;
        _pulseTime += (float)dt;
        SpawnAndStepParticles(p1, _particles, dt);
        SpawnAndStepParticles(p2, _particles2, dt);
        QueueRedraw();
    }

    private void SpawnAndStepParticles(BubbleShotSnapshot snapshot, List<Particle> particles, double dt)
    {
        if (!_reducedMotion && snapshot.PopEvents.Count > 0)
        {
            foreach (PopParticleEvent evt in snapshot.PopEvents)
            {
                Color c = evt.Kind == BubbleKind.Stone
                    ? _palette.BubbleStone
                    : _palette.GetBubbleColor(evt.Color);
                int count = evt.IsBlast ? 14 : (evt.IsAvalanche ? 6 : 9);
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                    float speed = (float)(60.0 + (_rng.NextDouble() * (evt.IsBlast ? 240.0 : 160.0)));
                    float life = (float)(0.28 + (_rng.NextDouble() * 0.30));
                    particles.Add(new Particle
                    {
                        Pos = new GodotVec2((float)evt.Position.X, (float)evt.Position.Y),
                        Vel = new GodotVec2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed - 35f),
                        Color = evt.IsBlast ? c.Lightened(0.25f) : c,
                        Life = life,
                        MaxLife = life,
                        Size = evt.IsBlast ? 6f : 4.5f
                    });
                }
            }
        }

        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.Life -= (float)dt;
            if (p.Life <= 0f)
            {
                particles.RemoveAt(i);
            }
            else
            {
                p.Vel = new GodotVec2(p.Vel.X, p.Vel.Y + (420f * (float)dt));
                p.Pos += p.Vel * (float)dt;
            }
        }
    }

    public override void _Draw()
    {
        // Background fill
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg);

        if (Size.X < 64 || Size.Y < 64)
        {
            return;
        }

        if (_isVersus && _snapshot != null && _snapshot2 != null)
        {
            DrawVersusArena(_snapshot, _snapshot2);
            return;
        }

        float pad = 20f;
        float boardW = (float)HexGrid.BoardWidth;
        float boardH = (float)HexGrid.BoardHeight;

        // Reserve space for side info panel on wide screens
        bool wide = Size.X >= 760f;
        float sidePanelReserve = wide ? Math.Clamp(260f * Math.Min(_uiScale, 1.35f), 250f, 360f) : 0f;
        float availW = Math.Max(200f, Size.X - sidePanelReserve - (pad * 3f));
        float availH = Math.Max(240f, Size.Y - (pad * 2f));

        _scale = Math.Min(availW / boardW, availH / boardH);
        float drawW = boardW * _scale;
        float drawH = boardH * _scale;
        float totalW = drawW + (wide ? sidePanelReserve + pad : 0f);
        float startX = ((Size.X - totalW) * 0.5f);
        float startY = ((Size.Y - drawH) * 0.5f);

        _boardRect = new Rect2(startX, startY, drawW, drawH);

        DrawSingleBoard(_boardRect, _scale, _snapshot, _particles);

        // Side tactical HUD panel
        if (wide && _snapshot != null)
        {
            float radius = (float)HexGrid.BubbleRadius * _scale;
            var panelRect = new Rect2(_boardRect.End.X + pad, _boardRect.Position.Y, sidePanelReserve, drawH);
            DrawSideHud(panelRect, _snapshot, radius);
        }
    }

    private void DrawVersusArena(BubbleShotSnapshot p1, BubbleShotSnapshot p2)
    {
        float pad = 14f;
        float headerH = 44f;
        float barW = 18f;
        float centerGap = 36f;
        float innerGap = 8f;
        float boardW = (float)HexGrid.BoardWidth;
        float boardH = (float)HexGrid.BoardHeight;

        float availW = Math.Max(300f, Size.X - (pad * 2f) - (barW * 2f) - (innerGap * 2f) - centerGap);
        float availH = Math.Max(220f, Size.Y - (pad * 2f) - headerH);
        float scale = Math.Min((availW * 0.5f) / boardW, availH / boardH);

        float drawW = boardW * scale;
        float drawH = boardH * scale;
        float totalW = (drawW * 2f) + (barW * 2f) + (innerGap * 2f) + centerGap;
        float originX = (Size.X - totalW) * 0.5f;
        float boardY = ((Size.Y - (drawH + headerH)) * 0.5f) + headerH;

        var p1Rect = new Rect2(originX, boardY, drawW, drawH);
        var p1BarRect = new Rect2(p1Rect.End.X + innerGap, boardY, barW, drawH);
        var p2BarRect = new Rect2(p1BarRect.End.X + centerGap, boardY, barW, drawH);
        var p2Rect = new Rect2(p2BarRect.End.X + innerGap, boardY, drawW, drawH);

        _boardRect = p1Rect;
        _scale = scale;

        DrawVersusHeader(new Rect2(p1Rect.Position.X, boardY - headerH, drawW, headerH - 4f), "J1 · A/D · W/Esp · C", p1);
        DrawSingleBoard(p1Rect, scale, p1, _particles);
        DrawAttackBar(p1BarRect, p1.PendingAttackBubbles);

        float divX = p1BarRect.End.X + (centerGap * 0.5f);
        DrawLine(new GodotVec2(divX, boardY - headerH + 8f), new GodotVec2(divX, boardY + drawH), _palette.Border, 1.5f);

        DrawAttackBar(p2BarRect, p2.PendingAttackBubbles);
        DrawVersusHeader(new Rect2(p2Rect.Position.X, boardY - headerH, drawW, headerH - 4f), "J2 · ←/→ · ↑/Enter · Shift", p2);
        DrawSingleBoard(p2Rect, scale, p2, _particles2);
    }

    private void DrawVersusHeader(Rect2 rect, string label, BubbleShotSnapshot snap)
    {
        Font font = ThemeDB.FallbackFont;
        Color titleCol = snap.Phase == GamePhase.Victory
            ? _palette.AccentAlt
            : snap.Phase == GamePhase.GameOver
                ? _palette.DangerLine
                : _palette.Accent;
        string stateTag = snap.Phase switch
        {
            GamePhase.Victory => " · ¡GANADOR!",
            GamePhase.GameOver => " · FIN",
            _ => ""
        };
        DrawString(font, new GodotVec2(rect.Position.X, rect.Position.Y + 15f), label + stateTag,
            HorizontalAlignment.Center, rect.Size.X, 13, titleCol);
        DrawString(font, new GodotVec2(rect.Position.X, rect.Position.Y + 34f),
            $"PTS: {snap.Score:N0} · ATK: {snap.AttackSent} · Racha x{Math.Max(1, snap.Streak)}",
            HorizontalAlignment.Center, rect.Size.X, 12, _palette.Text);
    }

    private void DrawAttackBar(Rect2 barRect, int pendingBubbles)
    {
        DrawRect(barRect, _palette.Surface, filled: true);
        DrawRect(barRect, _palette.Border, filled: false, width: 1.5f);
        if (pendingBubbles <= 0)
        {
            return;
        }

        float ratio = Math.Clamp(pendingBubbles / (float)(BubbleShotSession.AttackRowThreshold * 2), 0f, 1f);
        float fillH = barRect.Size.Y * ratio;
        var fill = new Rect2(barRect.Position.X + 2f, barRect.End.Y - fillH + 2f, Math.Max(1f, barRect.Size.X - 4f), Math.Max(2f, fillH - 4f));
        Color col = pendingBubbles >= BubbleShotSession.AttackRowThreshold ? _palette.DangerLine : _palette.BubbleAmber;
        DrawRect(fill, col, filled: true);

        Font font = ThemeDB.FallbackFont;
        DrawString(font, new GodotVec2(barRect.Position.X - 6f, barRect.Position.Y - 6f), $"{pendingBubbles}",
            HorizontalAlignment.Center, barRect.Size.X + 12f, 11, col);
    }

    private void DrawSingleBoard(Rect2 boardRect, float scale, BubbleShotSnapshot? snapshot, List<Particle> particles)
    {
        var oldRect = _boardRect;
        var oldScale = _scale;
        _boardRect = boardRect;
        _scale = scale;

        float drawW = boardRect.Size.X;

        // Outer frame & board background
        var frameRect = boardRect.Grow(5f);
        DrawRect(frameRect, _palette.Surface);
        DrawRect(boardRect, _palette.BoardBg);

        if (snapshot == null)
        {
            DrawRect(boardRect, _palette.BoardWall, filled: false, width: 3f);
            _boardRect = oldRect;
            _scale = oldScale;
            return;
        }

        // Subtle hex-column guide lines
        for (int c = 1; c < HexGrid.EvenRowColumns; c++)
        {
            float gx = ToScreenX(c * HexGrid.BubbleDiameter);
            DrawLine(new GodotVec2(gx, boardRect.Position.Y), new GodotVec2(gx, boardRect.End.Y),
                new Color(_palette.Border, 0.20f), 1f);
        }

        // Ceiling press block (in Puzzle mode or ceiling offset > 0)
        float ceilingY = ToScreenY(snapshot.CeilingOffsetY);
        if (ceilingY > boardRect.Position.Y + 1f)
        {
            var ceilRect = new Rect2(boardRect.Position.X, boardRect.Position.Y, drawW, ceilingY - boardRect.Position.Y);
            DrawRect(ceilRect, _palette.CeilingBg);
            float stripeW = 22f * scale;
            for (float sx = boardRect.Position.X; sx < boardRect.End.X; sx += stripeW * 2f)
            {
                float w = Math.Min(stripeW, boardRect.End.X - sx);
                DrawRect(new Rect2(sx, ceilRect.End.Y - (8f * scale), w, 8f * scale), _palette.CeilingStripe);
            }
            DrawLine(new GodotVec2(boardRect.Position.X, ceilingY), new GodotVec2(boardRect.End.X, ceilingY),
                _palette.CeilingStripe, 3f);
        }

        // Danger line
        float dangerY = ToScreenY(snapshot.DangerLineY);
        float dangerAlpha = snapshot.DangerWarning && !_reducedMotion
            ? 0.55f + (0.45f * MathF.Sin(_pulseTime * 9f))
            : (snapshot.DangerWarning ? 0.95f : 0.45f);
        Color dangerColor = new Color(_palette.DangerLine, dangerAlpha);
        float dashLen = 12f * scale;
        for (float dx = boardRect.Position.X + 4f; dx < boardRect.End.X - 4f; dx += dashLen * 1.8f)
        {
            DrawLine(new GodotVec2(dx, dangerY),
                new GodotVec2(Math.Min(dx + dashLen, boardRect.End.X - 4f), dangerY),
                dangerColor, snapshot.DangerWarning ? 3f : 2f);
        }

        // Aim guide trajectory + ghost landing bubble
        if (snapshot.Phase == GamePhase.Playing && !snapshot.Projectile.HasValue)
        {
            DrawAimGuide(snapshot.AimPreview);
        }

        // Static grid bubbles
        float radius = (float)HexGrid.BubbleRadius * scale;
        foreach (var kv in snapshot.Grid)
        {
            Vec2 center = GetGridCenter(snapshot.TopRowParity, snapshot.CeilingOffsetY, kv.Key);
            DrawBubble(ToScreen(center), radius, kv.Value, alpha: 1.0f);
        }

        // Falling avalanche bubbles
        foreach (FallingBubble fb in snapshot.FallingBubbles)
        {
            GodotVec2 sp = ToScreen(fb.Position);
            if (sp.Y > boardRect.Position.Y - radius && sp.Y < boardRect.End.Y + (radius * 2.5f))
            {
                DrawBubble(sp, radius, fb.Bubble, alpha: 0.92f);
            }
        }

        // Laser row flash
        if (snapshot.LaserFlashTimer > 0.0)
        {
            float ly = ToScreenY(snapshot.LastLaserRowY);
            float t = (float)Math.Clamp(snapshot.LaserFlashTimer / 0.32, 0.0, 1.0);
            DrawLine(new GodotVec2(boardRect.Position.X, ly), new GodotVec2(boardRect.End.X, ly),
                new Color(_palette.AccentAlt, t), 16f * scale * t);
            DrawLine(new GodotVec2(boardRect.Position.X, ly), new GodotVec2(boardRect.End.X, ly),
                new Color(Colors.White, t), 6f * scale * t);
        }

        // Bomb blast flash
        if (snapshot.BlastFlashTimer > 0.0)
        {
            float t = (float)Math.Clamp(snapshot.BlastFlashTimer / 0.35, 0.0, 1.0);
            float blastR = (float)BubbleShotSession.BombBlastRadius * scale * (1.15f - (0.35f * t));
            DrawCircle(ToScreen(snapshot.LastBlastPosition), blastR, new Color(_palette.BubbleAmber, 0.35f * t));
            DrawArc(ToScreen(snapshot.LastBlastPosition), blastR, 0f, MathF.Tau, 32,
                new Color(Colors.White, 0.85f * t), 4f);
        }

        // Active projectile
        if (snapshot.Projectile.HasValue)
        {
            DrawBubble(ToScreen(snapshot.Projectile.Value.Position), radius, snapshot.Projectile.Value.Bubble, 1.0f);
        }

        // Particles
        foreach (Particle p in particles)
        {
            float alpha = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
            DrawCircle(new GodotVec2(ToScreenX(p.Pos.X), ToScreenY(p.Pos.Y)),
                p.Size * scale * (0.4f + (0.6f * alpha)), new Color(p.Color, alpha));
        }

        // Cannon turret and current/next bubbles
        DrawCannon(snapshot, radius);

        // Crisp side walls
        DrawLine(new GodotVec2(boardRect.Position.X, boardRect.Position.Y),
            new GodotVec2(boardRect.Position.X, boardRect.End.Y), _palette.BoardWall, 4f);
        DrawLine(new GodotVec2(boardRect.End.X, boardRect.Position.Y),
            new GodotVec2(boardRect.End.X, boardRect.End.Y), _palette.BoardWall, 4f);
        DrawLine(new GodotVec2(boardRect.Position.X, boardRect.End.Y),
            new GodotVec2(boardRect.End.X, boardRect.End.Y), _palette.Border, 3f);

        _boardRect = oldRect;
        _scale = oldScale;
    }

    private void DrawAimGuide(AimPreview preview)
    {
        if (preview.Points.Count < 2)
        {
            return;
        }

        int maxSegments = _aimGuide switch
        {
            AimGuideMode.Corta => 1,
            AimGuideMode.UnRebote => Math.Min(2, preview.Points.Count - 1),
            _ => preview.Points.Count - 1
        };

        for (int s = 0; s < maxSegments; s++)
        {
            GodotVec2 a = ToScreen(preview.Points[s]);
            GodotVec2 b = ToScreen(preview.Points[s + 1]);
            GodotVec2 delta = b - a;
            float len = delta.Length();
            if (len < 1f)
            {
                continue;
            }

            if (_aimGuide == AimGuideMode.Corta)
            {
                float cap = Math.Min(len, 190f * _scale);
                b = a + (delta.Normalized() * cap);
                len = cap;
            }

            Color col = s == 0 ? _palette.GuideDirect : _palette.GuideBounce;
            float step = 16f * _scale;
            GodotVec2 dir = delta.Normalized();
            for (float d = 26f * _scale; d < len; d += step)
            {
                GodotVec2 pt = a + (dir * d);
                DrawCircle(pt, Math.Max(2.2f, 3.2f * _scale), new Color(col, 0.85f));
            }
        }

        // Draw ghost landing bubble only when guide covers landing point
        bool showGhost = _aimGuide == AimGuideMode.Completa ||
                         (_aimGuide == AimGuideMode.UnRebote && preview.BounceCount <= 1);
        if (showGhost && preview.LandingCenter.HasValue)
        {
            GodotVec2 lc = ToScreen(preview.LandingCenter.Value);
            float r = (float)HexGrid.BubbleRadius * _scale;
            Color gc = preview.BounceCount >= 1 ? _palette.GuideBounce : _palette.GuideDirect;
            DrawArc(lc, r * 0.88f, 0f, MathF.Tau, 24, new Color(gc, 0.78f), 2.5f);
            DrawCircle(lc, r * 0.30f, new Color(gc, 0.35f));
        }
    }

    private void DrawCannon(BubbleShotSnapshot snap, float radius)
    {
        GodotVec2 cpos = ToScreen(snap.CannonPosition);
        float rad = (float)(snap.AimAngleDegrees * Math.PI / 180.0);
        var forward = new GodotVec2(MathF.Sin(rad), -MathF.Cos(rad));
        var right = new GodotVec2(-forward.Y, forward.X);

        float barrelLen = 46f * _scale;
        float halfW = 13f * _scale;
        GodotVec2[] barrel =
        {
            cpos - (right * halfW),
            cpos + (right * halfW),
            cpos + (forward * barrelLen) + (right * (halfW * 0.78f)),
            cpos + (forward * barrelLen) - (right * (halfW * 0.78f))
        };
        DrawPolygon(barrel, new[] { _palette.SurfaceAlt, _palette.SurfaceAlt, _palette.Accent, _palette.Accent });
        DrawPolyline(new[] { barrel[0], barrel[1], barrel[2], barrel[3], barrel[0] }, _palette.Text, 2f);

        // Turret ring
        DrawCircle(cpos, radius * 1.18f, _palette.Surface);
        DrawArc(cpos, radius * 1.18f, 0f, MathF.Tau, 28, _palette.BoardWall, 3f);

        // Current loaded bubble
        DrawBubble(cpos, radius * 0.90f, snap.CurrentBubble, 1.0f);

        // Small NextBubble tray to the left of cannon inside board
        GodotVec2 nextPos = ToScreen(new Vec2(HexGrid.CannonPosition.X - 105.0, HexGrid.CannonPosition.Y + 6.0));
        DrawCircle(nextPos, radius * 0.85f, _palette.Surface);
        DrawArc(nextPos, radius * 0.85f, 0f, MathF.Tau, 24, _palette.Border, 2f);
        DrawBubble(nextPos, radius * 0.68f, snap.NextBubble, 1.0f);

        Font font = ThemeDB.FallbackFont;
        int fs = Math.Max(10, (int)Math.Round(12f * _scale));
        DrawString(font, nextPos + new GodotVec2(-18f * _scale, -radius * 1.05f), "SIG",
            HorizontalAlignment.Left, -1, fs, _palette.TextMuted);
    }

    private void DrawBubble(GodotVec2 center, float radius, BubbleCell cell, float alpha)
    {
        Color baseColor = cell.Kind switch
        {
            BubbleKind.Stone => _palette.BubbleStone,
            BubbleKind.Bomb => new Color("#1f2937"),
            BubbleKind.Rainbow => Color.FromHsv((_pulseTime * 0.45f) % 1.0f, 0.80f, 0.98f),
            BubbleKind.LaserRow => new Color("#0ea5e9"),
            BubbleKind.ColorEraser => new Color("#f8fafc"),
            _ => _palette.GetBubbleColor(cell.Color)
        };

        baseColor = new Color(baseColor, alpha);
        DrawCircle(center, radius * 0.95f, baseColor);

        // Specular highlight
        if (cell.Kind != BubbleKind.Stone)
        {
            DrawCircle(center + new GodotVec2(-radius * 0.28f, -radius * 0.28f), radius * 0.26f,
                new Color(Colors.White, 0.42f * alpha));
        }

        Color rimColor = cell.Kind switch
        {
            BubbleKind.Bomb => _palette.BubbleAmber,
            BubbleKind.Rainbow => Colors.White,
            BubbleKind.LaserRow => _palette.AccentAlt,
            BubbleKind.ColorEraser => _palette.Accent,
            BubbleKind.Stone => new Color("#cbd5e1"),
            _ => _palette.Id == BubblePaletteId.AltoContraste ? Colors.White : baseColor.Darkened(0.45f)
        };
        DrawArc(center, radius * 0.94f, 0f, MathF.Tau, 24, new Color(rimColor, alpha),
            _palette.Id == BubblePaletteId.AltoContraste ? 3.0f : 2.0f);

        Font font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(12, (int)Math.Round(radius * 0.95f));
        string glyph = cell.Kind switch
        {
            BubbleKind.Bomb => "✹",
            BubbleKind.Rainbow => "✦",
            BubbleKind.LaserRow => "═",
            BubbleKind.ColorEraser => "◌",
            BubbleKind.Stone => "⛨",
            _ => _showSymbols ? GameTheme.GetSymbol(cell.Color) : string.Empty
        };

        if (!string.IsNullOrEmpty(glyph))
        {
            Color glyphColor = cell.Kind == BubbleKind.ColorEraser
                ? _palette.Bg
                : (cell.Color == BubbleColor.Amber && cell.Kind == BubbleKind.Normal ? new Color("#111827") : Colors.White);
            GodotVec2 gSize = font.GetStringSize(glyph, HorizontalAlignment.Center, -1, fontSize);
            DrawString(font, center + new GodotVec2(-gSize.X * 0.5f, gSize.Y * 0.30f), glyph,
                HorizontalAlignment.Left, -1, fontSize, new Color(glyphColor, alpha));
        }
    }

    private void DrawSideHud(Rect2 rect, BubbleShotSnapshot snap, float bubbleRadius)
    {
        DrawStyleBox(GameTheme.MakeBox(_palette.Surface, _palette.Border, 2, 10, 14), rect);
        Font font = ThemeDB.FallbackFont;
        float x = rect.Position.X + 16f;
        float w = rect.Size.X - 32f;
        float y = rect.Position.Y + 34f;
        int titleFs = Math.Clamp((int)Math.Round(18f * Math.Min(_uiScale, 1.3f)), 16, 24);
        int valueFs = Math.Clamp((int)Math.Round(24f * Math.Min(_uiScale, 1.3f)), 20, 32);
        int bodyFs = Math.Clamp((int)Math.Round(14f * Math.Min(_uiScale, 1.25f)), 13, 18);

        string modeLabel = snap.Mode == BubbleShotMode.Puzzle
            ? $"NIVEL {snap.LevelNumber}/{snap.TotalLevels}"
            : "MODO INFINITO";
        DrawString(font, new GodotVec2(x, y), modeLabel, HorizontalAlignment.Left, w, titleFs, _palette.Accent);
        y += 22f;
        DrawString(font, new GodotVec2(x, y), snap.LevelName, HorizontalAlignment.Left, w, bodyFs, _palette.Text);
        y += 34f;

        DrawString(font, new GodotVec2(x, y), "PUNTUACIÓN", HorizontalAlignment.Left, w, bodyFs, _palette.TextMuted);
        y += 28f;
        DrawString(font, new GodotVec2(x, y), snap.Score.ToString("N0"), HorizontalAlignment.Left, w, valueFs, _palette.AccentAlt);
        y += 34f;

        DrawString(font, new GodotVec2(x, y), $"Racha: x{Math.Max(1, snap.Streak)} (Máx {snap.MaxStreak})",
            HorizontalAlignment.Left, w, bodyFs, _palette.Text);
        y += 22f;
        DrawString(font, new GodotVec2(x, y), $"Rebotes: {snap.BankShotsLanded} · Avalancha: {snap.MaxAvalanche}",
            HorizontalAlignment.Left, w, bodyFs, _palette.TextMuted);
        y += 30f;

        // Ceiling drop pressure pips
        DrawString(font, new GodotVec2(x, y),
            snap.Mode == BubbleShotMode.Puzzle ? "TECHO BAJA EN:" : "FILA NUEVA EN:",
            HorizontalAlignment.Left, w, bodyFs, _palette.TextMuted);
        y += 14f;
        float pipSpacing = Math.Min(26f, w / Math.Max(1, snap.DropInterval));
        for (int i = 0; i < snap.DropInterval; i++)
        {
            GodotVec2 pc = new(x + 9f + (i * pipSpacing), y + 8f);
            bool filled = i < snap.ShotsUntilDrop;
            Color pCol = snap.ShotsUntilDrop <= 2 ? _palette.DangerLine : _palette.Accent;
            DrawCircle(pc, 7f, filled ? pCol : _palette.SurfaceAlt);
            DrawArc(pc, 7f, 0f, MathF.Tau, 16, _palette.Border, 1.5f);
        }
        y += 38f;

        // Special meter bar
        DrawString(font, new GodotVec2(x, y), $"ENERGÍA ESPECIAL: {Math.Round(snap.SpecialMeter)}%",
            HorizontalAlignment.Left, w, bodyFs, _palette.TextMuted);
        y += 10f;
        var barBg = new Rect2(x, y, w, 16f);
        DrawRect(barBg, _palette.Bg);
        DrawRect(new Rect2(x, y, w * (float)Math.Clamp(snap.SpecialMeter / 100.0, 0.0, 1.0), 16f), _palette.AccentAlt);
        DrawRect(barBg, _palette.Border, filled: false, width: 1.5f);
        y += 40f;

        // Current & Next preview
        DrawString(font, new GodotVec2(x, y), "ACTIVA / SIGUIENTE (C / Shift)",
            HorizontalAlignment.Left, w, bodyFs, _palette.TextMuted);
        y += 36f;
        float previewR = Math.Clamp(bubbleRadius * 0.9f, 16f, 26f);
        DrawBubble(new GodotVec2(x + previewR + 8f, y), previewR, snap.CurrentBubble, 1.0f);
        DrawBubble(new GodotVec2(x + (previewR * 3.4f) + 12f, y), previewR * 0.80f, snap.NextBubble, 1.0f);
        y += 48f;

        // Controls quick legend
        DrawString(font, new GodotVec2(x, y), "CONTROLES", HorizontalAlignment.Left, w, bodyFs, _palette.Accent);
        y += 20f;
        string[] tips =
        {
            "Ratón: Apuntar / Clic izq. disparar",
            "Clic der. / C / Tab: Cambiar",
            "←/→ o A/D: Girar cañón",
            "Espacio / W / ↑: Disparar",
            "F1: Instrucciones · P/Esc: Pausa"
        };
        foreach (string tip in tips)
        {
            if (y + 18f > rect.End.Y - 10f)
            {
                break;
            }
            DrawString(font, new GodotVec2(x, y), tip, HorizontalAlignment.Left, w, Math.Max(11, bodyFs - 2), _palette.TextMuted);
            y += 19f;
        }
    }

    private Vec2 GetGridCenter(int topRowParity, double ceilingOffsetY, GridCoord coord)
    {
        int parity = (coord.Row + topRowParity) & 1;
        double offsetX = parity == 0 ? HexGrid.BubbleRadius : HexGrid.BubbleDiameter;
        double x = offsetX + (coord.Col * HexGrid.BubbleDiameter);
        double y = ceilingOffsetY + HexGrid.BubbleRadius + (coord.Row * HexGrid.RowHeight);
        return new Vec2(x, y);
    }

    private GodotVec2 ToScreen(Vec2 boardPos)
        => new(ToScreenX(boardPos.X), ToScreenY(boardPos.Y));

    private float ToScreenX(double boardX)
        => _boardRect.Position.X + ((float)boardX * _scale);

    private float ToScreenY(double boardY)
        => _boardRect.Position.Y + ((float)boardY * _scale);
}
