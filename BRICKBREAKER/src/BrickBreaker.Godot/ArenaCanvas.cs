using System;
using BrickBreaker.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace BrickBreaker.GodotUi;

/// <summary>
/// Lienzo 2.5D procedural accesible de BrickBreaker:
/// - Fondo industrial/neón cacheado en ImageTexture (minimalista en Alto Contraste).
/// - Ladrillos biselados metálicos/cristal con sombra, arista especular, grietas progresivas
///   y núcleo JEFE con aura pulsante dorado/carmesí y barra de HP integrada.
/// - Paleta iluminada con topes metálicos, bola luminosa con estela tipo cometa,
///   cápsulas brillantes con sombra y chispas de fractura.
/// </summary>
public partial class ArenaCanvas : Control
{
    private BrickBreakerSnapshot? _snapshot;
    private ArenaPalette _palette = GameTheme.NeonArcade;
    private readonly BrickVisuals _visuals = new();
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

    public override void _ExitTree()
    {
        _visuals.Dispose();
    }

    public void UpdateSnapshot(BrickBreakerSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public void ApplyPalette(ArenaPalette palette)
    {
        _palette = palette;
        _visuals.EnsureForPalette(palette);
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
        _visuals.EnsureForPalette(_palette);
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;

        var size = Size;
        if (!highContrast && _visuals.BackdropTexture != null)
        {
            DrawTextureRect(_visuals.BackdropTexture, new Rect2(GodotVec2.Zero, size), tile: false);
        }
        else
        {
            DrawRect(new Rect2(GodotVec2.Zero, size), _palette.Background, filled: true);
        }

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

        // Outer beveled industrial shadow
        if (!highContrast)
        {
            var outerShadow = _arenaRect.Grow(8f);
            outerShadow.Position += new GodotVec2(0f, 4f);
            DrawRect(outerShadow, new Color(0f, 0f, 0f, 0.50f), filled: true);
        }

        if (!highContrast && _visuals.ArenaBackdropTexture != null)
        {
            DrawTextureRect(_visuals.ArenaBackdropTexture, _arenaRect, tile: false);
        }
        else
        {
            DrawRect(_arenaRect, _palette.ArenaBackground, filled: true);
        }

        DrawGrid();

        // Crisp 2.5D perimeter rail
        DrawRect(_arenaRect, _palette.Border, filled: false, width: Math.Max(2f, 3.0f * _scale));
        if (!highContrast)
        {
            DrawRect(_arenaRect.Grow(-2f), new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.22f),
                filled: false, width: 1.2f);
        }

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
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        var font = ThemeDB.FallbackFont;
        float shadowOff = Math.Max(2f, 3.2f * _scale);
        float bevel = Math.Max(2f, 3.5f * _scale);

        foreach (var b in snap.Bricks)
        {
            var rect = ToScreenRect(b.X, b.Y, b.Width, b.Height);
            Color baseColor = b.IsBoss
                ? new Color("#991B1B")
                : b.Kind switch
                {
                    BrickKind.Armored => _palette.ArmoredFill,
                    BrickKind.Indestructible => _palette.IndestructibleFill,
                    BrickKind.Explosive => _palette.ExplosiveFill,
                    BrickKind.PowerBrick => _palette.PowerBrickFill,
                    _ => GameTheme.GetRowColor(_palette, b.Row)
                };

            if (b.HitFlash > 0.0)
            {
                baseColor = baseColor.Lerp(Colors.White, (float)Math.Clamp(b.HitFlash * 3.5, 0.0, 0.85));
            }

            // Pulsing golden/crimson aura behind Boss bricks
            if (b.IsBoss)
            {
                float pulse = ReducedMotion ? 1.0f : (0.85f + 0.25f * Mathf.Sin(_animTime * 6.5f));
                if (!highContrast)
                {
                    var auraRect = rect.Grow(Math.Max(5f, 8f * _scale * pulse));
                    DrawRect(auraRect, new Color(0.98f, 0.72f, 0.14f, 0.24f * pulse), filled: true);
                    DrawGlow(rect.GetCenter(), Math.Max(rect.Size.X, rect.Size.Y) * 0.92f * pulse,
                        new Color(1.0f, 0.42f, 0.12f, 0.36f * pulse));
                }
            }

            // 2.5D drop shadow
            if (!highContrast)
            {
                var shadowRect = new Rect2(rect.Position.X + shadowOff, rect.Position.Y + shadowOff, rect.Size.X, rect.Size.Y);
                DrawRect(shadowRect, new Color(0f, 0f, 0f, 0.42f), filled: true);
            }

            // Recessed lower body base
            DrawRect(rect, baseColor.Darkened(0.28f), filled: true);

            // Top lit bevel ridge
            var topBevel = new[]
            {
                rect.Position,
                new GodotVec2(rect.End.X, rect.Position.Y),
                new GodotVec2(rect.End.X - bevel, rect.Position.Y + bevel),
                new GodotVec2(rect.Position.X + bevel, rect.Position.Y + bevel)
            };
            DrawColoredPolygon(topBevel, baseColor.Lightened(0.36f));

            // Left lit bevel
            var leftBevel = new[]
            {
                rect.Position,
                new GodotVec2(rect.Position.X + bevel, rect.Position.Y + bevel),
                new GodotVec2(rect.Position.X + bevel, rect.End.Y - bevel),
                new GodotVec2(rect.Position.X, rect.End.Y)
            };
            DrawColoredPolygon(leftBevel, baseColor.Lightened(0.18f));

            // Inner metallic/crystal face
            var inner = new Rect2(
                rect.Position.X + bevel,
                rect.Position.Y + bevel,
                Math.Max(2f, rect.Size.X - bevel * 2f),
                Math.Max(2f, rect.Size.Y - bevel * 2f));
            DrawRect(inner, baseColor, filled: true);

            // Glossy specular upper strip inside face
            if (!highContrast)
            {
                var hiRect = new Rect2(
                    inner.Position.X + 1f,
                    inner.Position.Y + 1f,
                    Math.Max(1f, inner.Size.X - 2f),
                    Math.Max(1.5f, inner.Size.Y * 0.28f));
                DrawRect(hiRect, new Color(1f, 1f, 1f, 0.26f), filled: true);
            }

            Color borderColor = b.IsBoss
                ? new Color("#FDE047")
                : b.Kind switch
                {
                    BrickKind.Armored => _palette.ArmoredBorder,
                    BrickKind.Indestructible => _palette.IndestructibleRivet,
                    BrickKind.Explosive => _palette.ExplosiveIcon,
                    BrickKind.PowerBrick => _palette.PowerBrickStar,
                    _ => highContrast ? Colors.White : baseColor.Lightened(0.28f)
                };
            float borderW = b.IsBoss
                ? Math.Max(2.2f, 3.0f * _scale)
                : b.Kind is BrickKind.Armored or BrickKind.Indestructible
                    ? Math.Max(1.6f, 2.2f * _scale)
                    : Math.Max(1f, 1.3f * _scale);
            DrawRect(rect, borderColor, filled: false, width: borderW);

            var center = rect.GetCenter();
            if (b.IsBoss)
            {
                DrawBossDetails(rect, b.Hp, b.MaxHp, font);
            }
            else
            {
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
                        DrawPowerBrickStar(center, rect.Size.Y * 0.34f);
                        break;
                }
            }
        }
    }

    private void DrawBossDetails(Rect2 rect, int hp, int maxHp, Font font)
    {
        float damageRatio = maxHp <= 0 ? 0f : Math.Clamp(1f - (hp / (float)maxHp), 0f, 1f);
        DrawProgressiveCracks(rect, damageRatio);

        // Reinforced corner bolts
        float inset = Math.Max(3.5f, 5f * _scale);
        float br = Math.Max(1.5f, 2.1f * _scale);
        var gold = new Color("#FDE047");
        DrawCircle(new GodotVec2(rect.Position.X + inset, rect.Position.Y + inset), br, gold);
        DrawCircle(new GodotVec2(rect.End.X - inset, rect.Position.Y + inset), br, gold);

        // Center pulsing core emblem
        float pulse = ReducedMotion ? 1.0f : (0.90f + 0.16f * Mathf.Sin(_animTime * 9f));
        GodotVec2 coreCenter = new(rect.GetCenter().X, rect.Position.Y + rect.Size.Y * 0.39f);
        float cr = rect.Size.Y * 0.24f * pulse;
        DrawColoredPolygon(new[]
        {
            coreCenter + new GodotVec2(0f, -cr),
            coreCenter + new GodotVec2(cr * 1.4f, 0f),
            coreCenter + new GodotVec2(0f, cr),
            coreCenter + new GodotVec2(-cr * 1.4f, 0f)
        }, gold);
        DrawCircle(coreCenter, cr * 0.42f, new Color("#FFFFFF"));

        // Inline Boss HP bar along bottom edge of the brick
        float ratio = maxHp <= 0 ? 0f : Math.Clamp(hp / (float)maxHp, 0f, 1f);
        float barH = Math.Max(4f, 5.5f * _scale);
        float barPad = Math.Max(3f, 4f * _scale);
        var track = new Rect2(rect.Position.X + barPad, rect.End.Y - barH - barPad * 0.6f, rect.Size.X - barPad * 2f, barH);
        DrawRect(track, new Color(0f, 0f, 0f, 0.78f), filled: true);
        Color hpCol = ratio > 0.5f ? new Color("#FACC15") : (ratio > 0.25f ? new Color("#FB923C") : new Color("#EF4444"));
        DrawRect(new Rect2(track.Position.X, track.Position.Y, track.Size.X * ratio, track.Size.Y), hpCol, filled: true);
        DrawRect(track, new Color(1f, 1f, 1f, 0.55f), filled: false, width: 1f);

        _ = font;
    }

    private void DrawArmoredDetails(Rect2 rect, int hp, int maxHp)
    {
        float damageRatio = maxHp <= 1 ? 0f : Math.Clamp(1f - (hp / (float)maxHp), 0f, 1f);
        DrawProgressiveCracks(rect, damageRatio);

        // Indicadores numéricos / pips de HP para accesibilidad
        float pipR = Math.Max(1.5f, 2.2f * _scale);
        float gap = pipR * 3.0f;
        float startX = rect.GetCenter().X - (maxHp - 1) * gap * 0.5f;
        float y = rect.End.Y - pipR * 2.4f;
        for (int i = 0; i < maxHp; i++)
        {
            var c = i < hp ? _palette.TextPrimary : new Color(0f, 0f, 0f, 0.38f);
            DrawCircle(new GodotVec2(startX + i * gap, y), pipR, c);
        }
    }

    private void DrawProgressiveCracks(Rect2 rect, float damageRatio)
    {
        if (damageRatio <= 0.05f)
        {
            return;
        }

        var crackColor = new Color(0.05f, 0.04f, 0.08f, 0.88f);
        float w = Math.Max(1.2f, 1.8f * _scale);

        // Stage 1 crack
        var p0 = new GodotVec2(rect.Position.X + rect.Size.X * 0.30f, rect.Position.Y);
        var p1 = new GodotVec2(rect.Position.X + rect.Size.X * 0.41f, rect.Position.Y + rect.Size.Y * 0.48f);
        var p2 = new GodotVec2(rect.Position.X + rect.Size.X * 0.34f, rect.End.Y);
        DrawLine(p0, p1, crackColor, w);
        DrawLine(p1, p2, crackColor, w);

        if (damageRatio >= 0.40f)
        {
            var q0 = new GodotVec2(rect.Position.X + rect.Size.X * 0.69f, rect.Position.Y);
            var q1 = new GodotVec2(rect.Position.X + rect.Size.X * 0.58f, rect.Position.Y + rect.Size.Y * 0.56f);
            var q2 = new GodotVec2(rect.Position.X + rect.Size.X * 0.72f, rect.End.Y);
            DrawLine(q0, q1, crackColor, w);
            DrawLine(q1, q2, crackColor, w);
        }

        if (damageRatio >= 0.70f)
        {
            DrawLine(p1, new GodotVec2(rect.Position.X + rect.Size.X * 0.58f, rect.Position.Y + rect.Size.Y * 0.56f),
                crackColor, w * 0.9f);
            DrawLine(new GodotVec2(rect.Position.X + rect.Size.X * 0.12f, rect.Position.Y + rect.Size.Y * 0.65f),
                p1, crackColor, w * 0.85f);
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
        var lineC = new Color(c.R, c.G, c.B, 0.34f);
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

    private void DrawPowerBrickStar(GodotVec2 center, float r)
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
    }

    private void DrawPaddle(BrickBreakerSnapshot snap)
    {
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        double left = snap.PaddleCenterX - snap.PaddleWidth * 0.5;
        var rect = ToScreenRect(left, snap.PaddleY, snap.PaddleWidth, snap.PaddleHeight);
        Color edgeColor = snap.CatchRemaining > 0.0
            ? _palette.PaddleCatch
            : snap.LaserRemaining > 0.0
                ? _palette.PaddleLaser
                : _palette.PaddleEdge;

        // Soft drop shadow & underglow illumination
        if (!highContrast)
        {
            var shadow = new Rect2(rect.Position.X + 2f, rect.Position.Y + 4f * _scale, rect.Size.X, rect.Size.Y);
            DrawRect(shadow, new Color(0f, 0f, 0f, 0.45f), filled: true);
            DrawGlow(rect.GetCenter(), rect.Size.X * 0.56f, new Color(edgeColor.R, edgeColor.G, edgeColor.B, 0.25f));
        }

        // Main illuminated chassis
        DrawRect(rect, edgeColor, filled: true);
        var core = rect.Grow(-Math.Max(2f, 2.8f * _scale));
        DrawRect(core, _palette.PaddleBody, filled: true);

        // 2.5D top specular ridge highlight
        if (!highContrast)
        {
            var sheen = new Rect2(core.Position.X, core.Position.Y, core.Size.X, Math.Max(2f, core.Size.Y * 0.40f));
            DrawRect(sheen, new Color(1f, 1f, 1f, 0.42f), filled: true);
        }

        // Metallic bumper endcaps on left & right
        float capW = Math.Max(10f, 14f * _scale);
        var leftCap = new Rect2(rect.Position.X - 2f, rect.Position.Y - 1f, capW, rect.Size.Y + 2f);
        var rightCap = new Rect2(rect.End.X - capW + 2f, rect.Position.Y - 1f, capW, rect.Size.Y + 2f);
        DrawRect(leftCap, edgeColor.Lightened(0.15f), filled: true);
        DrawRect(rightCap, edgeColor.Lightened(0.15f), filled: true);
        DrawRect(leftCap, Colors.White, filled: false, width: Math.Max(1f, 1.3f * _scale));
        DrawRect(rightCap, Colors.White, filled: false, width: Math.Max(1f, 1.3f * _scale));

        // Glowing center alignment rail
        float midX = rect.GetCenter().X;
        DrawLine(
            new GodotVec2(midX, rect.Position.Y),
            new GodotVec2(midX, rect.End.Y),
            edgeColor,
            Math.Max(2f, 2.6f * _scale));

        // Cañones láser duales con brillo en la boca
        if (snap.LaserRemaining > 0.0)
        {
            float cannonW = Math.Max(4.5f, 6.5f * _scale);
            float cannonH = Math.Max(8f, 12f * _scale);
            float offset = (float)Math.Max(22.0, snap.PaddleWidth * 0.5 - 16.0) * _scale;
            var leftCannon = new Rect2(midX - offset - cannonW * 0.5f, rect.Position.Y - cannonH, cannonW, cannonH);
            var rightCannon = new Rect2(midX + offset - cannonW * 0.5f, rect.Position.Y - cannonH, cannonW, cannonH);
            DrawRect(leftCannon, _palette.PaddleLaser, filled: true);
            DrawRect(rightCannon, _palette.PaddleLaser, filled: true);
            if (!highContrast)
            {
                DrawGlow(new GodotVec2(leftCannon.GetCenter().X, leftCannon.Position.Y), 9f * _scale,
                    new Color(_palette.PaddleLaser.R, _palette.PaddleLaser.G, _palette.PaddleLaser.B, 0.55f));
                DrawGlow(new GodotVec2(rightCannon.GetCenter().X, rightCannon.Position.Y), 9f * _scale,
                    new Color(_palette.PaddleLaser.R, _palette.PaddleLaser.G, _palette.PaddleLaser.B, 0.55f));
            }
        }
    }

    private void DrawBalls(BrickBreakerSnapshot snap)
    {
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        bool fireball = snap.FireballRemaining > 0.0;
        foreach (var ball in snap.Balls)
        {
            // Luminous comet trail
            if (!ReducedMotion && ball.Trail.Count > 1)
            {
                for (int i = 0; i < ball.Trail.Count; i++)
                {
                    float frac = (float)(i + 1) / ball.Trail.Count;
                    float alpha = frac * frac * (fireball ? 0.62f : 0.38f);
                    float r = (float)ball.Radius * _scale * (0.28f + 0.68f * frac);
                    var trailColor = fireball ? _palette.FireballOuter : _palette.BallGlow;
                    var tp = ToScreen(ball.Trail[i]);
                    if (!highContrast)
                    {
                        DrawGlow(tp, r * 1.45f, new Color(trailColor.R, trailColor.G, trailColor.B, alpha * 0.55f));
                    }
                    DrawCircle(tp, r, new Color(trailColor.R, trailColor.G, trailColor.B, alpha));
                }
            }

            var pos = ToScreen(ball.Position);
            float radius = (float)ball.Radius * _scale;
            if (fireball)
            {
                float pulse = ReducedMotion ? 1.0f : (1.0f + 0.16f * Mathf.Sin(_animTime * 18f));
                if (!highContrast)
                {
                    DrawGlow(pos, radius * 2.5f * pulse,
                        new Color(_palette.FireballOuter.R, _palette.FireballOuter.G, _palette.FireballOuter.B, 0.50f));
                }
                DrawCircle(pos, radius * 1.32f, _palette.FireballOuter);
                DrawCircle(pos, radius * 0.85f, _palette.FireballCore);
            }
            else
            {
                if (!highContrast)
                {
                    DrawGlow(pos, radius * 2.1f, new Color(_palette.BallGlow.R, _palette.BallGlow.G, _palette.BallGlow.B, 0.44f));
                }
                DrawCircle(pos, radius, _palette.BallCore);
                if (!highContrast)
                {
                    DrawCircle(pos + new GodotVec2(-radius * 0.28f, -radius * 0.28f), radius * 0.34f, Colors.White);
                }
            }
        }
    }

    private void DrawCapsules(BrickBreakerSnapshot snap)
    {
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        var font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(10, (int)(13 * _scale));

        foreach (var cap in snap.Capsules)
        {
            var center = ToScreen(cap.Position);
            float rx = (float)cap.Radius * 1.38f * _scale;
            float ry = (float)cap.Radius * 0.82f * _scale;
            float bodyW = Math.Max(2f, (rx - ry) * 2f);
            var fill = GetCapsuleColor(cap.Kind);

            // Drop shadow & glow halo
            if (!highContrast)
            {
                GodotVec2 sc = center + new GodotVec2(2f * _scale, 3.5f * _scale);
                DrawCircle(sc + new GodotVec2(-bodyW * 0.5f, 0f), ry, new Color(0f, 0f, 0f, 0.42f));
                DrawCircle(sc + new GodotVec2(bodyW * 0.5f, 0f), ry, new Color(0f, 0f, 0f, 0.42f));
                DrawRect(new Rect2(sc.X - bodyW * 0.5f, sc.Y - ry, bodyW, ry * 2f), new Color(0f, 0f, 0f, 0.42f), filled: true);
                DrawGlow(center, rx * 1.38f, new Color(fill.R, fill.G, fill.B, 0.38f));
            }

            // Rounded stadium capsule body
            DrawCircle(center + new GodotVec2(-bodyW * 0.5f, 0f), ry, fill);
            DrawCircle(center + new GodotVec2(bodyW * 0.5f, 0f), ry, fill);
            DrawRect(new Rect2(center.X - bodyW * 0.5f, center.Y - ry, bodyW, ry * 2f), fill, filled: true);

            // Top specular highlight strip
            if (!highContrast)
            {
                DrawRect(new Rect2(center.X - bodyW * 0.55f, center.Y - ry * 0.72f, bodyW * 1.1f, Math.Max(1.5f, ry * 0.42f)),
                    new Color(1f, 1f, 1f, 0.46f), filled: true);
            }

            // Crisp border outline
            float bw = Math.Max(1.2f, 1.8f * _scale);
            DrawArc(center + new GodotVec2(-bodyW * 0.5f, 0f), ry, Mathf.Pi * 0.5f, Mathf.Pi * 1.5f, 12, Colors.White, bw);
            DrawArc(center + new GodotVec2(bodyW * 0.5f, 0f), ry, -Mathf.Pi * 0.5f, Mathf.Pi * 0.5f, 12, Colors.White, bw);
            DrawLine(new GodotVec2(center.X - bodyW * 0.5f, center.Y - ry), new GodotVec2(center.X + bodyW * 0.5f, center.Y - ry), Colors.White, bw);
            DrawLine(new GodotVec2(center.X - bodyW * 0.5f, center.Y + ry), new GodotVec2(center.X + bodyW * 0.5f, center.Y + ry), Colors.White, bw);

            string code = cap.Kind.ShortCode();
            var strSize = font.GetStringSize(code, HorizontalAlignment.Center, -1, fontSize);
            DrawString(font, new GodotVec2(center.X - strSize.X * 0.5f, center.Y + strSize.Y * 0.30f),
                code, HorizontalAlignment.Left, -1, fontSize, Colors.Black);
        }
    }

    private void DrawLasers(BrickBreakerSnapshot snap)
    {
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        float w = Math.Max(3f, 4.5f * _scale);
        float h = Math.Max(12f, 20f * _scale);
        foreach (var l in snap.Lasers)
        {
            var p = ToScreen(l.Position);
            if (!highContrast)
            {
                DrawGlow(p, h * 0.85f, new Color(_palette.LaserColor.R, _palette.LaserColor.G, _palette.LaserColor.B, 0.42f));
            }
            DrawRect(new Rect2(p.X - w * 0.5f, p.Y - h * 0.5f, w, h), _palette.LaserColor, filled: true);
            DrawRect(new Rect2(p.X - w * 0.22f, p.Y - h * 0.4f, Math.Max(1f, w * 0.44f), h * 0.8f), Colors.White, filled: true);
        }
    }

    private void DrawParticles(BrickBreakerSnapshot snap)
    {
        if (ReducedMotion)
        {
            return;
        }
        bool highContrast = _palette.Id == ArenaPaletteId.HighContrast;
        foreach (var p in snap.Particles)
        {
            var baseC = p.IsFire ? _palette.FireballOuter : GameTheme.GetRowColor(_palette, p.RowColorIndex);
            var alpha = (float)p.NormalizedLife;
            var c = new Color(baseC.R, baseC.G, baseC.B, alpha);
            float s = Math.Max(1.5f, (float)p.Size * _scale * (0.4f + 0.6f * alpha));
            var sp = ToScreen(p.Position);
            if (!highContrast && p.IsFire)
            {
                DrawGlow(sp, s * 2.2f, new Color(c.R, c.G, c.B, alpha * 0.52f));
            }
            // Fracture shard diamond + bright center spark
            DrawColoredPolygon(new[]
            {
                sp + new GodotVec2(0f, -s * 1.15f),
                sp + new GodotVec2(s * 0.85f, 0f),
                sp + new GodotVec2(0f, s * 1.15f),
                sp + new GodotVec2(-s * 0.85f, 0f)
            }, c);
            DrawCircle(sp, Math.Max(1f, s * 0.35f), new Color(1f, 1f, 1f, alpha * 0.85f));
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

        // Clean Boss HP progress readout when a Boss brick is active on levels 5/10/15/20
        if (snap.BossMaxHp > 0 && snap.BossHp > 0)
        {
            float bw = Math.Min(260f * _scale, _arenaRect.Size.X * 0.34f);
            float bh = Math.Max(10f, 13f * _scale);
            float bx = _arenaRect.GetCenter().X - bw * 0.5f;
            float by = _arenaRect.Position.Y + 14f * _scale;
            float ratio = Math.Clamp(snap.BossHp / (float)snap.BossMaxHp, 0f, 1f);
            DrawRect(new Rect2(bx, by, bw, bh), new Color(0f, 0f, 0f, 0.72f), filled: true);
            Color bossCol = ratio > 0.5f ? new Color("#FACC15") : (ratio > 0.25f ? new Color("#FB923C") : new Color("#EF4444"));
            DrawRect(new Rect2(bx + 1f, by + 1f, Math.Max(0f, (bw - 2f) * ratio), Math.Max(1f, bh - 2f)), bossCol, filled: true);
            DrawRect(new Rect2(bx, by, bw, bh), new Color("#FDE047"), filled: false, width: 1.5f);
            string bossLabel = $"JEFE {snap.BossHp}/{snap.BossMaxHp}";
            int bfs = Math.Max(9, (int)(11 * _scale));
            DrawString(font, new GodotVec2(bx, by + bh + 12f * _scale), bossLabel,
                HorizontalAlignment.Center, bw, bfs, new Color("#FDE047"));
        }

        // Chips de poderes activos en la esquina superior izquierda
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
        DrawRect(bg, new Color(0f, 0f, 0f, 0.72f), filled: true);
        DrawRect(bg, color, filled: false, width: 1.8f);
        DrawString(font, new GodotVec2(center.X - sz.X * 0.5f, center.Y + sz.Y * 0.25f - 2f),
            message, HorizontalAlignment.Left, -1, fontSize, color);
    }

    private void DrawGlow(GodotVec2 center, float radius, Color color)
    {
        if (_visuals.GlowTexture == null)
        {
            return;
        }
        var rect = new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        DrawTextureRect(_visuals.GlowTexture, rect, tile: false, color);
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
