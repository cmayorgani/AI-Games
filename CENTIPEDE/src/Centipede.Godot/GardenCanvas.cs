using System;
using System.Collections.Generic;
using Centipede.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Centipede.GodotUi;

/// <summary>
/// Lienzo procedural de alta riqueza visual del jardín 28×30: suelo orgánico en caché,
/// hongos 2.5D con muescas curvas y esporas tóxicas, ciempiés articulado con brillo/mandíbulas/rastro,
/// araña, pulga, escorpión, Bug Blaster retro-sci-fi, destello de boca y chispas de impacto.
/// </summary>
public partial class GardenCanvas : Control
{
    private struct SparkParticle
    {
        public GodotVec2 Pos;      // Grid coords
        public GodotVec2 Velocity; // Grid coords/sec
        public float Size;         // Fraction of cellSize
        public float Life;
        public float MaxLife;
        public Color Color;
        public bool IsGlow;
    }

    private readonly struct SegmentSnapshot
    {
        public readonly float X;
        public readonly float Y;
        public readonly bool IsHead;
        public readonly bool PoisonedDive;

        public SegmentSnapshot(float x, float y, bool isHead, bool poisonedDive)
        {
            X = x;
            Y = y;
            IsHead = isHead;
            PoisonedDive = poisonedDive;
        }
    }

    private readonly struct MushroomSnapshot
    {
        public readonly int Hp;
        public readonly bool IsPoisoned;

        public MushroomSnapshot(int hp, bool isPoisoned)
        {
            Hp = hp;
            IsPoisoned = isPoisoned;
        }
    }

    private CentipedeSession? _session;
    private GardenPalette _palette = GameTheme.NeonArcade1981;
    private readonly GardenVisuals _visuals = new();

    private float _animTime;
    private Rect2 _fieldRect;
    private float _cellSize = 24f;

    // Purely visual diff snapshots (no simulation mutations!)
    private readonly Dictionary<GridPos, MushroomSnapshot> _prevMushrooms = new();
    private readonly Dictionary<int, SegmentSnapshot> _prevSegments = new();
    private readonly HashSet<int> _prevProjectileIds = new();
    private GridPos? _prevSpiderPos;
    private GridPos? _prevFleaPos;
    private GridPos? _prevScorpionPos;
    private bool _hasSnapshot;

    private readonly List<SparkParticle> _sparks = new();
    private float _muzzleFlashLife;
    private float _muzzleFlashMaxLife = 0.11f;
    private GodotVec2 _muzzleFlashPos;
    private float _trailEmitAccum;
    private uint _randState = 0xC3A7u;

    public bool ReducedMotion { get; set; }
    public event Action<float, float>? MouseTargetMoved;
    public event Action<bool>? MouseFireChanged;

    public override void _Ready()
    {
        FocusMode = FocusModeEnum.None;
        MouseFilter = MouseFilterEnum.Stop;
        TextureFilter = TextureFilterEnum.Linear;
    }

    public override void _ExitTree()
    {
        _visuals.Dispose();
        base._ExitTree();
    }

    public void Bind(CentipedeSession session)
    {
        _session = session;
        _sparks.Clear();
        _muzzleFlashLife = 0f;
        _hasSnapshot = false;
        CaptureSnapshot(session);
        QueueRedraw();
    }

    public void ApplyPalette(GardenPalette palette)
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
            UpdateVisualEffects(dt);
        }
        else
        {
            _sparks.Clear();
            _muzzleFlashLife = 0f;
            if (_session != null)
            {
                CaptureSnapshot(_session);
            }
        }
        QueueRedraw();
    }

    private void UpdateVisualEffects(float dt)
    {
        // Advance spark particles
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var p = _sparks[i];
            p.Life -= dt;
            if (p.Life <= 0f)
            {
                _sparks.RemoveAt(i);
            }
            else
            {
                p.Pos += p.Velocity * dt;
                p.Velocity *= MathF.Exp(-4.2f * dt);
                _sparks[i] = p;
            }
        }

        if (_muzzleFlashLife > 0f)
        {
            _muzzleFlashLife = MathF.Max(0f, _muzzleFlashLife - dt);
        }

        if (_session == null)
        {
            return;
        }

        if (_hasSnapshot)
        {
            DiffSessionForEffects(_session);
        }
        CaptureSnapshot(_session);

        // Emit subtle toxic-dive & flea droplet trails
        _trailEmitAccum += dt;
        if (_trailEmitAccum >= 0.045f)
        {
            _trailEmitAccum = 0f;
            foreach (var seg in _session.Segments)
            {
                if (seg.PoisonedDive)
                {
                    _sparks.Add(new SparkParticle
                    {
                        Pos = new GodotVec2(seg.X + (NextRand01() - 0.5f) * 0.45f, seg.Y + (NextRand01() - 0.5f) * 0.45f),
                        Velocity = new GodotVec2((NextRand01() - 0.5f) * 0.8f, -0.6f - NextRand01() * 0.6f),
                        Size = 0.14f + NextRand01() * 0.10f,
                        Life = 0.28f,
                        MaxLife = 0.28f,
                        Color = _palette.PoisonAccent,
                        IsGlow = true
                    });
                }
            }
            if (_session.Flea != null)
            {
                var flea = _session.Flea;
                _sparks.Add(new SparkParticle
                {
                    Pos = new GodotVec2(flea.X + (NextRand01() - 0.5f) * 0.35f, flea.Y - 0.25f),
                    Velocity = new GodotVec2((NextRand01() - 0.5f) * 0.4f, -1.2f),
                    Size = flea.IsAccelerated ? 0.13f : 0.09f,
                    Life = 0.22f,
                    MaxLife = 0.22f,
                    Color = flea.IsAccelerated ? _palette.Warning : _palette.FleaColor,
                    IsGlow = true
                });
            }
        }
    }

    private void DiffSessionForEffects(CentipedeSession session)
    {
        // 1. Mushroom hit / destruction bursts
        foreach (var (pos, prev) in _prevMushrooms)
        {
            if (!session.Mushrooms.TryGetValue(pos, out var cur))
            {
                SpawnBurst(pos.X, pos.Y, prev.IsPoisoned ? _palette.PoisonAccent : _palette.MushroomCap, 9, 5.2f);
            }
            else if (cur.Hp < prev.Hp)
            {
                SpawnBurst(pos.X, pos.Y, cur.IsPoisoned ? _palette.PoisonAccent : _palette.MushroomCap, 5, 3.8f);
            }
        }

        // 2. Centipede segment destruction bursts
        foreach (var (id, prev) in _prevSegments)
        {
            bool stillPresent = false;
            foreach (var seg in session.Segments)
            {
                if (seg.Id == id)
                {
                    stillPresent = true;
                    break;
                }
            }
            if (!stillPresent)
            {
                var col = prev.PoisonedDive
                    ? _palette.PoisonAccent
                    : (prev.IsHead ? _palette.CentipedeHead : _palette.CentipedeBody);
                SpawnBurst(prev.X, prev.Y, col, prev.IsHead ? 14 : 9, prev.IsHead ? 6.8f : 5.0f);
                if (prev.IsHead)
                {
                    SpawnBurst(prev.X, prev.Y, _palette.ScoreSpecial, 6, 4.2f);
                }
            }
        }

        // 3. Spider / Flea / Scorpion destruction bursts
        if (_prevSpiderPos.HasValue && session.Spider == null)
        {
            var p = _prevSpiderPos.Value;
            if (p.X > 0 && p.X < CentipedeSession.GridWidth - 1)
            {
                SpawnBurst(p.X, p.Y, _palette.SpiderColor, 14, 6.5f);
            }
        }
        if (_prevFleaPos.HasValue && session.Flea == null)
        {
            var p = _prevFleaPos.Value;
            if (p.Y < CentipedeSession.GridHeight - 1)
            {
                SpawnBurst(p.X, p.Y, _palette.FleaColor, 12, 5.8f);
            }
        }
        if (_prevScorpionPos.HasValue && session.Scorpion == null)
        {
            var p = _prevScorpionPos.Value;
            if (p.X > 0 && p.X < CentipedeSession.GridWidth - 1)
            {
                SpawnBurst(p.X, p.Y, _palette.ScorpionColor, 16, 7.0f);
                SpawnBurst(p.X, p.Y, _palette.PoisonAccent, 6, 4.8f);
            }
        }

        // 4. Muzzle flash bloom when new projectile spawns
        foreach (var proj in session.Projectiles)
        {
            if (!_prevProjectileIds.Contains(proj.Id))
            {
                _muzzleFlashPos = new GodotVec2(session.PlayerX, session.PlayerY - 0.56f);
                _muzzleFlashMaxLife = 0.11f;
                _muzzleFlashLife = _muzzleFlashMaxLife;
                break;
            }
        }
    }

    private void CaptureSnapshot(CentipedeSession session)
    {
        _prevMushrooms.Clear();
        foreach (var (pos, m) in session.Mushrooms)
        {
            _prevMushrooms[pos] = new MushroomSnapshot(m.Hp, m.IsPoisoned);
        }

        _prevSegments.Clear();
        foreach (var seg in session.Segments)
        {
            _prevSegments[seg.Id] = new SegmentSnapshot(seg.X, seg.Y, seg.IsHead, seg.PoisonedDive);
        }

        _prevProjectileIds.Clear();
        foreach (var proj in session.Projectiles)
        {
            _prevProjectileIds.Add(proj.Id);
        }

        _prevSpiderPos = session.Spider?.Position;
        _prevFleaPos = session.Flea?.Position;
        _prevScorpionPos = session.Scorpion?.Position;
        _hasSnapshot = true;
    }

    private void SpawnBurst(float gx, float gy, Color color, int count, float speed)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = NextRand01() * MathF.Tau;
            float mag = speed * (0.35f + NextRand01() * 0.85f);
            float life = 0.22f + NextRand01() * 0.24f;
            _sparks.Add(new SparkParticle
            {
                Pos = new GodotVec2(gx, gy),
                Velocity = new GodotVec2(MathF.Cos(angle) * mag, MathF.Sin(angle) * mag),
                Size = 0.08f + NextRand01() * 0.10f,
                Life = life,
                MaxLife = life,
                Color = (i % 3 == 0) ? color.Lightened(0.45f) : color,
                IsGlow = i % 2 == 0
            });
        }
    }

    private float NextRand01()
    {
        uint x = _randState;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _randState = x;
        return (x & 0x00FFFFFFu) / 16777215f;
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (_session == null || !_session.MouseControlEnabled || _cellSize <= 0f)
        {
            return;
        }

        if (@event is InputEventMouseMotion motion)
        {
            float gx = (motion.Position.X - _fieldRect.Position.X) / _cellSize - 0.5f;
            float gy = (motion.Position.Y - _fieldRect.Position.Y) / _cellSize - 0.5f;
            MouseTargetMoved?.Invoke(gx, gy);
        }
        else if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            MouseFireChanged?.Invoke(mb.Pressed);
        }
    }

    public override void _Draw()
    {
        var size = Size;
        bool hc = _palette.Id == GardenPaletteId.HighContrastLowVision;
        DrawRect(new Rect2(GodotVec2.Zero, size), _palette.Background, filled: true);

        const float pad = 16f;
        float availW = Math.Max(120f, size.X - pad * 2f);
        float availH = Math.Max(120f, size.Y - pad * 2f);
        _cellSize = Math.Min(availW / CentipedeSession.GridWidth, availH / CentipedeSession.GridHeight);

        float fieldW = _cellSize * CentipedeSession.GridWidth;
        float fieldH = _cellSize * CentipedeSession.GridHeight;
        float ox = (size.X - fieldW) * 0.5f;
        float oy = (size.Y - fieldH) * 0.5f;
        _fieldRect = new Rect2(ox, oy, fieldW, fieldH);

        // Cached procedural organic garden soil backdrop
        var backdrop = _visuals.GetBackdrop(_palette);
        DrawTextureRect(backdrop, _fieldRect, tile: false);

        DrawGridLines(hc);
        DrawPlayerZoneDivider(hc);

        if (_session != null)
        {
            DrawMushrooms(_session, hc);
            DrawScorpion(_session.Scorpion, hc);
            DrawFlea(_session.Flea, hc);
            DrawCentipede(_session, hc);
            DrawSpider(_session.Spider, hc);
            DrawProjectiles(_session, hc);
            DrawPlayer(_session, hc);
            DrawMuzzleFlash();
            DrawSparks();
            DrawFloatingScores(_session);
        }

        // Crisp framed outer tactical border
        DrawRect(_fieldRect, _palette.Border, filled: false, width: 2f);
        if (!hc)
        {
            DrawRect(new Rect2(_fieldRect.Position - new GodotVec2(2, 2), _fieldRect.Size + new GodotVec2(4, 4)),
                _palette.Accent with { A = 0.14f }, filled: false, width: 2f);
        }
    }

    private void DrawGridLines(bool hc)
    {
        float x0 = _fieldRect.Position.X;
        float y0 = _fieldRect.Position.Y;
        float x1 = x0 + _fieldRect.Size.X;
        float y1 = y0 + _fieldRect.Size.Y;
        var col = hc ? _palette.GridLine : _palette.GridLine with { A = _palette.GridLine.A * 0.55f };

        for (int x = 1; x < CentipedeSession.GridWidth; x++)
        {
            float px = x0 + x * _cellSize;
            DrawLine(new GodotVec2(px, y0), new GodotVec2(px, y1), col, 1f);
        }
        for (int y = 1; y < CentipedeSession.GridHeight; y++)
        {
            float py = y0 + y * _cellSize;
            DrawLine(new GodotVec2(x0, py), new GodotVec2(x1, py), col, 1f);
        }
    }

    private void DrawPlayerZoneDivider(bool hc)
    {
        float divY = _fieldRect.Position.Y + CentipedeSession.PlayerMinY * _cellSize;
        float x0 = _fieldRect.Position.X;
        float x1 = x0 + _fieldRect.Size.X;
        float zoneH = CentipedeSession.PlayerZoneRows * _cellSize;

        if (!hc)
        {
            var tint = new Color(_palette.ZoneDivider.R, _palette.ZoneDivider.G, _palette.ZoneDivider.B, 0.055f);
            DrawRect(new Rect2(x0, divY, _fieldRect.Size.X, zoneH), tint, filled: true);
        }

        float dash = Math.Max(6f, _cellSize * 0.45f);
        float gap = dash * 0.65f;
        for (float px = x0; px < x1; px += dash + gap)
        {
            DrawLine(new GodotVec2(px, divY), new GodotVec2(Math.Min(px + dash, x1), divY), _palette.ZoneDivider, hc ? 2.0f : 1.5f);
        }
    }

    private void DrawGlow(GodotVec2 center, float radius, Color color)
    {
        var tex = _visuals.GetSoftGlow();
        var rect = new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f);
        DrawTextureRect(tex, rect, tile: false, modulate: color);
    }

    private void DrawMushrooms(CentipedeSession session, bool hc)
    {
        float pulse = ReducedMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(_animTime * 6f);

        foreach (var m in session.Mushrooms.Values)
        {
            var c = CellCenter(m.X, m.Y);
            float r = _cellSize * 0.44f;

            var capBase = m.IsPoisoned
                ? _palette.PoisonCap.Lerp(_palette.PoisonAccent, pulse * 0.30f)
                : _palette.MushroomCap;
            var capDark = capBase.Darkened(hc ? 0.16f : 0.36f);
            var capLight = capBase.Lightened(hc ? 0.10f : 0.30f);
            var stemCol = m.IsPoisoned ? _palette.PoisonAccent.Darkened(0.08f) : _palette.MushroomStem;
            var outlineCol = m.IsPoisoned ? _palette.PoisonAccent : _palette.MushroomBorder;

            // Ground contact shadow
            if (!hc)
            {
                DrawEllipse(c + new GodotVec2(0f, r * 0.80f), r * 0.72f, r * 0.24f, new Color(0, 0, 0, 0.44f));
            }

            // Pulsing toxic aura + drifting spores behind poisoned mushrooms
            if (m.IsPoisoned)
            {
                if (!hc)
                {
                    DrawGlow(c + new GodotVec2(0f, -r * 0.10f), r * (1.35f + pulse * 0.30f), _palette.PoisonAccent with { A = 0.28f + pulse * 0.22f });
                }
                if (!ReducedMotion)
                {
                    for (int s = 0; s < 3; s++)
                    {
                        float phase = ((_animTime * 0.8f + m.X * 0.37f + m.Y * 0.19f + s * 0.33f) % 1f);
                        float sx = c.X + MathF.Sin(phase * MathF.Tau + s * 2.1f) * r * 0.65f;
                        float sy = c.Y - r * 0.30f - phase * r * 1.15f;
                        float sr = MathF.Max(1.2f, _cellSize * 0.06f * (1f - phase * 0.5f));
                        DrawCircle(new GodotVec2(sx, sy), sr, _palette.PoisonAccent with { A = (1f - phase) * 0.85f });
                    }
                }
            }

            // Tapered rounded stalk + gill shadow under cap rim
            float stemTopW = r * 0.64f;
            float stemBotW = r * 0.82f;
            var stalkPts = new[]
            {
                c + new GodotVec2(-stemTopW * 0.5f, r * 0.04f),
                c + new GodotVec2(stemTopW * 0.5f, r * 0.04f),
                c + new GodotVec2(stemBotW * 0.5f, r * 0.76f),
                c + new GodotVec2(0f, r * 0.86f),
                c + new GodotVec2(-stemBotW * 0.5f, r * 0.76f)
            };
            DrawColoredPolygon(stalkPts, stemCol);
            // Subtle shaded side on right half of stalk
            var stalkShade = new[]
            {
                c + new GodotVec2(0f, r * 0.04f),
                c + new GodotVec2(stemTopW * 0.5f, r * 0.04f),
                c + new GodotVec2(stemBotW * 0.5f, r * 0.76f),
                c + new GodotVec2(0f, r * 0.86f)
            };
            DrawColoredPolygon(stalkShade, new Color(0, 0, 0, hc ? 0.0f : 0.22f));
            // Gill shadow crescent underneath cap
            DrawEllipse(c + new GodotVec2(0f, r * 0.14f), r * 0.68f, r * 0.20f, new Color(0, 0, 0, hc ? 0.35f : 0.45f));

            // Plump rounded 2.5D mushroom cap dome
            var capPts = BuildDomePolygon(c + new GodotVec2(0f, r * 0.14f), r * 1.02f, r * 1.05f, 14);
            DrawColoredPolygon(capPts, capDark);

            // Inner radial shaded midtone dome
            var midPts = BuildDomePolygon(c + new GodotVec2(-r * 0.04f, r * 0.08f), r * 0.90f, r * 0.92f, 14);
            DrawColoredPolygon(midPts, capBase);

            // Upper-left sunlit highlight dome
            var hiPts = BuildDomePolygon(c + new GodotVec2(-r * 0.16f, -r * 0.10f), r * 0.56f, r * 0.52f, 12);
            DrawColoredPolygon(hiPts, capLight with { A = hc ? 0.35f : 0.65f });

            // Cap underside rim
            DrawLine(c + new GodotVec2(-r * 0.98f, r * 0.14f), c + new GodotVec2(r * 0.98f, r * 0.14f), outlineCol, MathF.Max(1.2f, _cellSize * 0.05f), true);

            // Lighter organic cap spots (or toxic warning badge for poisoned)
            if (m.IsPoisoned)
            {
                float s = r * 0.46f;
                var top = c + new GodotVec2(0f, -s * 1.45f);
                var left = c + new GodotVec2(-s, -s * 0.15f);
                var right = c + new GodotVec2(s, -s * 0.15f);
                DrawColoredPolygon(new[] { top, left, right }, _palette.Background);
                DrawPolyline(new[] { top, left, right, top }, _palette.PoisonAccent, MathF.Max(1.4f, _cellSize * 0.055f), true);
                DrawCircle(c + new GodotVec2(0f, -s * 0.62f), MathF.Max(1.4f, r * 0.16f), _palette.PoisonAccent);
            }
            else
            {
                var spotCol = capLight.Lightened(0.45f) with { A = hc ? 0.9f : 0.78f };
                DrawCircle(c + new GodotVec2(-r * 0.42f, -r * 0.28f), r * 0.16f, spotCol);
                DrawCircle(c + new GodotVec2(r * 0.36f, -r * 0.36f), r * 0.13f, spotCol);
                DrawCircle(c + new GodotVec2(r * 0.04f, -r * 0.64f), r * 0.11f, spotCol);
                DrawCircle(c + new GodotVec2(-r * 0.14f, -r * 0.08f), r * 0.085f, spotCol with { A = spotCol.A * 0.7f });
            }

            // Crisp dome outline
            DrawPolyline(capPts, outlineCol, MathF.Max(1.2f, _cellSize * 0.05f), true);

            // Curved bite notches corresponding to HP (4 intact -> 1 heavily chewed)
            int damage = MushroomState.MaxHp - m.Hp;
            var biteCol = _palette.FieldBackground;
            if (damage >= 1)
            {
                DrawBiteNotch(c + new GodotVec2(-r * 0.72f, r * 0.38f), r * 0.44f, biteCol, capDark);
            }
            if (damage >= 2)
            {
                DrawBiteNotch(c + new GodotVec2(r * 0.72f, r * 0.30f), r * 0.46f, biteCol, capDark);
            }
            if (damage >= 3)
            {
                DrawBiteNotch(c + new GodotVec2(0f, -r * 0.56f), r * 0.52f, biteCol, capDark);
            }
        }
    }

    private void DrawBiteNotch(GodotVec2 center, float radius, Color voidColor, Color rimColor)
    {
        DrawCircle(center, radius * 1.08f, rimColor with { A = 0.85f });
        DrawCircle(center, radius, voidColor);
    }

    private static GodotVec2[] BuildDomePolygon(GodotVec2 baseCenter, float rx, float ry, int segs)
    {
        var pts = new GodotVec2[segs + 1];
        for (int i = 0; i <= segs; i++)
        {
            float a = MathF.PI + (MathF.PI * i / segs);
            pts[i] = new GodotVec2(baseCenter.X + MathF.Cos(a) * rx, baseCenter.Y + MathF.Sin(a) * ry);
        }
        return pts;
    }

    private void DrawCentipede(CentipedeSession session, bool hc)
    {
        float legPhase = ReducedMotion ? 0f : _animTime * 19f;

        // Toxic-dive glow trail behind segments first
        if (!hc)
        {
            foreach (var seg in session.Segments)
            {
                if (!seg.PoisonedDive)
                {
                    continue;
                }
                for (int h = 0; h < Math.Min(seg.History.Count, 5); h++)
                {
                    var hp = seg.History[h];
                    float frac = 1f - (h + 1) / 6f;
                    DrawGlow(CellCenter(hp.X, hp.Y), _cellSize * (0.45f + 0.25f * frac),
                        _palette.PoisonAccent with { A = frac * 0.32f });
                }
            }
        }

        for (int i = session.Segments.Count - 1; i >= 0; i--)
        {
            var seg = session.Segments[i];
            var c = CellCenter(seg.X, seg.Y);
            float r = _cellSize * (seg.IsHead ? 0.45f : 0.40f);
            float dir = seg.DirX >= 0 ? 1f : -1f;

            var bodyCol = seg.PoisonedDive
                ? _palette.PoisonAccent
                : (seg.IsHead ? _palette.CentipedeHead : _palette.CentipedeBody);
            var legCol = seg.PoisonedDive ? _palette.PoisonCap.Lightened(0.2f) : _palette.CentipedeHead.Darkened(0.08f);

            // Ground shadow
            if (!hc)
            {
                DrawEllipse(c + new GodotVec2(0f, r * 0.46f), r * 0.92f, r * 0.48f, new Color(0, 0, 0, 0.38f));
            }

            // Articulated two-joint animated legs (femur + tibia)
            float swing = MathF.Sin(legPhase + i * 1.15f) * _cellSize * 0.12f;
            float legW = MathF.Max(1.8f, _cellSize * 0.085f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int pair = -1; pair <= 1; pair += 2)
                {
                    float yBias = pair * r * 0.26f;
                    float pairSwing = pair * swing * side;
                    var hip = c + new GodotVec2(side * r * 0.62f, yBias);
                    var knee = c + new GodotVec2(side * r * 1.12f, yBias - r * 0.28f + pairSwing * 0.55f);
                    var foot = c + new GodotVec2(side * r * 1.42f, yBias + r * 0.38f + pairSwing);
                    DrawLine(hip, knee, legCol, legW, true);
                    DrawLine(knee, foot, legCol.Lightened(0.18f), legW * 0.78f, true);
                }
            }

            // Toxic aura halo on diving segment
            if (seg.PoisonedDive && !hc)
            {
                DrawGlow(c, r * 1.55f, _palette.PoisonAccent with { A = 0.38f });
            }

            // Glossy shaded carapace sphere
            DrawCircle(c, r, bodyCol.Darkened(hc ? 0.15f : 0.34f));
            DrawCircle(c + new GodotVec2(-r * 0.04f, -r * 0.05f), r * 0.87f, bodyCol);
            DrawCircle(c + new GodotVec2(-r * 0.22f, -r * 0.26f), r * 0.42f, bodyCol.Lightened(0.28f) with { A = hc ? 0.35f : 0.65f });
            // Crisp specular glint dot
            DrawCircle(c + new GodotVec2(-r * 0.28f, -r * 0.32f), MathF.Max(1.2f, r * 0.15f), Colors.White with { A = hc ? 0.7f : 0.86f });
            // Crisp dark chitin outline
            DrawArc(c, r, 0f, MathF.Tau, 20, _palette.Background, MathF.Max(1.4f, _cellSize * 0.058f), true);

            if (seg.IsHead)
            {
                // Snapping curved mandibles at front
                float snap = ReducedMotion ? 0f : (0.5f + 0.5f * MathF.Sin(_animTime * 16f + i)) * 0.24f;
                var jawCol = _palette.ScoreSpecial;
                for (int jawSide = -1; jawSide <= 1; jawSide += 2)
                {
                    var jBase = c + new GodotVec2(dir * r * 0.76f, jawSide * r * 0.42f);
                    var jMid = c + new GodotVec2(dir * r * 1.18f, jawSide * r * (0.48f + snap));
                    var jTip = c + new GodotVec2(dir * r * 1.38f, jawSide * r * (0.14f + snap * 0.4f));
                    DrawLine(jBase, jMid, jawCol, MathF.Max(1.8f, r * 0.18f), true);
                    DrawLine(jMid, jTip, Colors.White, MathF.Max(1.4f, r * 0.12f), true);
                }

                // Glowing fierce eyes with dark socket & bright glint
                float eyeX = dir * r * 0.34f;
                float eyeR = MathF.Max(2.2f, r * 0.23f);
                for (int eyeSide = -1; eyeSide <= 1; eyeSide += 2)
                {
                    var ePos = c + new GodotVec2(eyeX, eyeSide * r * 0.32f);
                    if (!hc)
                    {
                        DrawGlow(ePos, eyeR * 2.1f, _palette.CentipedeEye with { A = 0.50f });
                    }
                    DrawCircle(ePos, eyeR * 1.18f, _palette.Background);
                    DrawCircle(ePos, eyeR, _palette.CentipedeEye);
                    DrawCircle(ePos + new GodotVec2(dir * eyeR * 0.25f, -eyeR * 0.25f), eyeR * 0.36f, Colors.White);
                }

                // Sweeping jointed antennae with glowing bulb tips
                float antWave = ReducedMotion ? 0f : MathF.Sin(_animTime * 11f + i) * r * 0.24f;
                for (int side = -1; side <= 1; side += 2)
                {
                    var a0 = c + new GodotVec2(dir * r * 0.55f, side * r * 0.48f);
                    var a1 = a0 + new GodotVec2(dir * r * 0.44f, side * r * 0.42f + antWave * side * 0.4f);
                    var a2 = a1 + new GodotVec2(dir * r * 0.36f, side * r * 0.20f - antWave * side * 0.6f);
                    DrawLine(a0, a1, bodyCol, MathF.Max(1.4f, _cellSize * 0.065f), true);
                    DrawLine(a1, a2, bodyCol.Lightened(0.28f), MathF.Max(1.2f, _cellSize * 0.05f), true);
                    DrawCircle(a2, MathF.Max(1.6f, r * 0.13f), seg.PoisonedDive ? _palette.PoisonAccent : _palette.ScoreSpecial);
                }
            }
            else
            {
                // Subtle dorsal carapace ridge chevron
                DrawArc(c + new GodotVec2(-dir * r * 0.10f, 0f), r * 0.52f, -0.9f, 0.9f, 8, bodyCol.Darkened(0.28f), MathF.Max(1.2f, _cellSize * 0.045f), true);
            }
        }
    }

    private void DrawSpider(SpiderState? spider, bool hc)
    {
        if (spider == null)
        {
            return;
        }

        float bounce = ReducedMotion ? 0f : MathF.Sin(_animTime * 22f) * _cellSize * 0.09f;
        var c = CellCenter(spider.X, spider.Y) + new GodotVec2(0f, bounce);
        float r = _cellSize * 0.34f;
        float wobble = ReducedMotion ? 0f : MathF.Sin(_animTime * 24f) * _cellSize * 0.15f;

        // Ground shadow remains grounded while body bounces
        if (!hc)
        {
            DrawEllipse(CellCenter(spider.X, spider.Y) + new GodotVec2(0f, r * 0.72f), r * 1.15f, r * 0.40f, new Color(0, 0, 0, 0.40f));
        }

        // 8 bouncing articulated multi-segment legs
        for (int side = -1; side <= 1; side += 2)
        {
            for (int leg = 0; leg < 4; leg++)
            {
                float yOff = (leg - 1.5f) * r * 0.42f;
                float phase = ((leg % 2 == 0) ? 1f : -1f) * wobble;
                var hip = c + new GodotVec2(side * r * 0.46f, yOff * 0.55f);
                var knee = c + new GodotVec2(side * r * 1.20f, yOff - r * 0.62f + phase);
                var foot = c + new GodotVec2(side * r * 1.72f, yOff + r * 0.52f - phase * 0.65f);
                DrawLine(hip, knee, _palette.SpiderColor.Darkened(0.15f), MathF.Max(1.8f, _cellSize * 0.08f), true);
                DrawLine(knee, foot, _palette.SpiderColor.Lightened(0.12f), MathF.Max(1.5f, _cellSize * 0.065f), true);
                DrawCircle(knee, MathF.Max(1.2f, _cellSize * 0.045f), _palette.SpiderColor.Lightened(0.28f));
            }
        }

        // Rear plump abdomen with darker bevel + warning chevron marking
        var abd = c + new GodotVec2(0f, r * 0.26f);
        DrawCircle(abd, r * 0.88f, _palette.SpiderColor.Darkened(0.30f));
        DrawCircle(abd + new GodotVec2(-r * 0.08f, -r * 0.08f), r * 0.74f, _palette.SpiderColor);
        DrawColoredPolygon(new[]
        {
            abd + new GodotVec2(0f, -r * 0.34f),
            abd + new GodotVec2(r * 0.24f, 0f),
            abd + new GodotVec2(0f, r * 0.34f),
            abd + new GodotVec2(-r * 0.24f, 0f)
        }, _palette.ScoreSpecial with { A = hc ? 0.95f : 0.75f });

        // Front cephalothorax head segment
        var head = c + new GodotVec2(0f, -r * 0.48f);
        DrawCircle(head, r * 0.56f, _palette.SpiderColor.Darkened(0.24f));
        DrawCircle(head + new GodotVec2(-r * 0.05f, -r * 0.06f), r * 0.44f, _palette.SpiderColor.Lightened(0.10f));

        // Glowing multiple eyes + tiny fangs
        float eyeR = MathF.Max(1.5f, r * 0.16f);
        DrawCircle(head + new GodotVec2(-r * 0.20f, -r * 0.08f), eyeR, _palette.ScoreSpecial);
        DrawCircle(head + new GodotVec2(r * 0.20f, -r * 0.08f), eyeR, _palette.ScoreSpecial);
        DrawCircle(head + new GodotVec2(-r * 0.36f, r * 0.06f), eyeR * 0.7f, _palette.ScoreSpecial);
        DrawCircle(head + new GodotVec2(r * 0.36f, r * 0.06f), eyeR * 0.7f, _palette.ScoreSpecial);
    }

    private void DrawFlea(FleaState? flea, bool hc)
    {
        if (flea == null)
        {
            return;
        }

        var c = CellCenter(flea.X, flea.Y);
        float r = _cellSize * 0.36f;
        var bodyCol = flea.IsAccelerated ? _palette.Warning : _palette.FleaColor;
        float pulse = ReducedMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(_animTime * 22f);

        // Trailing vertical drop/stream behind falling flea
        if (!hc)
        {
            float streakLen = r * (flea.IsAccelerated ? 2.6f : 1.7f);
            for (int t = 0; t < 3; t++)
            {
                float xo = (t - 1) * r * 0.34f;
                float yo = -r * 0.85f - t * r * 0.15f;
                DrawLine(c + new GodotVec2(xo, yo), c + new GodotVec2(xo, yo - streakLen * (0.6f + 0.25f * pulse)),
                    bodyCol with { A = flea.IsAccelerated ? 0.55f : 0.34f }, MathF.Max(1.4f, _cellSize * 0.06f), true);
            }
            if (flea.IsAccelerated)
            {
                DrawGlow(c, r * 1.6f, _palette.Warning with { A = 0.28f + 0.18f * pulse });
            }
        }

        // Ground drop shadow
        if (!hc)
        {
            DrawEllipse(c + new GodotVec2(0f, r * 0.90f), r * 0.65f, r * 0.20f, new Color(0, 0, 0, 0.36f));
        }

        // Folded spring-loaded jumping legs
        var legCol = bodyCol.Darkened(0.18f);
        float legFlex = ReducedMotion ? 0f : MathF.Sin(_animTime * 18f) * r * 0.14f;
        for (int side = -1; side <= 1; side += 2)
        {
            var hip = c + new GodotVec2(side * r * 0.55f, r * 0.10f);
            var knee = c + new GodotVec2(side * r * 1.18f, -r * 0.22f + legFlex);
            var foot = c + new GodotVec2(side * r * 0.95f, r * 0.88f);
            DrawLine(hip, knee, legCol, MathF.Max(1.8f, _cellSize * 0.08f), true);
            DrawLine(knee, foot, bodyCol, MathF.Max(1.6f, _cellSize * 0.07f), true);
        }

        // Segmented teardrop armored shell
        DrawEllipse(c + new GodotVec2(0f, r * 0.05f), r * 0.84f, r * 0.98f, bodyCol.Darkened(0.30f));
        DrawEllipse(c, r * 0.72f, r * 0.84f, bodyCol);
        // Thorax armor bands
        DrawLine(c + new GodotVec2(-r * 0.62f, r * 0.08f), c + new GodotVec2(r * 0.62f, r * 0.08f), bodyCol.Darkened(0.35f), 1.6f);
        DrawLine(c + new GodotVec2(-r * 0.52f, r * 0.38f), c + new GodotVec2(r * 0.52f, r * 0.38f), bodyCol.Darkened(0.35f), 1.6f);
        // Specular dome highlight
        DrawCircle(c + new GodotVec2(-r * 0.24f, -r * 0.34f), r * 0.22f, Colors.White with { A = hc ? 0.5f : 0.70f });

        // Bright compound eyes + small antennae
        DrawCircle(c + new GodotVec2(-r * 0.38f, -r * 0.38f), r * 0.24f, _palette.Background);
        DrawCircle(c + new GodotVec2(r * 0.38f, -r * 0.38f), r * 0.24f, _palette.Background);
        DrawCircle(c + new GodotVec2(-r * 0.36f, -r * 0.36f), r * 0.12f, Colors.White);
        DrawCircle(c + new GodotVec2(r * 0.36f, -r * 0.36f), r * 0.12f, Colors.White);
    }

    private void DrawScorpion(ScorpionState? scorpion, bool hc)
    {
        if (scorpion == null)
        {
            return;
        }

        var c = CellCenter(scorpion.X, scorpion.Y);
        float dir = scorpion.DirX >= 0 ? 1f : -1f;
        float r = _cellSize * 0.38f;
        var col = _palette.ScorpionColor;
        float legWave = ReducedMotion ? 0f : MathF.Sin(_animTime * 20f) * r * 0.14f;

        // Ground shadow stretched horizontally
        if (!hc)
        {
            DrawEllipse(c + new GodotVec2(0f, r * 0.52f), r * 1.25f, r * 0.34f, new Color(0, 0, 0, 0.42f));
        }

        // Animated walking side legs
        for (int i = -1; i <= 1; i++)
        {
            float xo = i * r * 0.42f;
            float phase = (i % 2 == 0 ? 1f : -1f) * legWave;
            DrawLine(c + new GodotVec2(xo, r * 0.22f), c + new GodotVec2(xo + phase, r * 0.72f), col.Darkened(0.25f), MathF.Max(1.6f, _cellSize * 0.075f), true);
            DrawLine(c + new GodotVec2(xo, -r * 0.22f), c + new GodotVec2(xo - phase, -r * 0.60f), col.Darkened(0.25f), MathF.Max(1.6f, _cellSize * 0.075f), true);
        }

        // Curved segmented stinger tail arcing overhead
        var tailBase = c + new GodotVec2(-dir * r * 0.72f, 0f);
        var tailPts = new[]
        {
            tailBase,
            c + new GodotVec2(-dir * r * 1.08f, -r * 0.26f),
            c + new GodotVec2(-dir * r * 1.18f, -r * 0.76f),
            c + new GodotVec2(-dir * r * 0.88f, -r * 1.12f),
            c + new GodotVec2(-dir * r * 0.44f, -r * 1.12f)
        };
        for (int t = 0; t < tailPts.Length - 1; t++)
        {
            DrawLine(tailPts[t], tailPts[t + 1], col.Darkened(0.22f), MathF.Max(3f, r * 0.36f - t * 0.03f * r), true);
            DrawCircle(tailPts[t], r * (0.24f - t * 0.02f), col.Lightened(0.08f));
        }
        // Venomous glowing stinger barb
        var stingerTip = c + new GodotVec2(-dir * r * 0.14f, -r * 0.90f);
        if (!hc)
        {
            DrawGlow(stingerTip, r * 0.68f, _palette.PoisonAccent with { A = 0.55f });
        }
        DrawLine(tailPts[^1], stingerTip, _palette.PoisonAccent, MathF.Max(2.2f, _cellSize * 0.095f), true);
        DrawCircle(stingerTip, MathF.Max(2f, r * 0.14f), Colors.White);

        // Richly segmented armored carapace body (4 overlapping plates)
        for (int s = 0; s < 4; s++)
        {
            float sx = c.X + dir * (s - 1.5f) * r * 0.44f;
            var segCenter = new GodotVec2(sx, c.Y);
            float segR = r * (0.36f + (s == 2 ? 0.08f : 0f));
            DrawEllipse(segCenter, segR * 0.95f, segR * 0.86f, col.Darkened(0.28f));
            DrawEllipse(segCenter + new GodotVec2(0f, -segR * 0.10f), segR * 0.78f, segR * 0.66f, col.Lightened(s * 0.04f));
        }

        // Front articulated dual pincers
        float pinch = ReducedMotion ? 0f : (0.5f + 0.5f * MathF.Sin(_animTime * 10f)) * r * 0.14f;
        for (int side = -1; side <= 1; side += 2)
        {
            var arm0 = c + new GodotVec2(dir * r * 0.82f, side * r * 0.18f);
            var arm1 = c + new GodotVec2(dir * r * 1.24f, side * r * (0.44f + pinch * 0.3f));
            var claw = c + new GodotVec2(dir * r * 1.58f, side * (r * 0.24f + pinch));
            DrawLine(arm0, arm1, col, MathF.Max(2.2f, _cellSize * 0.095f), true);
            DrawLine(arm1, claw, col.Lightened(0.22f), MathF.Max(2f, _cellSize * 0.085f), true);
        }

        // Glowing front eyes
        DrawCircle(c + new GodotVec2(dir * r * 0.78f, -r * 0.12f), MathF.Max(1.6f, r * 0.13f), _palette.ScoreSpecial);
        DrawCircle(c + new GodotVec2(dir * r * 0.78f, r * 0.12f), MathF.Max(1.6f, r * 0.13f), _palette.ScoreSpecial);
    }

    private void DrawProjectiles(CentipedeSession session, bool hc)
    {
        float pw = Math.Max(3f, _cellSize * 0.13f);
        float ph = _cellSize * 0.72f;
        foreach (var proj in session.Projectiles)
        {
            var c = CellCenter(proj.X, proj.Y);
            if (!hc)
            {
                DrawGlow(c, _cellSize * 0.52f, _palette.ProjectileColor with { A = 0.45f });
            }
            // Outer colored energy bolt
            DrawRect(new Rect2(c.X - pw * 0.8f, c.Y - ph * 0.5f, pw * 1.6f, ph), _palette.ProjectileColor with { A = 0.65f }, true);
            // Hot bright core shaft
            DrawRect(new Rect2(c.X - pw * 0.42f, c.Y - ph * 0.54f, pw * 0.84f, ph * 1.06f), Colors.White, true);
        }
    }

    private void DrawPlayer(CentipedeSession session, bool hc)
    {
        if (session.IsInvulnerable && !ReducedMotion && ((int)(_animTime * 16f) % 2 == 0))
        {
            return;
        }

        var c = CellCenter(session.PlayerX, session.PlayerY);
        float r = _cellSize * 0.46f;
        float thrusterPulse = ReducedMotion ? 0.6f : (0.55f + 0.45f * MathF.Sin(_animTime * 28f));

        // Ground shadow & subtle engine hover glow
        if (!hc)
        {
            DrawEllipse(c + new GodotVec2(0f, r * 0.82f), r * 0.86f, r * 0.24f, new Color(0, 0, 0, 0.42f));
            DrawGlow(c + new GodotVec2(0f, r * 0.88f), r * (0.62f + thrusterPulse * 0.20f), _palette.Accent with { A = 0.42f });
        }

        // Twin rear engine thruster jets
        float jetH = r * (0.28f + 0.22f * thrusterPulse);
        DrawColoredPolygon(new[]
        {
            c + new GodotVec2(-r * 0.44f, r * 0.82f),
            c + new GodotVec2(-r * 0.26f, r * 0.82f),
            c + new GodotVec2(-r * 0.35f, r * 0.82f + jetH)
        }, _palette.ProjectileColor with { A = 0.85f });
        DrawColoredPolygon(new[]
        {
            c + new GodotVec2(r * 0.26f, r * 0.82f),
            c + new GodotVec2(r * 0.44f, r * 0.82f),
            c + new GodotVec2(r * 0.35f, r * 0.82f + jetH)
        }, _palette.ProjectileColor with { A = 0.85f });

        // Swept retro-sci-fi side stabilizer fins
        var finCol = _palette.PlayerColor.Darkened(0.24f);
        var finTrim = _palette.Accent;
        var leftFin = new[]
        {
            c + new GodotVec2(-r * 0.28f, -r * 0.08f),
            c + new GodotVec2(-r * 1.02f, r * 0.48f),
            c + new GodotVec2(-r * 0.86f, r * 0.86f),
            c + new GodotVec2(-r * 0.30f, r * 0.72f)
        };
        var rightFin = new[]
        {
            c + new GodotVec2(r * 0.28f, -r * 0.08f),
            c + new GodotVec2(r * 1.02f, r * 0.48f),
            c + new GodotVec2(r * 0.86f, r * 0.86f),
            c + new GodotVec2(r * 0.30f, r * 0.72f)
        };
        DrawColoredPolygon(leftFin, finCol);
        DrawColoredPolygon(rightFin, finCol);
        DrawLine(c + new GodotVec2(-r * 0.40f, r * 0.08f), c + new GodotVec2(-r * 0.94f, r * 0.52f), finTrim, MathF.Max(1.6f, _cellSize * 0.065f), true);
        DrawLine(c + new GodotVec2(r * 0.40f, r * 0.08f), c + new GodotVec2(r * 0.94f, r * 0.52f), finTrim, MathF.Max(1.6f, _cellSize * 0.065f), true);

        // Armored central fuselage hull
        var hull = new[]
        {
            c + new GodotVec2(0f, -r * 0.92f),
            c + new GodotVec2(r * 0.34f, -r * 0.16f),
            c + new GodotVec2(r * 0.52f, r * 0.68f),
            c + new GodotVec2(r * 0.36f, r * 0.88f),
            c + new GodotVec2(-r * 0.36f, r * 0.88f),
            c + new GodotVec2(-r * 0.52f, r * 0.68f),
            c + new GodotVec2(-r * 0.34f, -r * 0.16f)
        };
        DrawColoredPolygon(hull, _palette.PlayerColor);
        // Subtle shaded right half for 2.5D depth
        if (!hc)
        {
            DrawColoredPolygon(new[]
            {
                c + new GodotVec2(0f, -r * 0.92f),
                c + new GodotVec2(r * 0.34f, -r * 0.16f),
                c + new GodotVec2(r * 0.52f, r * 0.68f),
                c + new GodotVec2(0f, r * 0.88f)
            }, new Color(0, 0, 0, 0.16f));
        }
        DrawPolyline(new[] { hull[0], hull[1], hull[2], hull[3], hull[4], hull[5], hull[6], hull[0] }, _palette.Background, 1.3f, true);

        // Central cannon barrel + glowing rail tip
        float bw = r * 0.28f;
        DrawRect(new Rect2(c.X - bw * 0.5f, c.Y - r * 1.10f, bw, r * 0.70f), _palette.PlayerColor.Lightened(0.10f), true);
        DrawRect(new Rect2(c.X - bw * 0.22f, c.Y - r * 1.06f, bw * 0.44f, r * 0.56f), _palette.ProjectileColor, true);

        // Glowing barrel muzzle orb
        var tip = c + new GodotVec2(0f, -r * 1.06f);
        if (!hc)
        {
            DrawGlow(tip, r * 0.42f, _palette.ProjectileColor with { A = 0.55f });
        }
        DrawCircle(tip, MathF.Max(2f, r * 0.14f), Colors.White);

        // Glowing cockpit core gem
        var core = c + new GodotVec2(0f, r * 0.18f);
        DrawCircle(core, MathF.Max(2.8f, r * 0.28f), _palette.Background);
        DrawCircle(core, MathF.Max(2.2f, r * 0.22f), _palette.Accent);
        DrawCircle(core + new GodotVec2(-r * 0.06f, -r * 0.06f), MathF.Max(1.0f, r * 0.08f), Colors.White);
    }

    private void DrawMuzzleFlash()
    {
        if (_muzzleFlashLife <= 0f)
        {
            return;
        }
        float t = Mathf.Clamp(_muzzleFlashLife / MathF.Max(0.01f, _muzzleFlashMaxLife), 0f, 1f);
        var pos = CellCenter(_muzzleFlashPos.X, _muzzleFlashPos.Y);
        float radius = _cellSize * (0.45f + (1f - t) * 0.75f);
        DrawGlow(pos, radius, _palette.ProjectileColor with { A = t * 0.90f });
        DrawCircle(pos, _cellSize * 0.18f * t, Colors.White with { A = t });
    }

    private void DrawSparks()
    {
        foreach (var p in _sparks)
        {
            float t = Mathf.Clamp(p.Life / MathF.Max(0.01f, p.MaxLife), 0f, 1f);
            var pos = CellCenter(p.Pos.X, p.Pos.Y);
            float sz = MathF.Max(1.4f, p.Size * _cellSize * (0.55f + 0.45f * t));
            if (p.IsGlow && _palette.Id != GardenPaletteId.HighContrastLowVision)
            {
                DrawGlow(pos, sz * 2.4f, p.Color with { A = t * 0.55f });
            }
            DrawCircle(pos, sz, p.Color with { A = t * 0.95f });
        }
    }

    private void DrawFloatingScores(CentipedeSession session)
    {
        var font = ThemeDB.FallbackFont;
        int fontSize = Math.Max(11, (int)(_cellSize * 0.54f));
        foreach (var fs in session.FloatingScores)
        {
            float alpha = Mathf.Clamp(fs.RemainingSeconds / Math.Max(0.1f, fs.TotalSeconds), 0f, 1f);
            var baseCol = fs.IsSpecial ? _palette.ScoreSpecial : _palette.ScorePopup;
            var col = new Color(baseCol.R, baseCol.G, baseCol.B, alpha);
            var shadowCol = new Color(0f, 0f, 0f, alpha * 0.85f);
            var pos = CellCenter(fs.X, fs.Y) + new GodotVec2(-fontSize, 0f);
            DrawString(font, pos + new GodotVec2(1.5f, 1.5f), fs.Text, HorizontalAlignment.Left, -1, fontSize, shadowCol);
            DrawString(font, pos, fs.Text, HorizontalAlignment.Left, -1, fontSize, col);
        }
    }

    private void DrawEllipse(GodotVec2 center, float rx, float ry, Color color)
    {
        const int segs = 16;
        var pts = new GodotVec2[segs];
        for (int i = 0; i < segs; i++)
        {
            float a = i * MathF.Tau / segs;
            pts[i] = new GodotVec2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }
        DrawColoredPolygon(pts, color);
    }

    private GodotVec2 CellCenter(float gx, float gy)
    {
        return new GodotVec2(
            _fieldRect.Position.X + (gx + 0.5f) * _cellSize,
            _fieldRect.Position.Y + (gy + 0.5f) * _cellSize);
    }
}
