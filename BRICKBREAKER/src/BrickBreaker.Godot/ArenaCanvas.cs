using System;
using BrickBreaker.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace BrickBreaker.GodotUi;

/// <summary>
/// Lienzo vectorial accesible de BrickBreaker: forma + color en cada tipo de ladrillo,
/// grietas en Armored, remaches en Indestructible, llama en Explosive, estrella en PowerBrick,
/// aura incandescente en Fireball, cañones láser, cápsulas etiquetadas y HUD en arena.
/// </summary>
public partial class ArenaCanvas : Control
{
    private BrickBreakerSnapshot? _snapshot;
    private ArenaPalette _palette = GameTheme.NeonArcade;
    private float _animTime;
    private Rect2 _arenaRect;
    private float _scale = 1.0f;

    public bool ReducedMotion { get; set; }
    public bool UseMousePaddle { get; set; }

    public event Action<double>? MousePaddleMoved;
    public event Action<bool>? MouseFireChanged;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public void UpdateSnapshot(BrickBreakerSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public void ApplyPalette(ArenaPalette palette)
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

    public override void _GuiInput(InputEvent @event)
    {
        if (!UseMousePaddle || _scale <= 0f)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            double logicalX = (motion.Position.X - _arenaRect.Position.X) / _scale;
            MousePaddleMoved?.Invoke(logicalX);
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            MouseFireChanged?.Invoke(mb.Pressed);
        }
    }

    public override void _Draw()
    {
        var size = Size;
        DrawRect(new Rect2(GodotVec2.Zero, size), _palette.Background, filled: true);

        const float pad = 18f;
        float availW = Math.Max(200f, size.X - pad * 2f);
        float availH = Math.Max(180f, size.Y - pad * 2f);
        double logicalW = _snapshot?.ArenaWidth ?? BrickBreakerSession.ArenaWidth;
        double logicalH = _snapshot?.ArenaHeight ?? BrickBreakerSession.ArenaHeight;

        _scale = Math.Min(availW / (float)logicalW, availH / (float)logicalH);
        float arenaW = (float)logicalW * _scale;
        float arenaH = (float)logicalH * _scale;

        float shakeX = 0f;
        float shakeY = 0f;
        if (_snapshot != null && !ReducedMotion && _snapshot.ScreenShake > 0.1)
        {
            float amp = (float)_snapshot.ScreenShake * _scale * 0.65f;
            shakeX = Mathf.Sin(_animTime * 90f) * amp;
            shakeY = Mathf.Cos(_animTime * 112f) * amp;
        }

        _arenaRect = new Rect2(
            (size.X - arenaW) * 0.5f + shakeX,
            (size.Y - arenaH) * 0.5f + shakeY,
            arenaW,
            arenaH);

        DrawRect(_arenaRect, _palette.ArenaBackground, filled: true);
        DrawGrid();
        DrawRect(_arenaRect, _palette.Border, filled: false, width: Math.Max(2f, 2.5f * _scale));

        if (_snapshot == null)
        {
            return;
        }

        DrawBricks(_snapshot);
        DrawParticles(_snapshot);
        DrawLasers(_snapshot);
        DrawCapsules(_snapshot);
        DrawPaddle(_snapshot);
        DrawBalls(_snapshot);
        DrawActivePowersOverlay(_snapshot);
        DrawBannerIfNeeded(_snapshot);
    }

    private void DrawGrid()
    {
        float step = 50f * _scale;
        for (float x = _arenaRect.Position.X + step; x < _arenaRect.End.X; x += step)
        {
            DrawLine(
                new GodotVec2(x, _arenaRect.Position.Y),
                new GodotVec2(x, _arenaRect.End.Y),
                _palette.GridLine,
                1f);
        }
        for (float y = _arenaRect.Position.Y + step; y < _arenaRect.End.Y; y += step)
        {
            DrawLine(
                new GodotVec2(_arenaRect.Position.X, y),
                new GodotVec2(_arenaRect.End.X, y),
                _palette.GridLine,
                1f);
        }
    }

    private void DrawBricks(BrickBreakerSnapshot snap)
    {
        var font = ThemeDB.FallbackFont;
        foreach (var b in snap.Bricks)
        {
            var rect = ToScreenRect(b.X, b.Y, b.Width, b.Height);
            Color baseColor = b.Kind switch
            {
                BrickKind.Armored => _palette.ArmoredFill,
                BrickKind.Indestructible => _palette.IndestructibleFill,
                BrickKind.Explosive => _palette.ExplosiveFill,
                BrickKind.PowerBrick => _palette.PowerBrickFill,
                _ => GameTheme.GetRowColor(_palette, b.Row)
            };

            if (b.HitFlash > 0.0)
            {
                baseColor = baseColor.Lerp(Colors.White, (float)Math.Clamp(b.HitFlash * 3.5, 0.0, 0.8));
            }

            DrawRect(rect, baseColor, filled: true);

            // Brillo superior sutil
            var hiRect = new Rect2(rect.Position.X + 2f * _scale, rect.Position.Y + 2f * _scale,
                rect.Size.X - 4f * _scale, Math.Max(2f, rect.Size.Y * 0.22f));
            DrawRect(hiRect, new Color(1f, 1f, 1f, 0.22f), filled: true);

            Color borderColor = b.Kind switch
            {
                BrickKind.Armored => _palette.ArmoredBorder,
                BrickKind.Indestructible => _palette.IndestructibleRivet,
                BrickKind.Explosive => _palette.ExplosiveIcon,
                BrickKind.PowerBrick => _palette.PowerBrickStar,
                _ => baseColor.Lightened(0.32f)
            };
            float borderW = b.Kind is BrickKind.Armored or BrickKind.Indestructible
                ? Math.Max(1.6f, 2.2f * _scale)
                : Math.Max(1f, 1.3f * _scale);
            DrawRect(rect, borderColor, filled: false, width: borderW);

            var center = rect.GetCenter();
            switch (b.Kind)
            {
                case BrickKind.Armored:
                    DrawArmoredDetails(rect, b.Hp, b.MaxHp);
                    break;
                case BrickKind.Indestructible:
                    DrawIndestructibleDetails(rect);
                    break;
                case BrickKind.Explosive:
                    DrawExplosiveDetails(center, rect.Size.Y);
                    break;
                case BrickKind.PowerBrick:
                    DrawPowerBrickStar(center, rect.Size.Y * 0.36f, font);
                    break;
            }
        }
    }

    private void DrawArmoredDetails(Rect2 rect, int hp, int maxHp)
    {
        // Grietas progresivas según daño recibido
        int damage = Math.Max(0, maxHp - hp);
        var crackColor = new Color(0.05f, 0.05f, 0.08f, 0.85f);
        float w = Math.Max(1.2f, 1.8f * _scale);

        if (damage >= 1)
        {
            var p0 = new GodotVec2(rect.Position.X + rect.Size.X * 0.32f, rect.Position.Y);
            var p1 = new GodotVec2(rect.Position.X + rect.Size.X * 0.42f, rect.Position.Y + rect.Size.Y * 0.50f);
            var p2 = new GodotVec2(rect.Position.X + rect.Size.X * 0.35f, rect.End.Y);
            DrawLine(p0, p1, crackColor, w);
            DrawLine(p1, p2, crackColor, w);
        }
        if (damage >= 2)
        {
            var q0 = new GodotVec2(rect.Position.X + rect.Size.X * 0.68f, rect.Position.Y);
            var q1 = new GodotVec2(rect.Position.X + rect.Size.X * 0.58f, rect.Position.Y + rect.Size.Y * 0.58f);
            var q2 = new GodotVec2(rect.Position.X + rect.Size.X * 0.72f, rect.End.Y);
            DrawLine(q0, q1, crackColor, w);
            DrawLine(q1, q2, crackColor, w);
        }

        // Indicadores numéricos / pips de HP para accesibilidad
        float pipR = Math.Max(1.5f, 2.2f * _scale);
        float gap = pipR * 3.0f;
        float startX = rect.GetCenter().X - (maxHp - 1) * gap * 0.5f;
        float y = rect.End.Y - pipR * 2.2f;
        for (int i = 0; i < maxHp; i++)
        {
            var c = i < hp ? _palette.TextPrimary : new Color(0f, 0f, 0f, 0.35f);
            DrawCircle(new GodotVec2(startX + i * gap, y), pipR, c);
        }
    }

    private void DrawIndestructibleDetails(Rect2 rect)
    {
        float inset = Math.Max(3f, 5f * _scale);
        float r = Math.Max(1.5f, 2.2f * _scale);
        var c = _palette.IndestructibleRivet;

        // Remaches en las 4 esquinas
        DrawCircle(new GodotVec2(rect.Position.X + inset, rect.Position.Y + inset), r, c);
        DrawCircle(new GodotVec2(rect.End.X - inset, rect.Position.Y + inset), r, c);
        DrawCircle(new GodotVec2(rect.Position.X + inset, rect.End.Y - inset), r, c);
        DrawCircle(new GodotVec2(rect.End.X - inset, rect.End.Y - inset), r, c);

        // Barra diagonal interior
        var lineC = new Color(c.R, c.G, c.B, 0.32f);
        DrawLine(
            new GodotVec2(rect.Position.X + inset, rect.End.Y - inset),
            new GodotVec2(rect.End.X - inset, rect.Position.Y + inset),
            lineC,
            Math.Max(1f, 1.5f * _scale));
    }

    private void DrawExplosiveDetails(GodotVec2 center, float brickH)
    {
        float pulse = ReducedMotion ? 1.0f : (0.92f + 0.14f * Mathf.Sin(_animTime * 8f));
        float r = brickH * 0.34f * pulse;
        var diamond = new[]
        {
            center + new GodotVec2(0, -r),
            center + new GodotVec2(r * 1.15f, 0),
            center + new GodotVec2(0, r),
            center + new GodotVec2(-r * 1.15f, 0)
        };
        DrawColoredPolygon(diamond, _palette.ExplosiveIcon);
        DrawCircle(center, r * 0.36f, _palette.ExplosiveFill);
    }

    private void DrawPowerBrickStar(GodotVec2 center, float r, Font? font)
    {
        float rot = ReducedMotion ? 0f : _animTime * 2.2f;
        var pts = new GodotVec2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = rot + i * Mathf.Pi / 4f;
            float rad = i % 2 == 0 ? r : r * 0.42f;
            pts[i] = center + new GodotVec2(Mathf.Cos(a) * rad, Mathf.Sin(a) * rad);
        }
        DrawColoredPolygon(pts, _palette.PowerBrickStar);
        _ = font;
    }

    private void DrawPaddle(BrickBreakerSnapshot snap)
    {
        double left = snap.PaddleCenterX - snap.PaddleWidth * 0.5;
        var rect = ToScreenRect(left, snap.PaddleY, snap.PaddleWidth, snap.PaddleHeight);
        Color edgeColor = snap.CatchRemaining > 0.0
            ? _palette.PaddleCatch
            : snap.LaserRemaining > 0.0
                ? _palette.PaddleLaser
                : _palette.PaddleEdge;

        DrawRect(rect, edgeColor, filled: true);
        var core = rect.Grow(-Math.Max(2f, 3f * _scale));
        DrawRect(core, _palette.PaddleBody, filled: true);

        // Guía sutil central
        float midX = rect.GetCenter().X;
        DrawLine(
            new GodotVec2(midX, rect.Position.Y),
            new GodotVec2(midX, rect.End.Y),
            edgeColor,
            Math.Max(1.5f, 2f * _scale));

        // Cañones láser duales
        if (snap.LaserRemaining > 0.0)
        {
            float cannonW = Math.Max(4f, 6f * _scale);
            float cannonH = Math.Max(7f, 10f * _scale);
            float offset = (float)Math.Max(22.0, snap.PaddleWidth * 0.5 - 16.0) * _scale;
            var leftCannon = new Rect2(midX - offset - cannonW * 0.5f, rect.Position.Y - cannonH, cannonW, cannonH);
            var rightCannon = new Rect2(midX + offset - cannonW * 0.5f, rect.Position.Y - cannonH, cannonW, cannonH);
            DrawRect(leftCannon, _palette.PaddleLaser, filled: true);
            DrawRect(rightCannon, _palette.PaddleLaser, filled: true);
        }
    }

    private void DrawBalls(BrickBreakerSnapshot snap)
    {
        bool fireball = snap.FireballRemaining > 0.0;
        foreach (var ball in snap.Balls)
        {
            // Rastro
            if (!ReducedMotion && ball.Trail.Count > 1)
            {
                for (int i = 0; i < ball.Trail.Count; i++)
                {
                    float alpha = ((float)(i + 1) / ball.Trail.Count) * (fireball ? 0.55f : 0.30f);
                    float r = (float)ball.Radius * _scale * (0.4f + 0.55f * (i + 1) / ball.Trail.Count);
                    var trailColor = fireball ? _palette.FireballOuter : _palette.BallGlow;
                    DrawCircle(ToScreen(ball.Trail[i]),
                        r, new Color(trailColor.R, trailColor.G, trailColor.B, alpha));
                }
            }

            var pos = ToScreen(ball.Position);
            float radius = (float)ball.Radius * _scale;
            if (fireball)
            {
                float pulse = ReducedMotion ? 1.0f : (1.0f + 0.16f * Mathf.Sin(_animTime * 18f));
                DrawCircle(pos, radius * 1.9f * pulse, new Color(_palette.FireballOuter.R, _palette.FireballOuter.G, _palette.FireballOuter.B, 0.32f));
                DrawCircle(pos, radius * 1.35f, _palette.FireballOuter);
                DrawCircle(pos, radius * 0.85f, _palette.FireballCore);
            }
            else
            {
                DrawCircle(pos, radius * 1.45f, new Color(_palette.BallGlow.R, _palette.BallGlow.G, _palette.BallGlow.B, 0.25f));
                DrawCircle(pos, radius, _palette.BallCore);
            }
        }
    }

    private void DrawCapsules(BrickBreakerSnapshot snap)
    {
        var font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(10, (int)(13 * _scale));

        foreach (var cap in snap.Capsules)
        {
            var center = ToScreen(cap.Position);
            float rx = (float)cap.Radius * 1.35f * _scale;
            float ry = (float)cap.Radius * 0.85f * _scale;
            var rect = new Rect2(center.X - rx, center.Y - ry, rx * 2f, ry * 2f);

            Color fill = GetCapsuleColor(cap.Kind);
            DrawRect(rect, fill, filled: true);
            DrawRect(rect, Colors.White, filled: false, width: Math.Max(1.2f, 1.8f * _scale));

            string code = cap.Kind.ShortCode();
            var strSize = font.GetStringSize(code, HorizontalAlignment.Center, -1, fontSize);
            DrawString(font, new GodotVec2(center.X - strSize.X * 0.5f, center.Y + strSize.Y * 0.30f),
                code, HorizontalAlignment.Left, -1, fontSize, Colors.Black);
        }
    }

    private void DrawLasers(BrickBreakerSnapshot snap)
    {
        float w = Math.Max(3f, 4f * _scale);
        float h = Math.Max(12f, 18f * _scale);
        foreach (var l in snap.Lasers)
        {
            var p = ToScreen(l.Position);
            DrawRect(new Rect2(p.X - w * 0.5f, p.Y - h * 0.5f, w, h), _palette.LaserColor, filled: true);
        }
    }

    private void DrawParticles(BrickBreakerSnapshot snap)
    {
        if (ReducedMotion)
        {
            return;
        }
        foreach (var p in snap.Particles)
        {
            var baseC = p.IsFire ? _palette.FireballOuter : GameTheme.GetRowColor(_palette, p.RowColorIndex);
            var c = new Color(baseC.R, baseC.G, baseC.B, (float)p.NormalizedLife);
            float s = Math.Max(1.5f, (float)p.Size * _scale * (float)p.NormalizedLife);
            DrawCircle(ToScreen(p.Position), s, c);
        }
    }

    private void DrawActivePowersOverlay(BrickBreakerSnapshot snap)
    {
        var font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(11, (int)(13 * _scale));
        float x = _arenaRect.Position.X + 12f * _scale;
        float y = _arenaRect.Position.Y + 26f * _scale;

        DrawString(font, new GodotVec2(x, y),
            $"N{snap.LevelNumber:00}/{snap.TotalLevels} · {snap.LevelName}",
            HorizontalAlignment.Left, -1, fontSize, _palette.TextPrimary);

        string comboText = snap.ComboMultiplier > 1 ? $"COMBO x{snap.ComboMultiplier} ({snap.ComboCount})" : $"RESTAN: {snap.DestructibleRemaining}";
        var comboSize = font.GetStringSize(comboText, HorizontalAlignment.Right, -1, fontSize);
        DrawString(font, new GodotVec2(_arenaRect.End.X - 12f * _scale - comboSize.X, y),
            comboText, HorizontalAlignment.Left, -1, fontSize,
            snap.ComboMultiplier > 1 ? _palette.Selected : _palette.TextMuted);

        // Chips de poderes activos en la esquina superior central
        float chipX = _arenaRect.Position.X + 12f * _scale;
        float chipY = _arenaRect.Position.Y + 50f * _scale;
        void DrawChip(CapsuleKind kind, double remaining)
        {
            if (remaining <= 0.0) return;
            string label = $"{kind.ShortCode()} {remaining:0.0}s";
            var sz = font.GetStringSize(label, HorizontalAlignment.Left, -1, Math.Max(10, (int)(11 * _scale)));
            var chipRect = new Rect2(chipX, chipY - 13f * _scale, sz.X + 12f * _scale, 18f * _scale);
            var col = GetCapsuleColor(kind);
            DrawRect(chipRect, col, filled: true);
            DrawString(font, new GodotVec2(chipX + 6f * _scale, chipY),
                label, HorizontalAlignment.Left, -1, Math.Max(10, (int)(11 * _scale)), Colors.Black);
            chipX += chipRect.Size.X + 6f * _scale;
        }

        DrawChip(CapsuleKind.Laser, snap.LaserRemaining);
        DrawChip(CapsuleKind.Catch, snap.CatchRemaining);
        DrawChip(CapsuleKind.Expand, snap.ExpandRemaining);
        DrawChip(CapsuleKind.Slow, snap.SlowRemaining);
        DrawChip(CapsuleKind.Fireball, snap.FireballRemaining);
    }

    private void DrawBannerIfNeeded(BrickBreakerSnapshot snap)
    {
        var font = ThemeDB.FallbackFont;
        string? message = null;
        Color color = _palette.Selected;

        if (snap.Paused)
        {
            message = "PAUSA — Esc / P para continuar";
            color = _palette.Warning;
        }
        else if (snap.Phase == SessionPhase.LevelCleared)
        {
            message = $"¡NIVEL {snap.LevelNumber} COMPLETADO!";
            color = _palette.Accent;
        }
        else if (snap.Balls.Count > 0 && snap.Balls[0].StuckToPaddle && snap.Phase == SessionPhase.Playing)
        {
            message = UseMousePaddle ? "Clic izquierdo / Espacio para lanzar" : "Espacio para lanzar la bola";
            color = _palette.TextPrimary;
        }

        if (message == null)
        {
            return;
        }

        int fontSize = Math.Max(14, (int)(22 * _scale));
        var sz = font.GetStringSize(message, HorizontalAlignment.Center, -1, fontSize);
        var center = new GodotVec2(_arenaRect.GetCenter().X, _arenaRect.Position.Y + _arenaRect.Size.Y * 0.62f);
        var bg = new Rect2(center.X - sz.X * 0.5f - 14f, center.Y - sz.Y * 0.75f - 6f, sz.X + 28f, sz.Y + 14f);
        DrawRect(bg, new Color(0f, 0f, 0f, 0.68f), filled: true);
        DrawRect(bg, color, filled: false, width: 1.5f);
        DrawString(font, new GodotVec2(center.X - sz.X * 0.5f, center.Y + sz.Y * 0.25f - 2f),
            message, HorizontalAlignment.Left, -1, fontSize, color);
    }

    private Color GetCapsuleColor(CapsuleKind kind) => kind switch
    {
        CapsuleKind.Multiball => new Color("#38BDF8"),
        CapsuleKind.Laser => new Color("#FB7185"),
        CapsuleKind.Catch => new Color("#4ADE80"),
        CapsuleKind.Expand => new Color("#FACC15"),
        CapsuleKind.Slow => new Color("#A78BFA"),
        CapsuleKind.Fireball => new Color("#FB923C"),
        CapsuleKind.ExtraLife => new Color("#2DD4BF"),
        _ => _palette.Accent
    };

    private GodotVec2 ToScreen(Vec2 pos) =>
        new(_arenaRect.Position.X + (float)pos.X * _scale, _arenaRect.Position.Y + (float)pos.Y * _scale);

    private Rect2 ToScreenRect(double x, double y, double w, double h) =>
        new(
            _arenaRect.Position.X + (float)x * _scale,
            _arenaRect.Position.Y + (float)y * _scale,
            (float)w * _scale,
            (float)h * _scale);
}
