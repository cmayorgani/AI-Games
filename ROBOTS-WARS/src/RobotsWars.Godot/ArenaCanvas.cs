using System;
using Godot;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RobotsWars.GodotUi;

public partial class ArenaCanvas : Control
{
    private RobotsSession? _session;
    private GamePalette _palette = GameTheme.CyberCyan;
    private double _animTime;
    private GodotVec2 _cellSize = new(40, 40);
    private GodotVec2 _origin = GodotVec2.Zero;
    private GodotVec2 _mouseLocalPos = new(-100, -100);
    private bool _mouseInside;

    public bool ReducedMotion { get; set; }
    public bool MouseAimEnabled { get; set; }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Pass;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => _mouseInside = true;
        MouseExited += () => _mouseInside = false;
    }

    public void AttachSession(RobotsSession session)
    {
        _session = session;
        QueueRedraw();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void AdvanceVisualClock(double dt)
    {
        if (!ReducedMotion)
        {
            _animTime += dt;
        }
        QueueRedraw();
    }

    public Vec2? GetMouseAimWorldDirection()
    {
        if (_session == null || !_mouseInside)
        {
            return null;
        }
        var local = GetLocalMousePosition();
        _mouseLocalPos = local;
        var world = new Vec2(
            (local.X - _origin.X) / Math.Max(1.0, _cellSize.X),
            (local.Y - _origin.Y) / Math.Max(1.0, _cellSize.Y));
        var dir = world - _session.Player.Position;
        return dir.LengthSquared > 1e-4 ? dir.Normalized() : null;
    }

    public override void _Draw()
    {
        var rect = new Rect2(GodotVec2.Zero, Size);
        DrawRect(rect, _palette.Background);

        if (_session == null)
        {
            return;
        }

        float scaleX = Size.X / ArenaMap.GridWidth;
        float scaleY = Size.Y / ArenaMap.GridHeight;
        float cell = MathF.Max(8f, MathF.Min(scaleX, scaleY));
        _cellSize = new GodotVec2(cell, cell);
        float boardW = cell * ArenaMap.GridWidth;
        float boardH = cell * ArenaMap.GridHeight;
        _origin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        DrawFloorAndGrid(cell);
        DrawElectricHazards(cell);
        DrawWallsAndBarriers(cell);
        DrawGates(cell);
        DrawPickups(cell);
        DrawTelegraphs(cell);
        DrawEnemies(cell);
        DrawPlayer(cell);
        DrawBullets(cell);
        DrawExplosions(cell);

        if (MouseAimEnabled && _mouseInside && _session.State == GameState.Running)
        {
            DrawReticle(GetLocalMousePosition(), cell * 0.42f);
        }
    }

    private GodotVec2 ToScreen(Vec2 world) =>
        new(_origin.X + (float)world.X * _cellSize.X, _origin.Y + (float)world.Y * _cellSize.Y);

    private void DrawFloorAndGrid(float cell)
    {
        for (int y = 0; y < ArenaMap.GridHeight; y++)
        {
            for (int x = 0; x < ArenaMap.GridWidth; x++)
            {
                var r = new Rect2(_origin.X + x * cell, _origin.Y + y * cell, cell, cell);
                var floorColor = ((x + y) & 1) == 0 ? _palette.FloorA : _palette.FloorB;
                DrawRect(r, floorColor);
            }
        }

        // Cuadrícula sutil
        for (int x = 0; x <= ArenaMap.GridWidth; x++)
        {
            float px = _origin.X + x * cell;
            DrawLine(new GodotVec2(px, _origin.Y), new GodotVec2(px, _origin.Y + ArenaMap.GridHeight * cell), _palette.GridLine, 1f);
        }
        for (int y = 0; y <= ArenaMap.GridHeight; y++)
        {
            float py = _origin.Y + y * cell;
            DrawLine(new GodotVec2(_origin.X, py), new GodotVec2(_origin.X + ArenaMap.GridWidth * cell, py), _palette.GridLine, 1f);
        }
    }

    private void DrawElectricHazards(float cell)
    {
        if (_session == null)
        {
            return;
        }
        float pulse = ReducedMotion ? 0.5f : (0.5f + 0.5f * MathF.Sin((float)_animTime * 8f));
        foreach (var tile in _session.Map.ElectricTiles)
        {
            var r = new Rect2(_origin.X + tile.X * cell + 2, _origin.Y + tile.Y * cell + 2, cell - 4, cell - 4);
            var fill = new Color(_palette.ElectricGlow, 0.14f + 0.18f * pulse);
            var edge = new Color(_palette.ElectricGlow, 0.55f + 0.35f * pulse);
            DrawRect(r, fill, filled: true);
            DrawRect(r, edge, filled: false, width: 1.8f);

            // Chispas diagonales de peligro eléctrico
            var c = r.GetCenter();
            float s = cell * 0.24f;
            DrawLine(c + new GodotVec2(-s, -s * 0.4f), c + new GodotVec2(0, s * 0.1f), edge, 1.8f);
            DrawLine(c + new GodotVec2(0, s * 0.1f), c + new GodotVec2(-s * 0.25f, s * 0.35f), edge, 1.8f);
            DrawLine(c + new GodotVec2(-s * 0.25f, s * 0.35f), c + new GodotVec2(s, -s * 0.2f), edge, 1.8f);
        }
    }

    private void DrawWallsAndBarriers(float cell)
    {
        if (_session == null)
        {
            return;
        }
        var map = _session.Map;
        for (int y = 0; y < ArenaMap.GridHeight; y++)
        {
            for (int x = 0; x < ArenaMap.GridWidth; x++)
            {
                var cellType = map.GetCell(x, y);
                var r = new Rect2(_origin.X + x * cell, _origin.Y + y * cell, cell, cell);
                if (cellType == CellType.Wall)
                {
                    DrawRect(r, _palette.WallFill, filled: true);
                    DrawRect(r.Grow(-1.5f), _palette.WallBorder, filled: false, width: 1.5f);
                }
                else if (cellType == CellType.Barrier)
                {
                    var state = map.GetBarrier(x, y);
                    int cracks = state?.CrackLevel ?? 0;
                    var fill = cracks switch
                    {
                        1 => _palette.BarrierFill.Darkened(0.15f),
                        2 => _palette.BarrierFill.Darkened(0.32f),
                        _ => _palette.BarrierFill
                    };
                    DrawRect(r.Grow(-1f), fill, filled: true);
                    DrawRect(r.Grow(-2f), _palette.BarrierEdge, filled: false, width: 2f);

                    if (cracks >= 1)
                    {
                        var crackColor = new Color(_palette.Warning, cracks == 2 ? 0.95f : 0.72f);
                        var p0 = r.Position + new GodotVec2(cell * 0.22f, cell * 0.16f);
                        var p1 = r.Position + new GodotVec2(cell * 0.48f, cell * 0.50f);
                        var p2 = r.Position + new GodotVec2(cell * 0.78f, cell * 0.80f);
                        DrawLine(p0, p1, crackColor, 2f);
                        DrawLine(p1, p2, crackColor, 2f);
                        if (cracks >= 2)
                        {
                            var q0 = r.Position + new GodotVec2(cell * 0.80f, cell * 0.22f);
                            var q1 = r.Position + new GodotVec2(cell * 0.20f, cell * 0.78f);
                            DrawLine(q0, p1, crackColor, 2f);
                            DrawLine(p1, q1, crackColor, 2f);
                        }
                    }
                }
            }
        }
    }

    private void DrawGates(float cell)
    {
        if (_session == null)
        {
            return;
        }
        bool open = _session.ExitsOpen;
        float pulse = ReducedMotion ? 0.75f : (0.55f + 0.45f * MathF.Sin((float)_animTime * 4.5f));
        var color = open ? _palette.GateOpen : _palette.GateLocked;
        var fill = new Color(color, open ? 0.10f + 0.12f * pulse : 0.26f);

        // Norte y Sur
        float hx = _origin.X + ArenaMap.HorizontalExitStart * cell;
        float hw = ArenaMap.ExitWidth * cell;
        DrawGateBar(new Rect2(hx, _origin.Y, hw, cell), color, fill, open, new GodotVec2(0, -1), cell);
        DrawGateBar(new Rect2(hx, _origin.Y + (ArenaMap.GridHeight - 1) * cell, hw, cell), color, fill, open, new GodotVec2(0, 1), cell);

        // Oeste y Este
        float vy = _origin.Y + ArenaMap.VerticalExitStart * cell;
        float vh = ArenaMap.ExitWidth * cell;
        DrawGateBar(new Rect2(_origin.X, vy, cell, vh), color, fill, open, new GodotVec2(-1, 0), cell);
        DrawGateBar(new Rect2(_origin.X + (ArenaMap.GridWidth - 1) * cell, vy, cell, vh), color, fill, open, new GodotVec2(1, 0), cell);
    }

    private void DrawGateBar(Rect2 r, Color color, Color fill, bool open, GodotVec2 arrowDir, float cell)
    {
        DrawRect(r, fill, filled: true);
        if (!open)
        {
            DrawRect(r.Grow(-2), color, filled: false, width: 2.2f);
            bool horiz = MathF.Abs(arrowDir.Y) > 0.5f;
            int bars = 5;
            for (int i = 1; i < bars; i++)
            {
                if (horiz)
                {
                    float bx = r.Position.X + r.Size.X * (i / (float)bars);
                    DrawLine(new GodotVec2(bx, r.Position.Y + 4), new GodotVec2(bx, r.End.Y - 4), color, 2f);
                }
                else
                {
                    float by = r.Position.Y + r.Size.Y * (i / (float)bars);
                    DrawLine(new GodotVec2(r.Position.X + 4, by), new GodotVec2(r.End.X - 4, by), color, 2f);
                }
            }
            return;
        }

        // Flecha direccional animada en compuerta abierta
        float bob = ReducedMotion ? 0f : MathF.Sin((float)_animTime * 5f) * (cell * 0.08f);
        var center = r.GetCenter() + arrowDir * bob;
        var perp = new GodotVec2(-arrowDir.Y, arrowDir.X);
        float tip = cell * 0.28f;
        float wing = cell * 0.30f;
        var pts = new[]
        {
            center + arrowDir * tip,
            center - arrowDir * (tip * 0.65f) + perp * wing,
            center - arrowDir * (tip * 0.65f) - perp * wing
        };
        DrawColoredPolygon(pts, new Color(color, 0.85f));
    }

    private void DrawPickups(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var p in _session.Pickups)
        {
            var c = ToScreen(p.Position);
            float pulse = ReducedMotion ? 1f : (0.9f + 0.14f * MathF.Sin((float)p.PulsePhase));
            float r = cell * 0.30f * pulse;

            Color col = p.Kind switch
            {
                PickupKind.Reparacion => new Color("#22C55E"),
                PickupKind.PulsoEmp => _palette.SecondaryAccent,
                _ => _palette.Warning
            };

            DrawCircle(c, r, new Color(col, 0.22f));
            DrawArc(c, r, 0, Mathf.Tau, 16, col, 2f);

            if (p.Kind == PickupKind.Reparacion)
            {
                DrawLine(c + new GodotVec2(-r * 0.55f, 0), c + new GodotVec2(r * 0.55f, 0), col, 3f);
                DrawLine(c + new GodotVec2(0, -r * 0.55f), c + new GodotVec2(0, r * 0.55f), col, 3f);
            }
            else if (p.Kind == PickupKind.PulsoEmp)
            {
                DrawArc(c, r * 0.52f, 0, Mathf.Tau, 12, col, 2f);
                DrawCircle(c, r * 0.18f, col);
            }
            else
            {
                DrawRect(new Rect2(c.X - r * 0.45f, c.Y - r * 0.26f, r * 0.9f, r * 0.52f), col, filled: true);
            }
        }
    }

    private void DrawTelegraphs(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var e in _session.Enemies)
        {
            if (e.Kind != EnemyKind.Sniper || !e.IsTelegraphing)
            {
                continue;
            }
            var from = ToScreen(e.Position);
            var dir = (e.TelegraphTarget - e.Position).Normalized();
            if (dir.LengthSquared <= 1e-6)
            {
                continue;
            }
            var to = ToScreen(e.Position + dir * 24.0);
            float progress = 1.0f - (float)(e.TelegraphTimer / Math.Max(0.01, e.TelegraphDuration));
            var laserColor = new Color(_palette.EnemySniper, 0.45f + 0.50f * progress);
            DrawDashedLine(from, to, laserColor, width: 1.8f + progress * 2.0f, dash: cell * 0.35f);
            DrawCircle(ToScreen(e.TelegraphTarget), cell * (0.28f * (1.2f - progress * 0.4f)), new Color(laserColor, 0.35f));
        }
    }

    private void DrawPlayer(float cell)
    {
        if (_session == null)
        {
            return;
        }
        var p = _session.Player;
        var center = ToScreen(p.Position);
        float r = (float)p.Radius * cell;

        bool blinkDim = !ReducedMotion && p.InvulnerableTimer > 0 && ((int)(_animTime * 14) % 2 == 0);
        Color hull = blinkDim ? new Color(_palette.PlayerHull, 0.50f) : _palette.PlayerHull;
        Color trim = blinkDim ? new Color(_palette.PlayerTrim, 0.55f) : _palette.PlayerTrim;

        // Anillo de escudo rotatorio discontinuo
        if (_session.RulesMode == CombatRulesMode.Tactico && p.ShieldActive)
        {
            float baseAngle = ReducedMotion ? 0f : (float)_animTime * 2.2f;
            int segs = 6;
            float span = Mathf.Tau / segs * 0.62f;
            for (int i = 0; i < segs; i++)
            {
                float a0 = baseAngle + i * (Mathf.Tau / segs);
                DrawArc(center, r * 1.38f, a0, a0 + span, 8, _palette.ShieldColor, 2.2f);
            }
        }

        // Estela de Dash
        if (p.IsDashing)
        {
            var tail = ToScreen(p.Position - p.DashDir * 0.9);
            DrawLine(tail, center, new Color(_palette.SecondaryAccent, 0.65f), r * 1.1f);
        }

        DrawArticulatedMech(center, r, p.AimDir, p.AnimPhase, hull, trim, isPlayer: true);
    }

    private void DrawEnemies(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var e in _session.Enemies)
        {
            var c = ToScreen(e.Position);
            float r = (float)e.Radius * cell;

            if (e.IsStunned)
            {
                DrawArc(c, r * 1.25f, 0, Mathf.Tau, 16, _palette.SecondaryAccent, 2f);
            }

            switch (e.Kind)
            {
                case EnemyKind.Scout:
                    DrawScout(c, r, e.Facing, e.AnimPhase);
                    break;
                case EnemyKind.Trooper:
                    DrawArticulatedMech(c, r, e.Facing, e.AnimPhase, _palette.EnemyTrooper, _palette.Warning, isPlayer: false);
                    break;
                case EnemyKind.Heavy:
                    DrawHeavy(c, r, e.Facing, e.AnimPhase);
                    break;
                case EnemyKind.Sniper:
                    DrawSniper(c, r, e.Facing);
                    break;
                case EnemyKind.EmpDrone:
                    DrawEmpDrone(c, r, e.AnimPhase);
                    break;
                case EnemyKind.SectorBoss:
                    DrawSectorBoss(c, r, e);
                    break;
            }

            // Barra de HP si ha recibido daño o es jefe
            if (e.Hp < e.MaxHp || e.IsBoss)
            {
                float bw = r * (e.IsBoss ? 2.4f : 1.7f);
                float bh = e.IsBoss ? 6f : 4f;
                var barRect = new Rect2(c.X - bw * 0.5f, c.Y - r - bh - 5f, bw, bh);
                DrawRect(barRect, new Color(0, 0, 0, 0.72f), filled: true);
                float ratio = Math.Clamp((float)e.Hp / Math.Max(1, e.MaxHp), 0f, 1f);
                DrawRect(new Rect2(barRect.Position, new GodotVec2(bw * ratio, bh)), e.IsBoss ? _palette.EnemyBoss : _palette.Danger, filled: true);
            }
        }
    }

    private void DrawArticulatedMech(GodotVec2 c, float r, Vec2 aim, double animPhase, Color hull, Color trim, bool isPlayer)
    {
        float swing = ReducedMotion ? 0f : MathF.Sin((float)animPhase) * r * 0.28f;
        // Piernas articuladas
        DrawRect(new Rect2(c.X - r * 0.62f, c.Y + r * 0.22f + swing, r * 0.36f, r * 0.62f), hull.Darkened(0.28f), filled: true);
        DrawRect(new Rect2(c.X + r * 0.26f, c.Y + r * 0.22f - swing, r * 0.36f, r * 0.62f), hull.Darkened(0.28f), filled: true);
        // Brazos
        DrawRect(new Rect2(c.X - r * 0.96f, c.Y - r * 0.28f - swing * 0.6f, r * 0.32f, r * 0.68f), hull.Darkened(0.16f), filled: true);
        DrawRect(new Rect2(c.X + r * 0.64f, c.Y - r * 0.28f + swing * 0.6f, r * 0.32f, r * 0.68f), hull.Darkened(0.16f), filled: true);
        // Torso
        var torso = new Rect2(c.X - r * 0.62f, c.Y - r * 0.56f, r * 1.24f, r * 1.05f);
        DrawRect(torso, hull, filled: true);
        DrawRect(torso, trim, filled: false, width: isPlayer ? 2.2f : 1.5f);
        // Cabeza + visor
        DrawCircle(new GodotVec2(c.X, c.Y - r * 0.42f), r * 0.42f, hull.Lightened(0.10f));
        var visorColor = isPlayer ? _palette.Background : _palette.Warning;
        DrawRect(new Rect2(c.X - r * 0.28f, c.Y - r * 0.54f, r * 0.56f, r * 0.20f), visorColor, filled: true);
        // Cañón orientado hacia la dirección de disparo
        var gunDir = new GodotVec2((float)aim.X, (float)aim.Y);
        if (gunDir.LengthSquared() > 1e-4f)
        {
            gunDir = gunDir.Normalized();
            DrawLine(c, c + gunDir * (r * 1.28f), trim, 3.8f);
        }
    }

    private void DrawScout(GodotVec2 c, float r, Vec2 facing, double animPhase)
    {
        var dir = new GodotVec2((float)facing.X, (float)facing.Y).Normalized();
        var perp = new GodotVec2(-dir.Y, dir.X);
        float bob = ReducedMotion ? 0f : MathF.Sin((float)animPhase * 1.4f) * r * 0.14f;
        var pts = new[]
        {
            c + dir * (r * 1.15f + bob),
            c - dir * (r * 0.72f) + perp * (r * 0.90f),
            c - dir * (r * 0.35f),
            c - dir * (r * 0.72f) - perp * (r * 0.90f)
        };
        DrawColoredPolygon(pts, _palette.EnemyScout);
        DrawCircle(c + dir * (r * 0.2f), r * 0.24f, _palette.Warning);
    }

    private void DrawHeavy(GodotVec2 c, float r, Vec2 facing, double animPhase)
    {
        float tread = ReducedMotion ? 0f : MathF.Sin((float)animPhase) * r * 0.10f;
        // Orugas laterales
        DrawRect(new Rect2(c.X - r * 1.05f, c.Y - r * 0.78f + tread, r * 0.42f, r * 1.56f), _palette.WallFill, filled: true);
        DrawRect(new Rect2(c.X + r * 0.63f, c.Y - r * 0.78f - tread, r * 0.42f, r * 1.56f), _palette.WallFill, filled: true);
        // Casco blindado
        var body = new Rect2(c.X - r * 0.74f, c.Y - r * 0.72f, r * 1.48f, r * 1.44f);
        DrawRect(body, _palette.EnemyHeavy, filled: true);
        DrawRect(body, _palette.Warning, filled: false, width: 2.2f);
        var dir = new GodotVec2((float)facing.X, (float)facing.Y).Normalized();
        var perp = new GodotVec2(-dir.Y, dir.X);
        DrawLine(c + perp * (r * 0.22f), c + perp * (r * 0.22f) + dir * (r * 1.25f), _palette.TextPrimary, 4f);
        DrawLine(c - perp * (r * 0.22f), c - perp * (r * 0.22f) + dir * (r * 1.25f), _palette.TextPrimary, 4f);
    }

    private void DrawSniper(GodotVec2 c, float r, Vec2 facing)
    {
        var body = new Rect2(c.X - r * 0.52f, c.Y - r * 0.68f, r * 1.04f, r * 1.36f);
        DrawRect(body, _palette.EnemySniper, filled: true);
        DrawCircle(c, r * 0.34f, _palette.Background);
        DrawCircle(c, r * 0.16f, _palette.EnemySniper.Lightened(0.4f));
        var dir = new GodotVec2((float)facing.X, (float)facing.Y).Normalized();
        DrawLine(c, c + dir * (r * 1.65f), _palette.TextPrimary, 2.8f);
    }

    private void DrawEmpDrone(GodotVec2 c, float r, double animPhase)
    {
        float spin = ReducedMotion ? 0f : (float)_animTime * 4.0f + (float)animPhase * 0.2f;
        DrawCircle(c, r * 0.72f, _palette.EnemyEmp.Darkened(0.25f));
        DrawArc(c, r * 0.92f, spin, spin + Mathf.Pi * 0.7f, 10, _palette.EnemyEmp, 2.6f);
        DrawArc(c, r * 0.92f, spin + Mathf.Pi, spin + Mathf.Pi * 1.7f, 10, _palette.EnemyEmp, 2.6f);
        DrawCircle(c, r * 0.32f, _palette.TextPrimary);
    }

    private void DrawSectorBoss(GodotVec2 c, float r, Enemy boss)
    {
        // Chasis octogonal pesado
        var pts = new GodotVec2[8];
        for (int i = 0; i < 8; i++)
        {
            float a = i * (Mathf.Tau / 8f) + Mathf.Pi / 8f;
            pts[i] = c + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * r;
        }
        DrawColoredPolygon(pts, _palette.EnemyBoss);
        DrawPolyline(pts, _palette.Warning, 3f);
        DrawLine(pts[7], pts[0], _palette.Warning, 3f);

        // Torretas orbitales destructibles
        if (boss.TurretsActive)
        {
            var tDir = new GodotVec2(MathF.Cos((float)boss.TurretAngle), MathF.Sin((float)boss.TurretAngle));
            DrawCircle(c + tDir * (r * 0.88f), r * 0.28f, _palette.Warning);
            DrawCircle(c - tDir * (r * 0.88f), r * 0.28f, _palette.Warning);
        }

        // Núcleo central
        float corePulse = ReducedMotion ? 0.42f : (0.38f + 0.08f * MathF.Sin((float)_animTime * 6f));
        DrawCircle(c, r * corePulse, _palette.TextPrimary);
        DrawCircle(c, r * 0.20f, _palette.Warning);
    }

    private void DrawBullets(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var b in _session.Bullets)
        {
            var c = ToScreen(b.Position);
            float r = MathF.Max(3f, (float)b.Radius * cell);
            if (b.Weapon == WeaponKind.LaserPerforante && b.FromPlayer)
            {
                var dir = new GodotVec2((float)b.Velocity.X, (float)b.Velocity.Y).Normalized();
                DrawLine(c - dir * (cell * 0.55f), c + dir * (cell * 0.35f), _palette.PrimaryAccent, r * 1.4f);
                DrawLine(c - dir * (cell * 0.45f), c + dir * (cell * 0.25f), Colors.White, r * 0.6f);
            }
            else
            {
                var col = b.FromPlayer
                    ? _palette.BulletPlayer
                    : (b.Weapon == WeaponKind.PulsoEmp ? _palette.EnemyEmp : _palette.BulletEnemy);
                DrawCircle(c, r, col);
                DrawCircle(c, r * 0.45f, Colors.White);
            }
        }
    }

    private void DrawExplosions(float cell)
    {
        if (_session == null)
        {
            return;
        }
        foreach (var ex in _session.Explosions)
        {
            var c = ToScreen(ex.Position);
            float t = (float)ex.Progress;
            float maxR = (float)ex.MaxRadius * cell;
            float alpha = 1.0f - t;
            Color col = ex.IsEmp
                ? _palette.SecondaryAccent
                : (ex.ColorHint == "cyan" ? _palette.PrimaryAccent : (ex.ColorHint == "yellow" ? _palette.Warning : _palette.EnemyHeavy));

            DrawArc(c, maxR * (0.25f + 0.75f * t), 0, Mathf.Tau, 24, new Color(col, alpha), ex.IsEmp ? 3.5f : 2.5f);
            if (!ex.IsEmp)
            {
                DrawCircle(c, maxR * 0.48f * (1f - t), new Color(col, alpha * 0.45f));
            }
        }
    }

    private void DrawReticle(GodotVec2 pos, float r)
    {
        var col = new Color(_palette.PrimaryAccent, 0.85f);
        DrawArc(pos, r, 0, Mathf.Tau, 16, col, 1.5f);
        DrawLine(pos + new GodotVec2(-r * 1.4f, 0), pos + new GodotVec2(-r * 0.45f, 0), col, 1.5f);
        DrawLine(pos + new GodotVec2(r * 0.45f, 0), pos + new GodotVec2(r * 1.4f, 0), col, 1.5f);
        DrawLine(pos + new GodotVec2(0, -r * 1.4f), pos + new GodotVec2(0, -r * 0.45f), col, 1.5f);
        DrawLine(pos + new GodotVec2(0, r * 0.45f), pos + new GodotVec2(0, r * 1.4f), col, 1.5f);
    }
}
