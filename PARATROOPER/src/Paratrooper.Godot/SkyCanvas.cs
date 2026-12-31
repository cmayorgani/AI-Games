using System;
using System.Collections.Generic;
using Godot;
using Paratrooper.Simulation;
using GodotVec2 = global::Godot.Vector2;

namespace Paratrooper.GodotUi;

public partial class SkyCanvas : Control
{
    private ParatrooperPalette _palette = GameTheme.CgaClasico1982;
    private ParatrooperSnapshot? _snapshot;
    private float _uiScale = 1.0f;
    private bool _reducedMotion;
    private bool _useMouseAim = true;
    private double _animTime;
    private readonly List<GodotVec2> _stars = new();

    public Rect2 BoardRect { get; private set; } = new(0, 0, 960, 600);

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Pass;
        FocusMode = FocusModeEnum.None;

        var rng = new Random(1982);
        for (int i = 0; i < 42; i++)
        {
            _stars.Add(new GodotVec2(
                (float)(rng.NextDouble() * ParatrooperSession.ArenaWidth),
                (float)(rng.NextDouble() * (ParatrooperSession.GroundY - 60.0))));
        }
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
        QueueRedraw();
    }

    public void SetUseMouseAim(bool useMouse)
    {
        _useMouseAim = useMouse;
        QueueRedraw();
    }

    public void UpdateSnapshot(ParatrooperSnapshot snapshot, double dt)
    {
        _snapshot = snapshot;
        _animTime += dt;
        QueueRedraw();
    }

    public double ScreenToAimAngleDegrees(GodotVec2 localPos)
    {
        if (BoardRect.Size.X <= 1f || BoardRect.Size.Y <= 1f)
        {
            return 0.0;
        }

        float scaleX = (float)ParatrooperSession.ArenaWidth / BoardRect.Size.X;
        float scaleY = (float)ParatrooperSession.ArenaHeight / BoardRect.Size.Y;
        float worldX = (localPos.X - BoardRect.Position.X) * scaleX;
        float worldY = (localPos.Y - BoardRect.Position.Y) * scaleY;

        double dx = worldX - ParatrooperSession.TurretPivotX;
        double dy = ParatrooperSession.TurretPivotY - worldY;
        if (dy < 8.0)
        {
            dy = 8.0;
        }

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
        (Color top, Color bottom) = _palette.GetSkyColors(sky);

        // Sky gradient bands
        const int bands = 10;
        float bandH = BoardRect.Size.Y / bands;
        for (int i = 0; i < bands; i++)
        {
            float t = i / (float)(bands - 1);
            Color bandColor = top.Lerp(bottom, t);
            DrawRect(new Rect2(BoardRect.Position.X, BoardRect.Position.Y + (i * bandH), BoardRect.Size.X, bandH + 1f), bandColor, filled: true);
        }

        // Stars / night radar rings
        if (sky == SkyCycle.NocheRadar || _palette.Id == ParatrooperPaletteId.RadarNocturnoP31)
        {
            GodotVec2 radarOrigin = ToScreen(ParatrooperSession.TurretPivotX, ParatrooperSession.TurretPivotY);
            Color ringColor = new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.16f);
            for (int r = 1; r <= 4; r++)
            {
                DrawArc(radarOrigin, ScaleLen(r * 135.0), Mathf.Pi, Mathf.Tau, 48, ringColor, 1.2f);
            }
            if (!_reducedMotion)
            {
                double sweepAngle = Mathf.Pi + ((_animTime * 0.9) % Mathf.Pi);
                GodotVec2 sweepEnd = radarOrigin + new GodotVec2(Mathf.Cos((float)sweepAngle), Mathf.Sin((float)sweepAngle)) * ScaleLen(540.0);
                DrawLine(radarOrigin, sweepEnd, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.25f), 2f);
            }
        }

        float starAlpha = sky == SkyCycle.Dia ? 0.22f : sky == SkyCycle.Atardecer ? 0.45f : 0.78f;
        foreach (GodotVec2 s in _stars)
        {
            DrawCircle(ToScreen(s.X, s.Y), ScaleLen(1.6), new Color(1f, 1f, 1f, starAlpha));
        }

        // Ground strip
        GodotVec2 groundTL = ToScreen(0, ParatrooperSession.GroundY);
        DrawRect(new Rect2(groundTL.X, groundTL.Y, BoardRect.Size.X, BoardRect.Position.Y + BoardRect.Size.Y - groundTL.Y), _palette.Ground, filled: true);
        DrawLine(ToScreen(0, ParatrooperSession.GroundY), ToScreen(ParatrooperSession.ArenaWidth, ParatrooperSession.GroundY), _palette.GroundLine, 2.5f);

        if (snap != null)
        {
            DrawPowerUps(snap);
            DrawHelicopters(snap);
            DrawJets(snap);
            DrawParatroopers(snap);
            DrawLandedAndPyramid(snap);
            DrawBombs(snap);
            DrawBullets(snap);
            DrawTurret(snap);
            DrawExplosions(snap);
            DrawArenaHud(snap);
        }

        // Crisp border around arena
        DrawRect(BoardRect, _palette.Border, filled: false, width: 2f);
    }

    private void DrawTurret(ParatrooperSnapshot snap)
    {
        GodotVec2 pivot = ToScreen(snap.TurretPivot.X, snap.TurretPivot.Y);

        // Elevated turret base
        GodotVec2 baseTL = ToScreen(snap.TurretPivot.X - ParatrooperSession.TurretBaseHalfWidth, snap.GroundY - 22.0);
        float baseW = ScaleLen(ParatrooperSession.TurretBaseHalfWidth * 2.0);
        float baseH = ScaleLen(22.0);

        if (snap.Lives <= 0 || snap.Phase == GamePhase.GameOver)
        {
            // Torreta destruida tras explosión
            DrawRect(new Rect2(baseTL, new GodotVec2(baseW, baseH)), _palette.Surface, filled: true);
            DrawRect(new Rect2(baseTL, new GodotVec2(baseW, baseH)), _palette.Danger, filled: false, width: 2f);
            DrawLine(baseTL + new GodotVec2(baseW * 0.25f, 0f), baseTL + new GodotVec2(baseW * 0.45f, baseH * 0.65f), _palette.Danger, 2.2f);
            DrawLine(baseTL + new GodotVec2(baseW * 0.72f, 0f), baseTL + new GodotVec2(baseW * 0.56f, baseH * 0.75f), _palette.Danger, 2.2f);
            // Cañón partido y caído
            DrawLine(pivot + new GodotVec2(-ScaleLen(8.0), ScaleLen(2.0)), pivot + new GodotVec2(-ScaleLen(30.0), ScaleLen(12.0)), _palette.Danger, ScaleLen(6.0), true);
            DrawLine(pivot + new GodotVec2(ScaleLen(6.0), ScaleLen(3.0)), pivot + new GodotVec2(ScaleLen(26.0), ScaleLen(13.0)), _palette.TextMuted, ScaleLen(5.0), true);
            DrawCircle(pivot + new GodotVec2(0f, -ScaleLen(6.0)), ScaleLen(14.0), new Color(_palette.Danger.R, _palette.Danger.G, _palette.Danger.B, 0.35f));
            DrawCircle(pivot + new GodotVec2(0f, -ScaleLen(18.0)), ScaleLen(10.0), new Color(_palette.TextMuted.R, _palette.TextMuted.G, _palette.TextMuted.B, 0.35f));
            return;
        }

        // Aim guide dashed ray
        Vec2 dir = Vec2.FromAngleDegrees(snap.BarrelAngleDegrees);
        GodotVec2 guideStart = ToScreen(snap.TurretPivot.X + (dir.X * 36.0), snap.TurretPivot.Y + (dir.Y * 36.0));
        GodotVec2 guideEnd = ToScreen(snap.TurretPivot.X + (dir.X * 150.0), snap.TurretPivot.Y + (dir.Y * 150.0));
        Color guideCol = new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, _useMouseAim ? 0.35f : 0.25f);
        DrawDashedLine(guideStart, guideEnd, guideCol, 1.5f, 8f);

        DrawRect(new Rect2(baseTL, new GodotVec2(baseW, baseH)), _palette.SurfaceAlt, filled: true);
        DrawRect(new Rect2(baseTL, new GodotVec2(baseW, baseH)), _palette.TurretAccent, filled: false, width: 2f);

        // Barrel (single or double when power-up active)
        float barrelLen = ScaleLen(ParatrooperSession.BarrelLength);
        GodotVec2 dirScreen = new GodotVec2((float)dir.X, (float)dir.Y);
        GodotVec2 perp = new GodotVec2(-dirScreen.Y, dirScreen.X) * ScaleLen(6.0);
        if (snap.DoubleCannonRemaining > 0.0)
        {
            DrawLine(pivot + perp, pivot + perp + (dirScreen * barrelLen), _palette.AccentAlt, ScaleLen(5.5), true);
            DrawLine(pivot - perp, pivot - perp + (dirScreen * barrelLen), _palette.AccentAlt, ScaleLen(5.5), true);
        }
        else
        {
            DrawLine(pivot, pivot + (dirScreen * barrelLen), _palette.TurretAccent, ScaleLen(7.5), true);
            DrawLine(pivot, pivot + (dirScreen * barrelLen), snap.FlakRemaining > 0.0 ? _palette.FlakColor : _palette.Turret, ScaleLen(4.0), true);
        }

        // Dome
        DrawArc(pivot, ScaleLen(16.0), Mathf.Pi, Mathf.Tau, 24, _palette.Turret, ScaleLen(16.0) * 0.6f);
        DrawCircle(pivot, ScaleLen(13.0), _palette.Turret);
        DrawCircle(pivot, ScaleLen(5.0), _palette.Bg);

        // Shield ring if active
        if (snap.HasShield)
        {
            float pulse = _reducedMotion ? 1.0f : (0.85f + (0.15f * Mathf.Sin((float)_animTime * 6f)));
            DrawArc(pivot, ScaleLen(34.0 * pulse), 0f, Mathf.Tau, 32, _palette.ShieldColor, 2.5f);
        }
    }

    private void DrawHelicopters(ParatrooperSnapshot snap)
    {
        foreach (Helicopter h in snap.Helicopters)
        {
            GodotVec2 c = ToScreen(h.Position.X, h.Position.Y);
            float dir = h.Direction;
            float rx = ScaleLen(20.0);
            float ry = ScaleLen(10.0);

            // Tail boom
            GodotVec2 tailStart = c + new GodotVec2(-dir * rx * 0.7f, 0f);
            GodotVec2 tailEnd = c + new GodotVec2(-dir * ScaleLen(34.0), -ScaleLen(2.0));
            DrawLine(tailStart, tailEnd, _palette.HelicopterColor, ScaleLen(4.5), true);
            // Tail rotor
            float tailSpan = ScaleLen(7.0) * (_reducedMotion ? 1f : Mathf.Abs(Mathf.Sin((float)h.RotorPhase)));
            DrawLine(tailEnd + new GodotVec2(0f, -tailSpan), tailEnd + new GodotVec2(0f, tailSpan), _palette.AccentAlt, 2.2f);

            // Fuselage (approximated with capsule/circle + rect)
            DrawCircle(c + new GodotVec2(dir * ScaleLen(7.0), 0f), ry, _palette.HelicopterColor);
            DrawCircle(c + new GodotVec2(-dir * ScaleLen(5.0), 0f), ry * 0.9f, _palette.HelicopterColor);
            DrawRect(new Rect2(c.X - ScaleLen(9.0), c.Y - ry, ScaleLen(18.0), ry * 2f), _palette.HelicopterColor, filled: true);

            // Cockpit window
            DrawCircle(c + new GodotVec2(dir * ScaleLen(11.0), -ScaleLen(1.5)), ScaleLen(5.0), _palette.Bg);

            // Landing skids
            float skidY = c.Y + ry + ScaleLen(4.0);
            DrawLine(new GodotVec2(c.X - ScaleLen(14.0), skidY), new GodotVec2(c.X + ScaleLen(14.0), skidY), _palette.TextMuted, 2f);
            DrawLine(new GodotVec2(c.X - ScaleLen(8.0), c.Y + ry), new GodotVec2(c.X - ScaleLen(8.0), skidY), _palette.TextMuted, 1.8f);
            DrawLine(new GodotVec2(c.X + ScaleLen(8.0), c.Y + ry), new GodotVec2(c.X + ScaleLen(8.0), skidY), _palette.TextMuted, 1.8f);

            // Main rotor
            float rotorHalf = ScaleLen(30.0) * (_reducedMotion ? 0.9f : (0.35f + (0.65f * Mathf.Abs(Mathf.Cos((float)h.RotorPhase)))));
            GodotVec2 mastTop = c + new GodotVec2(0f, -ry - ScaleLen(6.0));
            DrawLine(c + new GodotVec2(0f, -ry), mastTop, _palette.TextMuted, 2f);
            DrawLine(mastTop + new GodotVec2(-rotorHalf, 0f), mastTop + new GodotVec2(rotorHalf, 0f), _palette.Accent, 2.5f);
        }
    }

    private void DrawParatroopers(ParatrooperSnapshot snap)
    {
        foreach (ParatrooperUnit p in snap.Paratroopers)
        {
            GodotVec2 body = ToScreen(p.Position.X, p.Position.Y);

            if (p.HasParachute)
            {
                GodotVec2 canopy = ToScreen(p.Position.X, p.Position.Y + ParatrooperSession.CanopyOffsetY);
                float r = ScaleLen(16.0);
                // Canopy semicircle polygon
                var pts = new GodotVec2[11];
                for (int i = 0; i <= 10; i++)
                {
                    float a = Mathf.Pi + (Mathf.Pi * (i / 10f));
                    pts[i] = canopy + new GodotVec2(Mathf.Cos(a) * r, Mathf.Sin(a) * r * 0.78f);
                }
                DrawColoredPolygon(pts, _palette.ParachuteColor);
                DrawPolyline(pts, _palette.Border, 1.4f);

                // Suspension lines
                DrawLine(pts[0], body + new GodotVec2(0f, -ScaleLen(4.0)), _palette.TextMuted, 1.1f);
                DrawLine(pts[5], body + new GodotVec2(0f, -ScaleLen(4.0)), _palette.TextMuted, 1.1f);
                DrawLine(pts[10], body + new GodotVec2(0f, -ScaleLen(4.0)), _palette.TextMuted, 1.1f);
            }
            else
            {
                // Accessible falling indicator (triangle arrow above unit)
                GodotVec2 warn = body + new GodotVec2(0f, -ScaleLen(16.0));
                DrawLine(warn + new GodotVec2(-ScaleLen(5.0), -ScaleLen(4.0)), warn, _palette.Danger, 2f);
                DrawLine(warn + new GodotVec2(ScaleLen(5.0), -ScaleLen(4.0)), warn, _palette.Danger, 2f);
            }

            DrawSoldierFigure(body, p.HasParachute ? _palette.SoldierColor : _palette.Danger);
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
            DrawSoldierFigure(ToScreen(s.X, s.Y), color);
        }

        for (int i = 0; i < snap.RightLanded.Count; i++)
        {
            LandedSoldier s = snap.RightLanded[i];
            Color color = rightClimbing
                ? (i == 3 ? _palette.AccentAlt : _palette.Danger)
                : _palette.SoldierColor;
            DrawSoldierFigure(ToScreen(s.X, s.Y), color);
        }
    }

    private void DrawSoldierFigure(GodotVec2 center, Color color)
    {
        float headR = ScaleLen(3.6);
        DrawCircle(center + new GodotVec2(0f, -ScaleLen(6.5)), headR, color);
        DrawRect(new Rect2(center.X - ScaleLen(3.5), center.Y - ScaleLen(2.5), ScaleLen(7.0), ScaleLen(9.0)), color, filled: true);
        DrawLine(center + new GodotVec2(-ScaleLen(2.5), ScaleLen(6.5)), center + new GodotVec2(-ScaleLen(4.0), ScaleLen(12.0)), color, 2f);
        DrawLine(center + new GodotVec2(ScaleLen(2.5), ScaleLen(6.5)), center + new GodotVec2(ScaleLen(4.0), ScaleLen(12.0)), color, 2f);
    }

    private void DrawJets(ParatrooperSnapshot snap)
    {
        foreach (JetBomber j in snap.Jets)
        {
            GodotVec2 c = ToScreen(j.Position.X, j.Position.Y);
            float dir = j.Direction;
            GodotVec2[] hull =
            {
                c + new GodotVec2(dir * ScaleLen(28.0), 0f),
                c + new GodotVec2(dir * ScaleLen(6.0), -ScaleLen(5.5)),
                c + new GodotVec2(-dir * ScaleLen(18.0), -ScaleLen(11.0)),
                c + new GodotVec2(-dir * ScaleLen(14.0), -ScaleLen(3.0)),
                c + new GodotVec2(-dir * ScaleLen(26.0), 0f),
                c + new GodotVec2(-dir * ScaleLen(14.0), ScaleLen(5.0)),
                c + new GodotVec2(dir * ScaleLen(10.0), ScaleLen(5.0))
            };
            DrawColoredPolygon(hull, _palette.JetColor);
            DrawPolyline(hull, _palette.Border, 1.3f);
            DrawLine(c + new GodotVec2(-dir * ScaleLen(26.0), 0f), c + new GodotVec2(-dir * ScaleLen(42.0), 0f), _palette.Danger, 2.6f);
        }
    }

    private void DrawBombs(ParatrooperSnapshot snap)
    {
        foreach (BombProjectile b in snap.Bombs)
        {
            GodotVec2 pos = ToScreen(b.Position.X, b.Position.Y);
            Vec2 back = b.Velocity.Normalized() * -18.0;
            GodotVec2 tail = ToScreen(b.Position.X + back.X, b.Position.Y + back.Y);
            DrawLine(tail, pos, new Color(_palette.BombColor.R, _palette.BombColor.G, _palette.BombColor.B, 0.55f), 2.5f);
            DrawCircle(pos, ScaleLen(ParatrooperSession.BombRadius), _palette.BombColor);
            DrawArc(pos, ScaleLen(ParatrooperSession.BombRadius + 3.0), 0f, Mathf.Tau, 12, _palette.Text, 1.4f);
        }
    }

    private void DrawBullets(ParatrooperSnapshot snap)
    {
        foreach (Bullet b in snap.Bullets)
        {
            GodotVec2 pos = ToScreen(b.Position.X, b.Position.Y);
            if (b.IsFlak)
            {
                DrawCircle(pos, ScaleLen(5.5), _palette.FlakColor);
                DrawArc(pos, ScaleLen(8.5), 0f, Mathf.Tau, 10, _palette.Text, 1.2f);
            }
            else
            {
                DrawCircle(pos, ScaleLen(3.6), _palette.BulletColor);
            }
        }
    }

    private void DrawPowerUps(ParatrooperSnapshot snap)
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
            DrawCircle(pos, ScaleLen(16.0), _palette.Surface);
            DrawArc(pos, ScaleLen(16.0), 0f, Mathf.Tau, 20, col, 2.5f);
            if (font != null)
            {
                DrawString(font, pos + new GodotVec2(-ScaleLen(13.0), ScaleLen(4.5)), tag, HorizontalAlignment.Center, ScaleLen(26.0), (int)Mathf.Max(10, ScaleLen(11.0)), col);
            }
        }
    }

    private void DrawExplosions(ParatrooperSnapshot snap)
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
            DrawArc(center, radius, 0f, Mathf.Tau, 24, new Color(col.R, col.G, col.B, alpha), 3.0f);
            if (!_reducedMotion)
            {
                DrawCircle(center, radius * 0.45f, new Color(col.R, col.G, col.B, alpha * 0.4f));
            }
        }
    }

    private void DrawArenaHud(ParatrooperSnapshot snap)
    {
        Font? font = ThemeDB.FallbackFont;
        if (font == null)
        {
            return;
        }

        int fontSize = (int)Mathf.Clamp(14f * Math.Min(_uiScale, 1.5f), 12f, 22f);
        float pad = 10f;

        // Top-left tactical counter: IZQ x/4 | DER x/4
        Color leftCol = snap.LeftLanded.Count >= 3 ? _palette.Danger : _palette.Text;
        Color rightCol = snap.RightLanded.Count >= 3 ? _palette.Danger : _palette.Text;
        string sideText = $"IZQ {snap.LeftLanded.Count}/4  |  DER {snap.RightLanded.Count}/4";
        DrawRect(new Rect2(BoardRect.Position.X + pad, BoardRect.Position.Y + pad, 230f * Math.Min(_uiScale, 1.3f), fontSize + 14f), new Color(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, 0.80f), filled: true);
        DrawString(font, new GodotVec2(BoardRect.Position.X + pad + 10f, BoardRect.Position.Y + pad + fontSize + 3f), sideText, HorizontalAlignment.Left, -1, fontSize, (snap.LeftLanded.Count >= 3 || snap.RightLanded.Count >= 3) ? (snap.LeftLanded.Count >= snap.RightLanded.Count ? leftCol : rightCol) : _palette.Accent);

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
        DrawRect(new Rect2(BoardRect.Position.X + BoardRect.Size.X - boxW - pad, BoardRect.Position.Y + pad, boxW, fontSize + 14f), new Color(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, 0.80f), filled: true);
        DrawString(font, new GodotVec2(BoardRect.Position.X + BoardRect.Size.X - boxW - pad + 10f, BoardRect.Position.Y + pad + fontSize + 3f), rightHud, HorizontalAlignment.Left, -1, fontSize, _palette.Text);

        // Bottom subtle status note
        if (!string.IsNullOrEmpty(snap.StatusNote))
        {
            DrawString(font, new GodotVec2(BoardRect.Position.X + 12f, BoardRect.Position.Y + BoardRect.Size.Y - 12f), snap.StatusNote, HorizontalAlignment.Left, -1, fontSize - 1, _palette.TextMuted);
        }
    }
}
