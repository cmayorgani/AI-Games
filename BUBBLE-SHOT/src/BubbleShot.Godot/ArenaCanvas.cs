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
        public bool IsBlast;
    }

    private sealed class ShockRing
    {
        public GodotVec2 Pos;
        public Color Color;
        public float Life;
        public float MaxLife;
        public float MaxRadius;
    }

    private BubbleShotSnapshot? _snapshot;
    private BubbleShotSnapshot? _snapshot2;
    private bool _isVersus;
    private BubblePalette _palette = GameTheme.NeonCristal;
    private readonly BubbleVisuals _visuals = new();
    private readonly List<Particle> _particles = new();
    private readonly List<Particle> _particles2 = new();
    private readonly List<ShockRing> _rings = new();
    private readonly List<ShockRing> _rings2 = new();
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

    public override void _ExitTree()
    {
        _visuals.Dispose();
    }

    public void ApplyPalette(BubblePalette palette)
    {
        _palette = palette;
        _visuals.EnsureForPalette(palette);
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
            _rings.Clear();
            _rings2.Clear();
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
        SpawnAndStepParticles(snapshot, _particles, _rings, dt);
        QueueRedraw();
    }

    public void UpdateVersusSnapshots(BubbleShotSnapshot p1, BubbleShotSnapshot p2, double dt)
    {
        _isVersus = true;
        _snapshot = p1;
        _snapshot2 = p2;
        _pulseTime += (float)dt;
        SpawnAndStepParticles(p1, _particles, _rings, dt);
        SpawnAndStepParticles(p2, _particles2, _rings2, dt);
        QueueRedraw();
    }

    private void SpawnAndStepParticles(BubbleShotSnapshot snapshot, List<Particle> particles, List<ShockRing> rings, double dt)
    {
        if (!_reducedMotion && snapshot.PopEvents.Count > 0)
        {
            foreach (PopParticleEvent evt in snapshot.PopEvents)
            {
                Color c = evt.Kind == BubbleKind.Stone
                    ? _palette.BubbleStone
                    : evt.Kind == BubbleKind.Rainbow
                        ? _palette.AccentAlt
                        : _palette.GetBubbleColor(evt.Color);
                var origin = new GodotVec2((float)evt.Position.X, (float)evt.Position.Y);

                rings.Add(new ShockRing
                {
                    Pos = origin,
                    Color = evt.IsBlast ? c.Lightened(0.30f) : c,
                    Life = evt.IsBlast ? 0.34f : 0.24f,
                    MaxLife = evt.IsBlast ? 0.34f : 0.24f,
                    MaxRadius = evt.IsBlast ? (float)HexGrid.BubbleRadius * 2.6f : (float)HexGrid.BubbleRadius * 1.45f
                });

                int count = evt.IsBlast ? 18 : (evt.IsAvalanche ? 8 : 11);
                for (int i = 0; i < count; i++)
                {
                    float angle = (float)(_rng.NextDouble() * Math.PI * 2.0);
                    float speed = (float)(75.0 + (_rng.NextDouble() * (evt.IsBlast ? 270.0 : 185.0)));
                    float life = (float)(0.26 + (_rng.NextDouble() * 0.32));
                    Color pCol = (i % 3 == 0) ? Colors.White : (evt.IsBlast ? c.Lightened(0.22f) : c);
                    particles.Add(new Particle
                    {
                        Pos = origin,
                        Vel = new GodotVec2(MathF.Cos(angle) * speed, MathF.Sin(angle) * speed - 45f),
                        Color = pCol,
                        Life = life,
                        MaxLife = life,
                        Size = evt.IsBlast ? (5.0f + ((float)_rng.NextDouble() * 3.0f)) : (3.6f + ((float)_rng.NextDouble() * 2.6f)),
                        IsBlast = evt.IsBlast
                    });
                }
            }
        }

        float fdt = (float)dt;
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.Life -= fdt;
            if (p.Life <= 0f)
            {
                particles.RemoveAt(i);
            }
            else
            {
                p.Vel = new GodotVec2(p.Vel.X * 0.985f, p.Vel.Y + (440f * fdt));
                p.Pos += p.Vel * fdt;
            }
        }

        for (int i = rings.Count - 1; i >= 0; i--)
        {
            ShockRing r = rings[i];
            r.Life -= fdt;
            if (r.Life <= 0f)
            {
                rings.RemoveAt(i);
            }
        }
    }

    public override void _Draw()
    {
        _visuals.EnsureForPalette(_palette);

        // Cached procedural backdrop (cosmic/arcade lacquer; flat dark in High Contrast)
        if (_palette.Id != BubblePaletteId.AltoContraste && _visuals.BackdropTexture != null)
        {
            DrawTextureRect(_visuals.BackdropTexture, new Rect2(GodotVec2.Zero, Size), tile: false);
        }
        else
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Bg);
        }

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
        float startX = (Size.X - totalW) * 0.5f;
        float startY = (Size.Y - drawH) * 0.5f;

        _boardRect = new Rect2(startX, startY, drawW, drawH);

        DrawSingleBoard(_boardRect, _scale, _snapshot, _particles, _rings);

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
        DrawSingleBoard(p1Rect, scale, p1, _particles, _rings);
        DrawAttackBar(p1BarRect, p1.PendingAttackBubbles);

        float divX = p1BarRect.End.X + (centerGap * 0.5f);
        DrawLine(new GodotVec2(divX, boardY - headerH + 8f), new GodotVec2(divX, boardY + drawH), _palette.Border, 1.5f);

        DrawAttackBar(p2BarRect, p2.PendingAttackBubbles);
        DrawVersusHeader(new Rect2(p2Rect.Position.X, boardY - headerH, drawW, headerH - 4f), "J2 · ←/→ · ↑/Enter · Shift", p2);
        DrawSingleBoard(p2Rect, scale, p2, _particles2, _rings2);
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

    private void DrawSingleBoard(Rect2 boardRect, float scale, BubbleShotSnapshot? snapshot, List<Particle> particles, List<ShockRing> rings)
    {
        var oldRect = _boardRect;
        var oldScale = _scale;
        _boardRect = boardRect;
        _scale = scale;

        float drawW = boardRect.Size.X;
        bool highContrast = _palette.Id == BubblePaletteId.AltoContraste;

        // 2.5D outer chassis shadow & beveled frame
        if (!highContrast)
        {
            var shadowRect = boardRect.Grow(9f);
            shadowRect.Position += new GodotVec2(0f, 5f);
            DrawRect(shadowRect, new Color(0f, 0f, 0f, 0.45f));
        }

        var frameRect = boardRect.Grow(6f);
        DrawRect(frameRect, _palette.Surface);
        DrawRect(frameRect, _palette.Border, filled: false, width: 2f);

        if (!highContrast && _visuals.BoardBackdropTexture != null)
        {
            DrawTextureRect(_visuals.BoardBackdropTexture, boardRect, tile: false);
        }
        else
        {
            DrawRect(boardRect, _palette.BoardBg);
        }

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
                new Color(_palette.Border, highContrast ? 0.25f : 0.16f), 1f);
        }

        // Ceiling press block with metallic 2.5D bevel
        float ceilingY = ToScreenY(snapshot.CeilingOffsetY);
        if (ceilingY > boardRect.Position.Y + 1f)
        {
            var ceilRect = new Rect2(boardRect.Position.X, boardRect.Position.Y, drawW, ceilingY - boardRect.Position.Y);
            DrawRect(ceilRect, _palette.CeilingBg);
            if (!highContrast)
            {
                DrawRect(new Rect2(ceilRect.Position.X, ceilRect.Position.Y, ceilRect.Size.X, Math.Min(6f * scale, ceilRect.Size.Y)),
                    new Color(1f, 1f, 1f, 0.16f));
                DrawRect(new Rect2(ceilRect.Position.X, ceilRect.End.Y, ceilRect.Size.X, 10f * scale),
                    new Color(0f, 0f, 0f, 0.34f));
            }
            float stripeW = 22f * scale;
            for (float sx = boardRect.Position.X; sx < boardRect.End.X; sx += stripeW * 2f)
            {
                float w = Math.Min(stripeW, boardRect.End.X - sx);
                DrawRect(new Rect2(sx, ceilRect.End.Y - (8f * scale), w, 8f * scale), _palette.CeilingStripe);
            }
            DrawLine(new GodotVec2(boardRect.Position.X, ceilingY), new GodotVec2(boardRect.End.X, ceilingY),
                _palette.CeilingStripe, 3f);
        }

        // Danger line with subtle warning glow
        float dangerY = ToScreenY(snapshot.DangerLineY);
        float dangerAlpha = snapshot.DangerWarning && !_reducedMotion
            ? 0.55f + (0.45f * MathF.Sin(_pulseTime * 9f))
            : (snapshot.DangerWarning ? 0.95f : 0.45f);
        Color dangerColor = new Color(_palette.DangerLine, dangerAlpha);
        if (!highContrast && snapshot.DangerWarning)
        {
            DrawLine(new GodotVec2(boardRect.Position.X + 2f, dangerY),
                new GodotVec2(boardRect.End.X - 2f, dangerY),
                new Color(_palette.DangerLine, 0.22f * dangerAlpha), 10f * scale);
        }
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

        // Static grid bubbles (with subtle contact drop shadows for 2.5D depth)
        float radius = (float)HexGrid.BubbleRadius * scale;
        if (!highContrast)
        {
            foreach (var kv in snapshot.Grid)
            {
                Vec2 center = GetGridCenter(snapshot.TopRowParity, snapshot.CeilingOffsetY, kv.Key);
                GodotVec2 sp = ToScreen(center) + new GodotVec2(radius * 0.14f, radius * 0.22f);
                DrawCircle(sp, radius * 0.92f, new Color(0f, 0f, 0f, 0.30f));
            }
        }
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
                new Color(_palette.AccentAlt, t * 0.55f), 26f * scale * t);
            DrawLine(new GodotVec2(boardRect.Position.X, ly), new GodotVec2(boardRect.End.X, ly),
                new Color(_palette.AccentAlt, t), 14f * scale * t);
            DrawLine(new GodotVec2(boardRect.Position.X, ly), new GodotVec2(boardRect.End.X, ly),
                new Color(Colors.White, t), 5f * scale * t);
        }

        // Bomb blast flash
        if (snapshot.BlastFlashTimer > 0.0)
        {
            float t = (float)Math.Clamp(snapshot.BlastFlashTimer / 0.35, 0.0, 1.0);
            float blastR = (float)BubbleShotSession.BombBlastRadius * scale * (1.18f - (0.38f * t));
            GodotVec2 bp = ToScreen(snapshot.LastBlastPosition);
            if (!highContrast && _visuals.GlowHaloTexture != null)
            {
                DrawGlow(bp, blastR * 1.15f, new Color(_palette.BubbleAmber, 0.55f * t));
            }
            DrawCircle(bp, blastR, new Color(_palette.BubbleAmber, 0.28f * t));
            DrawArc(bp, blastR, 0f, MathF.Tau, 36,
                new Color(Colors.White, 0.90f * t), 4f);
        }

        // Active projectile with faint comet glow
        if (snapshot.Projectile.HasValue)
        {
            GodotVec2 projPos = ToScreen(snapshot.Projectile.Value.Position);
            if (!highContrast && _visuals.GlowHaloTexture != null)
            {
                Color pCol = _palette.GetBubbleColor(snapshot.Projectile.Value.Bubble.Color);
                DrawGlow(projPos, radius * 1.65f, new Color(pCol, 0.45f));
            }
            DrawBubble(projPos, radius, snapshot.Projectile.Value.Bubble, 1.0f);
        }

        // Expanding pop/avalanche shock rings
        if (!_reducedMotion)
        {
            foreach (ShockRing r in rings)
            {
                float progress = 1f - Math.Clamp(r.Life / r.MaxLife, 0f, 1f);
                float alpha = Math.Clamp(1f - progress, 0f, 1f);
                float curR = r.MaxRadius * (0.28f + (0.72f * progress)) * scale;
                DrawArc(new GodotVec2(ToScreenX(r.Pos.X), ToScreenY(r.Pos.Y)), curR, 0f, MathF.Tau, 24,
                    new Color(r.Color, alpha * 0.72f), Math.Max(1.5f, 3.2f * alpha));
            }
        }

        // Pop/avalanche burst particles
        foreach (Particle p in particles)
        {
            float alpha = Math.Clamp(p.Life / p.MaxLife, 0f, 1f);
            GodotVec2 sp = new(ToScreenX(p.Pos.X), ToScreenY(p.Pos.Y));
            float ps = p.Size * scale * (0.4f + (0.6f * alpha));
            if (!highContrast && p.IsBlast && _visuals.GlowHaloTexture != null)
            {
                DrawGlow(sp, ps * 2.2f, new Color(p.Color, alpha * 0.50f));
            }
            DrawCircle(sp, ps, new Color(p.Color, alpha));
        }

        // Upgraded 2.5D cannon turret and current/next bubbles
        DrawCannon(snapshot, radius);

        // Crisp side walls with inner specular rail
        DrawLine(new GodotVec2(boardRect.Position.X, boardRect.Position.Y),
            new GodotVec2(boardRect.Position.X, boardRect.End.Y), _palette.BoardWall, 4f);
        DrawLine(new GodotVec2(boardRect.End.X, boardRect.Position.Y),
            new GodotVec2(boardRect.End.X, boardRect.End.Y), _palette.BoardWall, 4f);
        if (!highContrast)
        {
            DrawLine(new GodotVec2(boardRect.Position.X + 2f, boardRect.Position.Y),
                new GodotVec2(boardRect.Position.X + 2f, boardRect.End.Y), new Color(Colors.White, 0.30f), 1.2f);
            DrawLine(new GodotVec2(boardRect.End.X - 2f, boardRect.Position.Y),
                new GodotVec2(boardRect.End.X - 2f, boardRect.End.Y), new Color(Colors.White, 0.30f), 1.2f);
        }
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

        bool highContrast = _palette.Id == BubblePaletteId.AltoContraste;
        int maxSegments = _aimGuide switch
        {
            AimGuideMode.Corta => 1,
            AimGuideMode.UnRebote => Math.Min(2, preview.Points.Count - 1),
            _ => preview.Points.Count - 1
        };

        float scrollPhase = _reducedMotion ? 0f : (_pulseTime * 38f * _scale) % (18f * _scale);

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
            float step = 18f * _scale;
            GodotVec2 dir = delta.Normalized();
            float startDist = (28f * _scale) + scrollPhase;
            for (float d = startDist; d < len - (6f * _scale); d += step)
            {
                GodotVec2 pt = a + (dir * d);
                float t = 1f - Math.Clamp((d / Math.Max(1f, len)) * 0.25f, 0f, 0.25f);
                if (!highContrast && _visuals.GlowHaloTexture != null)
                {
                    DrawGlow(pt, Math.Max(6f, 8.5f * _scale), new Color(col, 0.36f * t));
                }
                DrawCircle(pt, Math.Max(2.2f, 3.1f * _scale), new Color(col, 0.88f * t));
                DrawCircle(pt + new GodotVec2(-0.6f, -0.6f), Math.Max(0.9f, 1.2f * _scale),
                    new Color(Colors.White, 0.65f * t));
            }
        }

        // Ghost landing bubble reticle
        bool showGhost = _aimGuide == AimGuideMode.Completa ||
                         (_aimGuide == AimGuideMode.UnRebote && preview.BounceCount <= 1);
        if (showGhost && preview.LandingCenter.HasValue)
        {
            GodotVec2 lc = ToScreen(preview.LandingCenter.Value);
            float r = (float)HexGrid.BubbleRadius * _scale;
            Color gc = preview.BounceCount >= 1 ? _palette.GuideBounce : _palette.GuideDirect;
            float pulse = _reducedMotion ? 1f : (0.94f + (0.06f * MathF.Sin(_pulseTime * 7f)));
            if (!highContrast && _visuals.GlowHaloTexture != null)
            {
                DrawGlow(lc, r * 1.15f, new Color(gc, 0.26f));
            }
            DrawArc(lc, r * 0.90f * pulse, 0f, MathF.Tau, 28, new Color(gc, 0.85f), 2.4f);
            DrawArc(lc, r * 0.62f, 0f, MathF.Tau, 20, new Color(Colors.White, 0.40f), 1.2f);
            DrawCircle(lc, r * 0.24f, new Color(gc, 0.42f));
        }
    }

    private void DrawCannon(BubbleShotSnapshot snap, float radius)
    {
        bool highContrast = _palette.Id == BubblePaletteId.AltoContraste;
        GodotVec2 cpos = ToScreen(snap.CannonPosition);
        float rad = (float)(snap.AimAngleDegrees * Math.PI / 180.0);
        var forward = new GodotVec2(MathF.Sin(rad), -MathF.Cos(rad));
        var right = new GodotVec2(-forward.Y, forward.X);

        // Degree ticks along upper turret arc
        float tickInner = radius * 1.38f;
        float tickOuter = radius * 1.54f;
        for (int deg = -75; deg <= 75; deg += 15)
        {
            float ar = deg * MathF.PI / 180f;
            var d = new GodotVec2(MathF.Sin(ar), -MathF.Cos(ar));
            Color tickCol = (deg % 30 == 0) ? _palette.Accent : new Color(_palette.Border, 0.7f);
            DrawLine(cpos + (d * tickInner), cpos + (d * tickOuter), tickCol, deg % 30 == 0 ? 2f : 1.2f);
        }

        // Base shadow
        if (!highContrast)
        {
            DrawCircle(cpos + new GodotVec2(0f, 5f * _scale), radius * 1.35f, new Color(0f, 0f, 0f, 0.42f));
        }

        // Beveled 2.5D cannon barrel with inner energy channel & muzzle cap
        float barrelLen = 52f * _scale;
        float halfW = 15f * _scale;
        GodotVec2[] barrel =
        {
            cpos - (right * halfW),
            cpos + (right * halfW),
            cpos + (forward * barrelLen) + (right * (halfW * 0.74f)),
            cpos + (forward * barrelLen) - (right * (halfW * 0.74f))
        };
        DrawPolygon(barrel, new[] { _palette.Surface, _palette.SurfaceAlt, _palette.Accent.Darkened(0.15f), _palette.Accent.Lightened(0.12f) });

        // Inner lit energy core stripe along barrel
        float coreW = 4.2f * _scale;
        GodotVec2[] core =
        {
            cpos + (forward * (12f * _scale)) - (right * coreW),
            cpos + (forward * (12f * _scale)) + (right * coreW),
            cpos + (forward * (barrelLen - (4f * _scale))) + (right * (coreW * 0.75f)),
            cpos + (forward * (barrelLen - (4f * _scale))) - (right * (coreW * 0.75f))
        };
        DrawPolygon(core, new[] { _palette.AccentAlt, _palette.AccentAlt, Colors.White, Colors.White });
        DrawPolyline(new[] { barrel[0], barrel[1], barrel[2], barrel[3], barrel[0] },
            highContrast ? _palette.Text : _palette.Text.Darkened(0.12f), 2f);

        // Glowing muzzle flange
        GodotVec2 muzzleCenter = cpos + (forward * barrelLen);
        DrawLine(muzzleCenter - (right * (halfW * 0.88f)), muzzleCenter + (right * (halfW * 0.88f)),
            _palette.AccentAlt, Math.Max(3f, 5f * _scale));
        if (!highContrast && _visuals.GlowHaloTexture != null)
        {
            DrawGlow(muzzleCenter, 16f * _scale, new Color(_palette.Accent, 0.42f));
        }

        // Layered turret housing ring
        DrawCircle(cpos, radius * 1.28f, _palette.Surface);
        DrawArc(cpos, radius * 1.28f, 0f, MathF.Tau, 32, _palette.BoardWall, 3f);
        if (!highContrast)
        {
            DrawArc(cpos, radius * 1.15f, 0f, MathF.Tau, 28, new Color(Colors.White, 0.16f), 1.5f);
        }
        DrawCircle(cpos, radius * 1.04f, _palette.Bg);

        // Current loaded bubble
        DrawBubble(cpos, radius * 0.90f, snap.CurrentBubble, 1.0f);

        // Recessed NextBubble pod to the left of cannon
        GodotVec2 nextPos = ToScreen(new Vec2(HexGrid.CannonPosition.X - 108.0, HexGrid.CannonPosition.Y + 6.0));
        if (!highContrast)
        {
            DrawCircle(nextPos + new GodotVec2(0f, 3f * _scale), radius * 0.92f, new Color(0f, 0f, 0f, 0.35f));
        }
        DrawCircle(nextPos, radius * 0.90f, _palette.Surface);
        DrawArc(nextPos, radius * 0.90f, 0f, MathF.Tau, 24, _palette.Border, 2.2f);
        DrawBubble(nextPos, radius * 0.68f, snap.NextBubble, 1.0f);

        Font font = ThemeDB.FallbackFont;
        int fs = Math.Max(10, (int)Math.Round(12f * _scale));
        DrawString(font, nextPos + new GodotVec2(-18f * _scale, -radius * 1.10f), "SIG",
            HorizontalAlignment.Left, -1, fs, _palette.TextMuted);
    }

    private void DrawBubble(GodotVec2 center, float radius, BubbleCell cell, float alpha)
    {
        bool highContrast = _palette.Id == BubblePaletteId.AltoContraste;
        float r = radius * 0.95f;
        var destRect = new Rect2(center.X - r, center.Y - r, r * 2f, r * 2f);

        Color baseColor = cell.Kind switch
        {
            BubbleKind.Stone => _palette.BubbleStone,
            BubbleKind.Bomb => new Color("#1c2029"),
            BubbleKind.Rainbow => Color.FromHsv((_reducedMotion ? 0.14f : (_pulseTime * 0.45f) % 1.0f), 0.78f, 0.98f),
            BubbleKind.LaserRow => new Color("#0284c7"),
            BubbleKind.ColorEraser => new Color("#e2e8f0"),
            _ => _palette.GetBubbleColor(cell.Color)
        };

        // 2.5D translucent glossy sphere shading via cached procedural ImageTexture
        if (!highContrast && _visuals.BubbleSphereTexture != null)
        {
            DrawTextureRect(_visuals.BubbleSphereTexture, destRect, tile: false, new Color(baseColor, alpha));
        }
        else
        {
            DrawCircle(center, r, new Color(baseColor, alpha));
        }

        // Special animated cores
        if (cell.Kind == BubbleKind.Bomb)
        {
            float pulse = _reducedMotion ? 1.0f : (0.86f + (0.22f * MathF.Sin(_pulseTime * 11f)));
            if (!highContrast && _visuals.GlowHaloTexture != null)
            {
                DrawGlow(center, r * 1.45f * pulse, new Color("#ff5a1f", 0.55f * alpha));
            }
            DrawCircle(center, r * 0.56f * pulse, new Color("#ea580c", 0.88f * alpha));
            DrawCircle(center, r * 0.34f * pulse, new Color("#fef08a", 0.95f * alpha));
            // Fuse spark tip at top-right
            GodotVec2 sparkPos = center + new GodotVec2(r * 0.48f, -r * 0.58f);
            DrawCircle(sparkPos, Math.Max(2f, r * 0.16f * pulse), new Color("#fef08a", alpha));
        }
        else if (cell.Kind == BubbleKind.Rainbow)
        {
            float spin = _reducedMotion ? 0f : _pulseTime * 2.6f;
            if (!highContrast && _visuals.GlowHaloTexture != null)
            {
                DrawGlow(center, r * 1.42f, new Color(Colors.White, 0.35f * alpha));
            }
            for (int i = 0; i < 6; i++)
            {
                float a0 = spin + (i * MathF.Tau / 6f);
                float a1 = a0 + (MathF.Tau / 7.5f);
                Color arcCol = Color.FromHsv((i / 6f), 0.90f, 1f, 0.92f * alpha);
                DrawArc(center, r * 0.72f, a0, a1, 8, arcCol, Math.Max(2f, r * 0.17f));
            }
        }
        else if (cell.Kind == BubbleKind.LaserRow)
        {
            float pulse = _reducedMotion ? 1f : (0.88f + (0.18f * MathF.Sin(_pulseTime * 10f)));
            DrawLine(center + new GodotVec2(-r * 0.80f, 0f), center + new GodotVec2(r * 0.80f, 0f),
                new Color(_palette.AccentAlt, 0.92f * alpha), Math.Max(3f, r * 0.24f * pulse));
        }
        else if (cell.Kind == BubbleKind.ColorEraser)
        {
            float spin = _reducedMotion ? 0f : -_pulseTime * 2.2f;
            DrawArc(center, r * 0.58f, spin, spin + MathF.PI, 12, new Color(_palette.Accent, alpha), Math.Max(2f, r * 0.14f));
            DrawArc(center, r * 0.58f, spin + MathF.PI, spin + MathF.Tau, 12, new Color(_palette.BubbleRuby, alpha), Math.Max(2f, r * 0.14f));
        }

        // Glass specular highlight + inner refraction crescent
        if (cell.Kind != BubbleKind.Stone)
        {
            if (!highContrast && _visuals.BubbleSpecTexture != null)
            {
                DrawTextureRect(_visuals.BubbleSpecTexture, destRect, tile: false, new Color(1f, 1f, 1f, alpha * 0.95f));
            }
            else
            {
                DrawCircle(center + new GodotVec2(-radius * 0.28f, -radius * 0.28f), radius * 0.24f,
                    new Color(Colors.White, 0.36f * alpha));
            }
        }
        else
        {
            // Chiseled stone cross bevel
            DrawLine(center + new GodotVec2(-r * 0.55f, -r * 0.55f), center + new GodotVec2(r * 0.55f, -r * 0.55f),
                new Color(1f, 1f, 1f, 0.28f * alpha), Math.Max(1.5f, r * 0.10f));
            DrawLine(center + new GodotVec2(-r * 0.55f, r * 0.55f), center + new GodotVec2(r * 0.55f, r * 0.55f),
                new Color(0f, 0f, 0f, 0.38f * alpha), Math.Max(1.5f, r * 0.10f));
        }

        Color rimColor = cell.Kind switch
        {
            BubbleKind.Bomb => _palette.BubbleAmber,
            BubbleKind.Rainbow => Colors.White,
            BubbleKind.LaserRow => _palette.AccentAlt,
            BubbleKind.ColorEraser => _palette.Accent,
            BubbleKind.Stone => new Color("#cbd5e1"),
            _ => highContrast ? Colors.White : baseColor.Darkened(0.48f)
        };
        DrawArc(center, r * 0.98f, 0f, MathF.Tau, 28, new Color(rimColor, alpha),
            highContrast ? 3.0f : (cell.Kind == BubbleKind.Bomb || cell.Kind == BubbleKind.Rainbow ? 2.4f : 1.7f));

        Font font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(12, (int)Math.Round(radius * 0.92f));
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
            GodotVec2 gPos = center + new GodotVec2(-gSize.X * 0.5f, gSize.Y * 0.30f);
            if (!highContrast && glyphColor == Colors.White)
            {
                DrawString(font, gPos + new GodotVec2(1f, 1.2f), glyph,
                    HorizontalAlignment.Left, -1, fontSize, new Color(0f, 0f, 0f, 0.55f * alpha));
            }
            DrawString(font, gPos, glyph, HorizontalAlignment.Left, -1, fontSize, new Color(glyphColor, alpha));
        }
    }

    private void DrawGlow(GodotVec2 center, float radius, Color color)
    {
        if (_visuals.GlowHaloTexture == null)
        {
            return;
        }
        var rect = new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        DrawTextureRect(_visuals.GlowHaloTexture, rect, tile: false, color);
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
