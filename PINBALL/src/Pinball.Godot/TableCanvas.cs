using System;
using System.Collections.Generic;
using Godot;
using Pinball.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Pinball.GodotUi;

/// <summary>
/// Renderizador vectorial 2D de la mesa de Pinball centrado en el viewport,
/// con texturas procedurales lacadas por temática, halos LED radiales,
/// rieles cromados con sombra, bumpers/flippers esculpidos, bola cromada,
/// partículas de chispa y control opcional por clic/toque.
/// </summary>
public partial class TableCanvas : Control
{
    private readonly struct SparkParticle
    {
        public GodotVec2 Pos { get; init; }
        public GodotVec2 Vel { get; init; }
        public Color Color { get; init; }
        public float Age { get; init; }
        public float Life { get; init; }
        public float Size { get; init; }
    }

    private readonly struct ShockwaveRing
    {
        public GodotVec2 Pos { get; init; }
        public float StartRadius { get; init; }
        public float EndRadius { get; init; }
        public Color Color { get; init; }
        public float Age { get; init; }
        public float Life { get; init; }
    }

    private const int MaxSparks = 96;
    private const int MaxShockwaves = 16;

    private readonly TableVisuals _visuals = new();
    private readonly Random _fxRng = new(1985);
    private readonly List<SparkParticle> _sparks = new(MaxSparks);
    private readonly List<ShockwaveRing> _shockwaves = new(MaxShockwaves);

    private double[] _prevBumperFlash = Array.Empty<double>();
    private double[] _prevSlingFlash = Array.Empty<double>();
    private double[] _prevTargetFlash = Array.Empty<double>();
    private double[] _prevRolloverFlash = Array.Empty<double>();
    private double _prevKickbackFlash;

    private PinballSession? _session;
    private PinballPalette _palette = GameTheme.NeonArcade1985;
    private double _pulseTime;
    private bool _mouseLeftHeld;
    private bool _mouseRightHeld;
    private bool _reducedMotion;

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            if (value)
            {
                _sparks.Clear();
                _shockwaves.Clear();
            }
        }
    }

    public event Action<bool>? MouseLeftFlipper;
    public event Action<bool>? MouseRightFlipper;

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        ClipContents = true;
        FocusMode = FocusModeEnum.None;
    }

    public void BindSession(PinballSession? session)
    {
        _session = session;
        _sparks.Clear();
        _shockwaves.Clear();
        SyncFlashTrackers(spawnEffects: false);
        QueueRedraw();
    }

    public void ApplyPalette(PinballPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        float dt = (float)Math.Clamp(delta, 0.0, 0.05);
        _pulseTime += delta;

        if (_session != null)
        {
            SyncFlashTrackers(spawnEffects: !_reducedMotion && !_session.IsPaused);
        }

        if (!_reducedMotion)
        {
            UpdateFx(dt);
        }
        else if (_sparks.Count > 0 || _shockwaves.Count > 0)
        {
            _sparks.Clear();
            _shockwaves.Clear();
        }

        QueueRedraw();
    }

    private void SyncFlashTrackers(bool spawnEffects)
    {
        if (_session == null)
        {
            _prevBumperFlash = Array.Empty<double>();
            _prevSlingFlash = Array.Empty<double>();
            _prevTargetFlash = Array.Empty<double>();
            _prevRolloverFlash = Array.Empty<double>();
            _prevKickbackFlash = 0.0;
            return;
        }

        // Bumpers
        if (_prevBumperFlash.Length != _session.Bumpers.Count)
        {
            _prevBumperFlash = new double[_session.Bumpers.Count];
            for (int i = 0; i < _session.Bumpers.Count; i++)
                _prevBumperFlash[i] = _session.Bumpers[i].FlashTimer;
        }
        else
        {
            for (int i = 0; i < _session.Bumpers.Count; i++)
            {
                var b = _session.Bumpers[i];
                if (spawnEffects && b.FlashTimer > _prevBumperFlash[i] + 0.01)
                {
                    var pos = new GodotVec2((float)b.Position.X, (float)b.Position.Y);
                    SpawnSparks(pos, 12, 160f, 340f, _palette.BumperLit, _palette.BallHighlight, (float)b.Radius * 0.92f);
                    SpawnShockwave(pos, (float)b.Radius * 0.95f, (float)b.Radius * 2.15f, _palette.BumperLit, 0.28f);
                }
                _prevBumperFlash[i] = b.FlashTimer;
            }
        }

        // Slingshots
        if (_prevSlingFlash.Length != _session.Slingshots.Count)
        {
            _prevSlingFlash = new double[_session.Slingshots.Count];
            for (int i = 0; i < _session.Slingshots.Count; i++)
                _prevSlingFlash[i] = _session.Slingshots[i].FlashTimer;
        }
        else
        {
            for (int i = 0; i < _session.Slingshots.Count; i++)
            {
                var sl = _session.Slingshots[i];
                if (spawnEffects && sl.FlashTimer > _prevSlingFlash[i] + 0.01)
                {
                    var mid = (sl.A + sl.C) * 0.5;
                    var pos = new GodotVec2((float)mid.X, (float)mid.Y);
                    SpawnSparks(pos, 9, 130f, 290f, _palette.SlingshotLit, _palette.BallHighlight, 6f);
                }
                _prevSlingFlash[i] = sl.FlashTimer;
            }
        }

        // Drop Targets
        if (_prevTargetFlash.Length != _session.DropTargets.Count)
        {
            _prevTargetFlash = new double[_session.DropTargets.Count];
            for (int i = 0; i < _session.DropTargets.Count; i++)
                _prevTargetFlash[i] = _session.DropTargets[i].FlashTimer;
        }
        else
        {
            for (int i = 0; i < _session.DropTargets.Count; i++)
            {
                var dt = _session.DropTargets[i];
                if (spawnEffects && dt.FlashTimer > _prevTargetFlash[i] + 0.01)
                {
                    var mid = (dt.A + dt.B) * 0.5;
                    var pos = new GodotVec2((float)mid.X, (float)mid.Y);
                    SpawnSparks(pos, 10, 120f, 260f, _palette.TargetColor, _palette.BallHighlight, 4f);
                }
                _prevTargetFlash[i] = dt.FlashTimer;
            }
        }

        // Rollovers
        if (_prevRolloverFlash.Length != _session.Rollovers.Count)
        {
            _prevRolloverFlash = new double[_session.Rollovers.Count];
            for (int i = 0; i < _session.Rollovers.Count; i++)
                _prevRolloverFlash[i] = _session.Rollovers[i].FlashTimer;
        }
        else
        {
            for (int i = 0; i < _session.Rollovers.Count; i++)
            {
                var lane = _session.Rollovers[i];
                if (spawnEffects && lane.FlashTimer > _prevRolloverFlash[i] + 0.01)
                {
                    var pos = new GodotVec2((float)lane.Position.X, (float)lane.Position.Y);
                    SpawnSparks(pos, 7, 70f, 180f, _palette.RolloverLit, _palette.BallHighlight, (float)lane.Radius * 0.6f);
                }
                _prevRolloverFlash[i] = lane.FlashTimer;
            }
        }

        // Kickback
        if (spawnEffects && _session.KickbackFlashTimer > _prevKickbackFlash + 0.01)
        {
            var pos = new GodotVec2(44f, 738f);
            SpawnSparks(pos, 14, 150f, 360f, _palette.PrimaryAccent, _palette.BallHighlight, 8f);
            SpawnShockwave(pos, 12f, 48f, _palette.PrimaryAccent, 0.30f);
        }
        _prevKickbackFlash = _session.KickbackFlashTimer;
    }

    private void SpawnSparks(GodotVec2 origin, int count, float minSpeed, float maxSpeed, Color primary, Color hot, float radialOffset)
    {
        for (int i = 0; i < count; i++)
        {
            if (_sparks.Count >= MaxSparks)
                _sparks.RemoveAt(0);

            float angle = (float)(_fxRng.NextDouble() * Math.PI * 2.0);
            float speed = minSpeed + (float)_fxRng.NextDouble() * (maxSpeed - minSpeed);
            var dir = new GodotVec2(MathF.Cos(angle), MathF.Sin(angle));
            Color col = _fxRng.NextDouble() > 0.35 ? primary : hot;

            _sparks.Add(new SparkParticle
            {
                Pos = origin + dir * radialOffset,
                Vel = dir * speed,
                Color = col,
                Age = 0f,
                Life = 0.22f + (float)_fxRng.NextDouble() * 0.24f,
                Size = 1.6f + (float)_fxRng.NextDouble() * 2.2f
            });
        }
    }

    private void SpawnShockwave(GodotVec2 origin, float startRadius, float endRadius, Color color, float life)
    {
        if (_shockwaves.Count >= MaxShockwaves)
            _shockwaves.RemoveAt(0);

        _shockwaves.Add(new ShockwaveRing
        {
            Pos = origin,
            StartRadius = startRadius,
            EndRadius = endRadius,
            Color = color,
            Age = 0f,
            Life = life
        });
    }

    private void UpdateFx(float dt)
    {
        for (int i = _sparks.Count - 1; i >= 0; i--)
        {
            var s = _sparks[i];
            float age = s.Age + dt;
            if (age >= s.Life)
            {
                _sparks.RemoveAt(i);
                continue;
            }
            float drag = MathF.Pow(0.28f, dt);
            _sparks[i] = new SparkParticle
            {
                Pos = s.Pos + s.Vel * dt,
                Vel = s.Vel * drag + new GodotVec2(0f, 220f * dt),
                Color = s.Color,
                Age = age,
                Life = s.Life,
                Size = s.Size
            };
        }

        for (int i = _shockwaves.Count - 1; i >= 0; i--)
        {
            var w = _shockwaves[i];
            float age = w.Age + dt;
            if (age >= w.Life)
            {
                _shockwaves.RemoveAt(i);
                continue;
            }
            _shockwaves[i] = new ShockwaveRing
            {
                Pos = w.Pos,
                StartRadius = w.StartRadius,
                EndRadius = w.EndRadius,
                Color = w.Color,
                Age = age,
                Life = w.Life
            };
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                if (mb.Position.X < Size.X * 0.5f)
                {
                    _mouseLeftHeld = true;
                    MouseLeftFlipper?.Invoke(true);
                }
                else
                {
                    _mouseRightHeld = true;
                    MouseRightFlipper?.Invoke(true);
                }
            }
            else
            {
                if (_mouseLeftHeld)
                {
                    _mouseLeftHeld = false;
                    MouseLeftFlipper?.Invoke(false);
                }
                if (_mouseRightHeld)
                {
                    _mouseRightHeld = false;
                    MouseRightFlipper?.Invoke(false);
                }
            }
        }
    }

    public override void _Draw()
    {
        // Fondo general del área de juego
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);

        if (_session == null) return;

        var table = _session.Table;
        bool hc = _palette.Id == PinballPaletteId.HighContrast;
        float pad = 14f;
        float scaleX = (Size.X - pad * 2f) / (float)table.Width;
        float scaleY = (Size.Y - pad * 2f) / (float)table.Height;
        float scale = Math.Max(0.25f, Math.Min(scaleX, scaleY));

        float drawW = (float)table.Width * scale;
        float drawH = (float)table.Height * scale;
        float originX = (Size.X - drawW) * 0.5f;
        float originY = (Size.Y - drawH) * 0.5f;

        // Sutil sacudida de cámara al golpear (Nudge), desactivada en Movimiento Reducido
        if (!_reducedMotion && _session.NudgeShakeTimer > 0.0)
        {
            float fade = (float)(_session.NudgeShakeTimer / 0.16);
            float osc = Mathf.Sin((float)_pulseTime * 90f);
            originX += (float)_session.NudgeShakeVector.X * fade * osc;
            originY += (float)_session.NudgeShakeVector.Y * fade * osc;
        }

        GodotVec2 ToScreen(Vec2 v) => new(originX + (float)v.X * scale, originY + (float)v.Y * scale);
        float S(double d) => (float)d * scale;

        // Mueble exterior con bisel metálico/madera cepillada y sombra
        DrawCabinetFrame(table.Id, originX, originY, drawW, drawH, scale, hc);

        // Textura procedural lacada del playfield
        var playRect = new Rect2(originX + S(16), originY + S(16), S(568), S(928));
        var playTex = _visuals.GetPlayfieldTexture(table.Id, _palette);
        DrawTextureRect(playTex, playRect, tile: false);

        // Cuadrícula decorativa sutil
        Color gridCol = hc ? new Color(_palette.PlayfieldGrid, 0.25f) : new Color(_palette.PlayfieldGrid, 0.22f);
        for (double gx = 60; gx < 530; gx += 60)
        {
            DrawLine(ToScreen(new Vec2(gx, 40)), ToScreen(new Vec2(gx, 920)), gridCol, 1f);
        }
        for (double gy = 80; gy < 920; gy += 80)
        {
            DrawLine(ToScreen(new Vec2(20, gy)), ToScreen(new Vec2(532, gy)), gridCol, 1f);
        }

        // Arte geométrico central e inlays vectoriales nítidos por temática
        DrawTableMotif(table.Id, ToScreen, S, hc);

        // Carriles superiores A-I-G con halos LED radiales
        DrawRollovers(ToScreen, S, hc);

        // Indicador luminoso de BALL SAVE en el centro bajo
        DrawBallSaveBadge(ToScreen, S, hc);

        // Kickback en el outlane izquierdo
        DrawKickback(ToScreen, S, hc);

        // Marcas sutiles del canal de lanzamiento y medidor de carga
        DrawShooterLaneDetails(ToScreen, S, hc);

        // Slingshots triangulares con halos LED y postes cromados
        DrawSlingshots(ToScreen, S, hc);

        // 4 Drop Targets con ranura empotrada y relieve 3D
        DrawDropTargets(ToScreen, S, hc);

        // Indicador TILT sobre el playfield
        if (_session.IsTilted)
        {
            var tiltPos = ToScreen(new Vec2(276, 548));
            float blink = _reducedMotion ? 1f : (Mathf.Sin((float)_pulseTime * 12f) > 0f ? 1f : 0.45f);
            DrawGlow(tiltPos, S(96), new Color(_palette.Critical, 0.34f * blink));
            DrawArc(tiltPos, S(64), 0f, Mathf.Tau, 32, new Color(_palette.Critical, 0.72f * blink), Math.Max(2f, S(3)));
            DrawString(
                ThemeDB.FallbackFont,
                tiltPos + new GodotVec2(-S(56), S(12)),
                "TILT!",
                HorizontalAlignment.Center,
                S(112),
                Math.Max(16, (int)S(36)),
                _palette.Critical);
        }

        // Paredes y arco superior con sombreado cromado 3D
        DrawWalls3D(table.Walls, ToScreen, S, hc);

        // Émbolo / Plunger metálico con resorte sombreado
        DrawPlunger(ToScreen, S, hc);

        // Ondas expansivas de impacto (shockwaves)
        DrawShockwaves(ToScreen, S);

        // Pop Bumpers esculpidos con halo LED y emblema
        DrawBumpers(ToScreen, S, hc);

        // Flippers 3D esculpidos y cónicos
        DrawFlipper(_session.LeftFlipper, ToScreen, S, hc);
        DrawFlipper(_session.RightFlipper, ToScreen, S, hc);

        // Estela luminosa y bolas cromadas
        DrawBalls(ToScreen, S, hc);

        // Partículas de chispa visuales
        DrawSparks(ToScreen, S);

        // Placa grabada con el nombre de mesa en la parte baja
        DrawTableNameplate(table.Name, ToScreen, S, hc);
    }

    private void DrawGlow(GodotVec2 center, float radius, Color color)
    {
        if (color.A <= 0.005f || radius <= 1f) return;
        var tex = _visuals.GetGlowTexture();
        DrawTextureRect(tex, new Rect2(center.X - radius, center.Y - radius, radius * 2f, radius * 2f), false, color);
    }

    private void DrawCabinetFrame(string tableId, float originX, float originY, float drawW, float drawH, float scale, bool hc)
    {
        float railPad = Math.Max(7f, 10f * scale);
        var outer = new Rect2(originX - railPad, originY - railPad, drawW + railPad * 2f, drawH + railPad * 2f);

        // Sombra de apoyo del mueble
        if (!hc)
        {
            DrawRect(new Rect2(outer.Position + new GodotVec2(4f, 6f), outer.Size), new Color(0f, 0f, 0f, 0.55f));
        }

        // Base del mueble
        DrawRect(outer, _palette.CabinetOuter);

        if (!hc)
        {
            // Rieles laterales con acabado cepillado / madera / metal según mesa
            Color railTint = tableId switch
            {
                "faro-retro" => new Color(0.36f, 0.22f, 0.11f, 0.85f),   // Madera marina barnizada
                "space-p31" => _palette.SurfaceElevated.Lightened(0.14f), // Titanio orbital
                _ => _palette.CabinetOuter.Lerp(_palette.SecondaryAccent, 0.16f) // Synthwave oscuro
            };

            float railW = Math.Max(5f, 8f * scale);
            var leftRail = new Rect2(outer.Position.X, outer.Position.Y, railW, outer.Size.Y);
            var rightRail = new Rect2(outer.End.X - railW, outer.Position.Y, railW, outer.Size.Y);
            DrawRect(leftRail, railTint);
            DrawRect(rightRail, railTint);

            // Veta/línea especular superior izquierda en rieles
            Color railHi = tableId == "faro-retro"
                ? new Color(0.95f, 0.72f, 0.38f, 0.42f)
                : new Color(_palette.PrimaryAccent, 0.38f);
            DrawLine(new GodotVec2(leftRail.Position.X + 1.5f, leftRail.Position.Y), new GodotVec2(leftRail.Position.X + 1.5f, leftRail.End.Y), railHi, 1.5f);
            DrawLine(new GodotVec2(rightRail.Position.X + 1.5f, rightRail.Position.Y), new GodotVec2(rightRail.Position.X + 1.5f, rightRail.End.Y), new Color(1f, 1f, 1f, 0.22f), 1.5f);

            // Bisel inferior tipo lockbar cromado
            var lockBar = new Rect2(outer.Position.X, outer.End.Y - railW, outer.Size.X, railW);
            DrawRect(lockBar, _palette.SurfaceElevated.Lightened(0.16f));
            DrawLine(new GodotVec2(lockBar.Position.X, lockBar.Position.Y + 1f), new GodotVec2(lockBar.End.X, lockBar.Position.Y + 1f), new Color(1f, 1f, 1f, 0.35f), 1.5f);
        }

        // Borde nítido exterior + moldura interior
        DrawRect(outer, _palette.Border, filled: false, width: hc ? 2.5f : 2.0f);
        var innerTrim = new Rect2(originX + 12f * scale, originY + 12f * scale, drawW - 24f * scale, drawH - 24f * scale);
        DrawRect(innerTrim, new Color(_palette.PrimaryAccent, hc ? 0.45f : 0.25f), filled: false, width: 1.2f);
    }

    private void DrawTableMotif(string tableId, Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        var centerMark = toScreen(new Vec2(276, 540));

        if (hc)
        {
            // En Alto Contraste, geometría limpia sin resplandor excesivo
            DrawArc(centerMark, s(88), 0f, Mathf.Tau, 48, new Color(_palette.PrimaryAccent, 0.22f), Math.Max(1.5f, s(2)));
            DrawArc(centerMark, s(54), 0f, Mathf.Tau, 36, new Color(_palette.SecondaryAccent, 0.22f), Math.Max(1.5f, s(1.5)));
            return;
        }

        if (tableId == "space-p31")
        {
            // Medallón orbital de Estación Espacial
            DrawGlow(centerMark, s(130), new Color(_palette.PrimaryAccent, 0.14f));
            DrawArc(centerMark, s(112), 0f, Mathf.Tau, 56, new Color(_palette.SecondaryAccent, 0.28f), Math.Max(1.5f, s(2.5)));
            DrawArc(centerMark, s(92), 0.2f, 2.6f, 24, new Color(_palette.PrimaryAccent, 0.36f), Math.Max(1.5f, s(2)));
            DrawArc(centerMark, s(92), 3.3f, 5.8f, 24, new Color(_palette.PrimaryAccent, 0.36f), Math.Max(1.5f, s(2)));
            DrawArc(centerMark, s(74), 0f, Mathf.Tau, 42, new Color(_palette.PrimaryAccent, 0.26f), Math.Max(1.5f, s(2)));

            // Anillo orbital alrededor del diamante de bumpers
            DrawArc(toScreen(new Vec2(276, 355)), s(122), 0f, Mathf.Tau, 56, new Color(_palette.PrimaryAccent, 0.18f), Math.Max(1f, s(1.8)));

            // Retícula telemétrica sutil
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.Tau / 8f);
                var p0 = centerMark + new GodotVec2(Mathf.Cos(ang), Mathf.Sin(ang)) * s(66);
                var p1 = centerMark + new GodotVec2(Mathf.Cos(ang), Mathf.Sin(ang)) * s(80);
                DrawLine(p0, p1, new Color(_palette.PrimaryAccent, 0.34f), Math.Max(1f, s(1.6)), true);
            }

            // Estrellas brillantes en esquinas superiores
            double[,] stars = { { 110, 230 }, { 430, 225 }, { 145, 515 }, { 415, 520 }, { 276, 120 } };
            for (int i = 0; i < stars.GetLength(0); i++)
            {
                var sp = toScreen(new Vec2(stars[i, 0], stars[i, 1]));
                float twinkle = _reducedMotion ? 0.55f : (0.35f + 0.35f * Mathf.Sin((float)_pulseTime * 2.5f + i * 1.7f));
                DrawGlow(sp, s(12), new Color(_palette.PrimaryAccent, twinkle * 0.45f));
                DrawCircle(sp, s(2.4), new Color(_palette.BallHighlight, twinkle));
            }
        }
        else if (tableId == "faro-retro")
        {
            // Rosa náutica de latón y haces de luz de Faro Retro
            var lantern = centerMark;
            float beamAngleOffset = _reducedMotion ? 0f : Mathf.Sin((float)_pulseTime * 0.85f) * 0.08f;

            // Dos haces de luz giratorios suaves
            for (int side = -1; side <= 1; side += 2)
            {
                float baseAng = -Mathf.Pi * 0.5f + side * 0.46f + beamAngleOffset * side;
                var pA = lantern + new GodotVec2(Mathf.Cos(baseAng - 0.16f), Mathf.Sin(baseAng - 0.16f)) * s(340);
                var pB = lantern + new GodotVec2(Mathf.Cos(baseAng + 0.16f), Mathf.Sin(baseAng + 0.16f)) * s(340);
                DrawColoredPolygon(new[] { lantern, pA, pB }, new Color(_palette.PrimaryAccent, 0.085f));
            }

            DrawGlow(lantern, s(110), new Color(_palette.PrimaryAccent, 0.18f));
            DrawArc(lantern, s(90), 0f, Mathf.Tau, 56, new Color(_palette.PrimaryAccent, 0.34f), Math.Max(1.8f, s(3.0)));
            DrawArc(lantern, s(76), 0f, Mathf.Tau, 48, new Color(_palette.SecondaryAccent, 0.24f), Math.Max(1.2f, s(1.8)));
            DrawArc(lantern, s(48), 0f, Mathf.Tau, 36, new Color(_palette.PrimaryAccent, 0.28f), Math.Max(1.2f, s(2.0)));

            // Marcas de brújula y estrella de 8 puntas
            for (int i = 0; i < 8; i++)
            {
                float ang = i * (Mathf.Tau / 8f) - Mathf.Pi * 0.5f;
                bool cardinal = i % 2 == 0;
                float outerR = cardinal ? 74f : 52f;
                float baseR = 14f;
                var tip = lantern + new GodotVec2(Mathf.Cos(ang), Mathf.Sin(ang)) * s(outerR);
                var left = lantern + new GodotVec2(Mathf.Cos(ang - 0.25f), Mathf.Sin(ang - 0.25f)) * s(baseR);
                var right = lantern + new GodotVec2(Mathf.Cos(ang + 0.25f), Mathf.Sin(ang + 0.25f)) * s(baseR);
                Color col = cardinal ? new Color(_palette.PrimaryAccent, 0.30f) : new Color(_palette.SecondaryAccent, 0.22f);
                DrawColoredPolygon(new[] { tip, left, lantern }, col);
                DrawColoredPolygon(new[] { tip, lantern, right }, col.Darkened(0.32f));
            }
            DrawCircle(lantern, s(10), new Color(_palette.PrimaryAccent, 0.45f));
        }
        else
        {
            // Neón Arcade 1985: medallón synthwave, circuitos e insertos chevron
            DrawGlow(centerMark, s(125), new Color(_palette.PrimaryAccent, 0.14f));
            DrawArc(centerMark, s(96), 0f, Mathf.Tau, 56, new Color(_palette.PrimaryAccent, 0.28f), Math.Max(1.8f, s(3.0)));
            DrawArc(centerMark, s(62), 0f, Mathf.Tau, 40, new Color(_palette.SecondaryAccent, 0.30f), Math.Max(1.5f, s(2.2)));

            // Rombo central neón
            var diamond = new[]
            {
                toScreen(new Vec2(276, 466)),
                toScreen(new Vec2(342, 540)),
                toScreen(new Vec2(276, 614)),
                toScreen(new Vec2(210, 540))
            };
            DrawColoredPolygon(diamond, new Color(_palette.SurfaceElevated, 0.32f));
            DrawPolyline(new[] { diamond[0], diamond[1], diamond[2], diamond[3], diamond[0] }, new Color(_palette.PrimaryAccent, 0.30f), Math.Max(1.2f, s(2.0)), true);

            // Trazos de circuito neón hacia bumperes y drop bank
            var circuitCol = new Color(_palette.PrimaryAccent, 0.22f);
            DrawLine(toScreen(new Vec2(210, 540)), toScreen(new Vec2(128, 540)), circuitCol, Math.Max(1.2f, s(1.8)));
            DrawLine(toScreen(new Vec2(128, 540)), toScreen(new Vec2(94, 488)), circuitCol, Math.Max(1.2f, s(1.8)));
            DrawLine(toScreen(new Vec2(342, 540)), toScreen(new Vec2(424, 540)), circuitCol, Math.Max(1.2f, s(1.8)));
            DrawLine(toScreen(new Vec2(424, 540)), toScreen(new Vec2(474, 470)), circuitCol, Math.Max(1.2f, s(1.8)));
            DrawCircle(toScreen(new Vec2(128, 540)), s(4), new Color(_palette.SecondaryAccent, 0.40f));
            DrawCircle(toScreen(new Vec2(424, 540)), s(4), new Color(_palette.SecondaryAccent, 0.40f));

            // 3 flechas chevron guía en dirección al triángulo de bumpers
            for (int i = 0; i < 3; i++)
            {
                double cy = 626 - i * 24;
                float chase = _reducedMotion ? 0.35f : (0.18f + 0.30f * Mathf.Max(0f, Mathf.Sin((float)_pulseTime * 5f - i * 1.1f)));
                var pts = new[]
                {
                    toScreen(new Vec2(260, cy + 8)),
                    toScreen(new Vec2(276, cy - 6)),
                    toScreen(new Vec2(292, cy + 8))
                };
                DrawPolyline(pts, new Color(_palette.PrimaryAccent, chase), Math.Max(1.8f, s(3.2)), true);
            }
        }
    }

    private void DrawShooterLaneDetails(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        float charge = (float)_session.PlungerCharge;

        // Marcas de escala de potencia dentro del carril derecho
        for (int i = 0; i < 6; i++)
        {
            double my = 860 - i * 26;
            float thresh = (i + 1) / 6f;
            bool lit = charge >= thresh - 0.04f && charge > 0.02f;
            Color col = lit
                ? (thresh > 0.72f ? _palette.Warning : _palette.PrimaryAccent)
                : new Color(_palette.Border, hc ? 0.35f : 0.28f);
            DrawLine(toScreen(new Vec2(541, my)), toScreen(new Vec2(567, my)), col, Math.Max(1.2f, s(2.0)));
        }

        // Flecha guía sutil hacia arriba en el carril de salida
        if (_session.HasBallInShooterLane)
        {
            float pulse = _reducedMotion ? 0.45f : (0.28f + 0.38f * Mathf.Sin((float)_pulseTime * 5.5f));
            var tip = toScreen(new Vec2(554, 650));
            var l = toScreen(new Vec2(543, 668));
            var r = toScreen(new Vec2(565, 668));
            DrawPolyline(new[] { l, tip, r }, new Color(_palette.PrimaryAccent, pulse), Math.Max(1.6f, s(2.8)), true);
        }
    }

    private void DrawKickback(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        bool lit = _session.KickbackLit && !_session.IsTilted;
        bool flashing = _session.KickbackFlashTimer > 0.0;

        float pulse = (!_reducedMotion && lit)
            ? (0.60f + 0.40f * Mathf.Sin((float)_pulseTime * 9f))
            : (lit ? 1f : 0.25f);

        var center = toScreen(new Vec2(44, 746));

        // Halo LED radial debajo del pistón
        if ((lit || flashing) && !hc)
        {
            float glowAlpha = flashing ? 0.65f : 0.34f * pulse;
            DrawGlow(center, s(flashing ? 64 : 44), new Color(_palette.PrimaryAccent, glowAlpha));
        }

        // Haz de disparo vertical al activarse el kickback
        if (flashing)
        {
            float alpha = Mathf.Clamp((float)(_session.KickbackFlashTimer / 0.45), 0f, 1f);
            var beamRect = new Rect2(toScreen(new Vec2(28, 560)), new GodotVec2(s(32), s(185)));
            DrawRect(beamRect, new Color(_palette.PrimaryAccent, 0.30f * alpha));
            DrawLine(toScreen(new Vec2(44, 560)), toScreen(new Vec2(44, 740)), new Color(_palette.BallHighlight, 0.65f * alpha), Math.Max(1.5f, s(3.5)));
        }

        // Carcasa metálica con sombra
        var baseRect = new Rect2(toScreen(new Vec2(24, 742)), new GodotVec2(s(40), s(28)));
        DrawRect(new Rect2(baseRect.Position + new GodotVec2(s(2), s(3)), baseRect.Size), new Color(0f, 0f, 0f, 0.42f));

        Color fill = flashing
            ? _palette.BallHighlight
            : (lit ? new Color(_palette.PrimaryAccent, 0.44f * pulse) : new Color(_palette.SurfaceElevated, 0.65f));
        Color border = (lit || flashing) ? _palette.PrimaryAccent : _palette.Border;
        DrawRect(baseRect, fill);
        DrawRect(baseRect, border, filled: false, width: Math.Max(1.5f, s(2.4)));

        // Bisel superior metálico
        DrawLine(baseRect.Position + new GodotVec2(s(2), s(2)), new GodotVec2(baseRect.End.X - s(2), baseRect.Position.Y + s(2)), new Color(1f, 1f, 1f, lit ? 0.55f : 0.2f), 1.4f);

        // Punta de pistón triangular hacia arriba
        var tip = toScreen(new Vec2(44, 720));
        var bl = toScreen(new Vec2(30, 740));
        var br = toScreen(new Vec2(58, 740));
        DrawColoredPolygon(new[] { tip, bl, br }, (lit || flashing) ? border : new Color(_palette.Border, 0.45f));
        if (lit || flashing)
        {
            DrawLine(tip, bl, _palette.BallHighlight, Math.Max(1f, s(1.4)), true);
        }

        DrawString(
            ThemeDB.FallbackFont,
            toScreen(new Vec2(24, 761)),
            "KB",
            HorizontalAlignment.Center,
            s(40),
            Math.Max(9, (int)s(11)),
            (lit || flashing) ? _palette.BallHighlight : _palette.TextMuted);
    }

    private void DrawRollovers(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        foreach (var lane in _session.Rollovers)
        {
            var p = toScreen(lane.Position);
            float r = s(lane.Radius);
            bool lit = lane.IsLit || lane.FlashTimer > 0.0;

            // Halo LED radial debajo del carril
            if (lit && !hc)
            {
                float intensity = lane.FlashTimer > 0.0 ? 0.65f : 0.40f;
                DrawGlow(p, r * 2.25f, new Color(_palette.RolloverLit, intensity));
            }

            // Zócalo metálico exterior
            DrawCircle(p + new GodotVec2(s(1.5), s(2)), r + s(2.5), new Color(0f, 0f, 0f, 0.35f));
            DrawCircle(p, r + s(2), _palette.Border.Darkened(0.3f));

            Color fill = lit
                ? new Color(_palette.RolloverLit, lane.FlashTimer > 0 ? 0.96f : 0.78f)
                : new Color(_palette.SurfaceElevated, 0.92f);
            DrawCircle(p, r, fill);

            // Reflejo curvo de lente plástica
            if (!hc)
            {
                DrawCircle(p + new GodotVec2(-r * 0.24f, -r * 0.28f), r * 0.36f, new Color(1f, 1f, 1f, lit ? 0.36f : 0.12f));
            }

            DrawArc(p, r, 0f, Mathf.Tau, 28, lit ? _palette.BallHighlight : _palette.Border, Math.Max(1.5f, s(2.0)));
            DrawString(
                ThemeDB.FallbackFont,
                p + new GodotVec2(-r, s(6)),
                lane.Label.ToString(),
                HorizontalAlignment.Center,
                r * 2f,
                Math.Max(11, (int)s(18)),
                lit ? _palette.DmdBg : _palette.TextMuted);
        }
    }

    private void DrawBallSaveBadge(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        bool active = _session.BallSaveTimer > 0.0 && !_session.IsTilted;
        var pos = toScreen(new Vec2(276, 682));
        float r = s(26);
        float pulse = (!_reducedMotion && active)
            ? (0.55f + 0.45f * Mathf.Sin((float)_pulseTime * 10f))
            : (active ? 1f : 0.22f);

        // Halo LED radial
        if (active && !hc)
        {
            DrawGlow(pos, r * 2.5f, new Color(_palette.PrimaryAccent, 0.42f * pulse));
        }

        // Bisel metálico exterior
        DrawCircle(pos + new GodotVec2(s(1.5), s(2.5)), r + s(3), new Color(0f, 0f, 0f, 0.38f));
        DrawCircle(pos, r + s(2.5), _palette.Border.Darkened(0.2f));

        Color fill = active ? new Color(_palette.PrimaryAccent, 0.42f * pulse + 0.16f) : new Color(_palette.SurfaceElevated, 0.72f);
        Color border = active ? _palette.PrimaryAccent : _palette.Border;
        DrawCircle(pos, r, fill);

        if (!hc)
        {
            DrawCircle(pos + new GodotVec2(-r * 0.22f, -r * 0.26f), r * 0.42f, new Color(1f, 1f, 1f, active ? 0.22f : 0.07f));
        }

        DrawArc(pos, r, 0f, Mathf.Tau, 32, border, Math.Max(1.8f, s(2.4)));
        DrawString(
            ThemeDB.FallbackFont,
            pos + new GodotVec2(-s(24), s(4)),
            active ? "SAVE" : "SAFE",
            HorizontalAlignment.Center,
            s(48),
            Math.Max(9, (int)s(11)),
            active ? _palette.BallHighlight : _palette.TextMuted);
    }

    private void DrawWalls3D(IReadOnlyList<WallSegment> walls, Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        var shadowOffset = new GodotVec2(s(2.4), s(3.4));
        var hiOffset = new GodotVec2(-s(0.8), -s(0.8));

        // 1. Sombra proyectada de rieles sólidos
        if (!hc)
        {
            foreach (var wall in walls)
            {
                if (wall.IsDecorativeGate) continue;
                float w = Math.Max(3f, s(6.2));
                var a = toScreen(wall.A) + shadowOffset;
                var b = toScreen(wall.B) + shadowOffset;
                DrawLine(a, b, new Color(0f, 0f, 0f, 0.40f), w, antialiased: true);
            }
        }

        // 2. Base metálica oscura y tapas redondeadas en uniones
        foreach (var wall in walls)
        {
            if (wall.IsDecorativeGate) continue;
            var a = toScreen(wall.A);
            var b = toScreen(wall.B);
            float w = Math.Max(2.8f, s(5.6));
            Color darkRail = hc ? _palette.Border.Darkened(0.15f) : _palette.Border.Darkened(0.35f);
            DrawLine(a, b, darkRail, w, antialiased: true);
            DrawCircle(a, w * 0.5f, darkRail);
            DrawCircle(b, w * 0.5f, darkRail);
        }

        // 3. Núcleo cromado cepillado
        foreach (var wall in walls)
        {
            var a = toScreen(wall.A);
            var b = toScreen(wall.B);
            if (wall.IsDecorativeGate)
            {
                // Compuerta unidireccional metálica con bisagra
                DrawLine(a, b, new Color(_palette.Warning, 0.85f), Math.Max(1.8f, s(2.8)), antialiased: true);
                DrawCircle(a, s(3.2), _palette.BallBase);
                DrawCircle(b, s(2.4), _palette.Warning);
                continue;
            }

            float w = Math.Max(1.8f, s(3.4));
            Color chromeCore = hc ? _palette.Border : _palette.BallBase.Lerp(_palette.Border.Lightened(0.35f), 0.42f);
            DrawLine(a, b, chromeCore, w, antialiased: true);
            DrawCircle(a, w * 0.5f, chromeCore);
            DrawCircle(b, w * 0.5f, chromeCore);
        }

        // 4. Filo especular nítido superior
        foreach (var wall in walls)
        {
            if (wall.IsDecorativeGate) continue;
            var a = toScreen(wall.A) + hiOffset;
            var b = toScreen(wall.B) + hiOffset;
            Color spec = hc ? _palette.BallHighlight : new Color(_palette.BallHighlight, 0.72f);
            DrawLine(a, b, spec, Math.Max(0.9f, s(1.3)), antialiased: true);
        }
    }

    private void DrawBumpers(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        string tableId = _session.Table.Id;

        foreach (var b in _session.Bumpers)
        {
            var p = toScreen(b.Position);
            float r = s(b.Radius);
            bool flashing = b.FlashTimer > 0.0;
            float flashFrac = flashing ? Mathf.Clamp((float)(b.FlashTimer / 0.22), 0f, 1f) : 0f;
            float boost = (!_reducedMotion && flashing) ? s(5.0 * flashFrac) : 0f;
            float curR = r + boost * 0.42f;

            // Halo LED radial debajo del bumper
            if (!hc)
            {
                float haloAlpha = flashing ? (0.48f + 0.34f * flashFrac) : 0.20f;
                Color haloCol = flashing ? _palette.BumperLit : _palette.SecondaryAccent;
                DrawGlow(p, curR * (flashing ? 2.45f : 1.75f), new Color(haloCol, haloAlpha));
            }

            // Sombra proyectada
            if (!hc)
            {
                DrawCircle(p + new GodotVec2(s(3), s(5)), curR + s(2), new Color(0f, 0f, 0f, 0.45f));
            }

            // Faldón metálico exterior cromado
            DrawCircle(p, curR + s(2), _palette.Border.Darkened(0.35f));
            DrawArc(p, curR + s(1.2), 0f, Mathf.Tau, 36, _palette.BallBase.Darkened(0.15f), Math.Max(1.6f, s(2.4)));

            // Anillo de goma reactivo
            Color ringCol = flashing ? _palette.BallHighlight : _palette.SecondaryAccent;
            DrawCircle(p, curR, flashing ? _palette.BumperLit : _palette.SurfaceElevated);
            DrawArc(p, curR, 0f, Mathf.Tau, 36, ringCol, Math.Max(2.2f, s(4.2)));

            // Cúpula interior iluminada
            float capR = curR * 0.64f;
            Color capBase = flashing ? _palette.BallHighlight : _palette.SecondaryAccent.Darkened(0.18f);
            DrawCircle(p, capR, capBase);
            DrawArc(p, capR, 0f, Mathf.Tau, 28, flashing ? _palette.BumperLit : _palette.PrimaryAccent, Math.Max(1.4f, s(2.2)));

            // Emblema central por temática
            Color emblemCol = flashing ? _palette.BumperLit.Darkened(0.25f) : _palette.BallHighlight;
            if (tableId == "space-p31")
            {
                DrawArc(p, capR * 0.48f, 0f, Mathf.Tau, 20, new Color(emblemCol, 0.85f), Math.Max(1.2f, s(1.8)));
                DrawCircle(p, capR * 0.22f, flashing ? _palette.DmdBg : _palette.PrimaryAccent);
            }
            else if (tableId == "faro-retro")
            {
                for (int i = 0; i < 4; i++)
                {
                    float a = i * (Mathf.Pi * 0.5f);
                    DrawLine(p + new GodotVec2(Mathf.Cos(a), Mathf.Sin(a)) * (capR * 0.2f),
                             p + new GodotVec2(Mathf.Cos(a), Mathf.Sin(a)) * (capR * 0.72f),
                             new Color(emblemCol, 0.85f), Math.Max(1.2f, s(1.8)), true);
                }
                DrawCircle(p, capR * 0.22f, _palette.PrimaryAccent);
            }
            else
            {
                // Estrella arcade clásica de 6 puntas
                var starPts = new GodotVec2[12];
                for (int i = 0; i < 12; i++)
                {
                    float ang = i * (Mathf.Tau / 12f) - Mathf.Pi * 0.5f;
                    float sr = (i % 2 == 0) ? capR * 0.68f : capR * 0.30f;
                    starPts[i] = p + new GodotVec2(Mathf.Cos(ang), Mathf.Sin(ang)) * sr;
                }
                DrawColoredPolygon(starPts, new Color(emblemCol, flashing ? 0.95f : 0.72f));
            }

            // Brillo especular en cúpula
            if (!hc)
            {
                DrawCircle(p + new GodotVec2(-capR * 0.30f, -capR * 0.32f), capR * 0.30f, new Color(1f, 1f, 1f, flashing ? 0.55f : 0.24f));
            }
        }
    }

    private void DrawSlingshots(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        foreach (var sl in _session.Slingshots)
        {
            bool flashing = sl.FlashTimer > 0.0;
            float flashFrac = flashing ? Mathf.Clamp((float)(sl.FlashTimer / 0.18), 0f, 1f) : 0f;
            var pts = new[] { toScreen(sl.A), toScreen(sl.B), toScreen(sl.C) };
            var center = (pts[0] + pts[1] + pts[2]) / 3f;

            // Halo LED radial debajo del slingshot
            if (!hc)
            {
                var activeMid = (pts[0] + pts[2]) * 0.5f;
                DrawGlow(activeMid, s(flashing ? 58 : 34), new Color(_palette.SlingshotLit, flashing ? 0.56f * flashFrac + 0.18f : 0.16f));
            }

            // Sombra proyectada
            if (!hc)
            {
                var shadow = new[]
                {
                    pts[0] + new GodotVec2(s(2.5), s(4)),
                    pts[1] + new GodotVec2(s(2.5), s(4)),
                    pts[2] + new GodotVec2(s(2.5), s(4))
                };
                DrawColoredPolygon(shadow, new Color(0f, 0f, 0f, 0.42f));
            }

            // Cuerpo plástico translúcido retroiluminado
            var fill = flashing
                ? new Color(_palette.SlingshotLit, 0.90f)
                : new Color(_palette.SurfaceElevated, 0.92f);
            DrawColoredPolygon(pts, fill);

            // Placa interior decorativa
            if (!hc)
            {
                var innerPts = new[]
                {
                    center.Lerp(pts[0], 0.62f),
                    center.Lerp(pts[1], 0.62f),
                    center.Lerp(pts[2], 0.62f)
                };
                DrawColoredPolygon(innerPts, flashing ? new Color(_palette.BallHighlight, 0.50f) : new Color(_palette.SlingshotLit, 0.16f));
            }

            // Bordes pasivos metálicos
            DrawLine(pts[0], pts[1], _palette.Border.Lightened(0.24f), Math.Max(2f, s(3.2)), true);
            DrawLine(pts[1], pts[2], _palette.Border.Lightened(0.24f), Math.Max(2f, s(3.2)), true);

            // Cara activa de goma tensa brillante
            float rubberW = Math.Max(2.8f, s(5.8));
            DrawLine(pts[0], pts[2], _palette.Border.Darkened(0.35f), rubberW + s(1.6), true);
            DrawLine(pts[0], pts[2], flashing ? _palette.BallHighlight : _palette.SlingshotLit, rubberW, true);
            DrawLine(pts[0] + new GodotVec2(0f, -s(1)), pts[2] + new GodotVec2(0f, -s(1)), new Color(1f, 1f, 1f, flashing ? 0.9f : 0.45f), Math.Max(0.9f, s(1.3)), true);

            // Postes metálicos en los 3 vértices
            for (int i = 0; i < 3; i++)
            {
                DrawCircle(pts[i], s(5.5), _palette.Border.Darkened(0.25f));
                DrawCircle(pts[i], s(3.6), _palette.BallBase);
                DrawCircle(pts[i] + new GodotVec2(-s(1), -s(1)), s(1.4), _palette.BallHighlight);
            }
        }
    }

    private void DrawDropTargets(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        foreach (var dt in _session.DropTargets)
        {
            var a = toScreen(dt.A);
            var b = toScreen(dt.B);
            var mid = (a + b) * 0.5f;

            // Ranura empotrada en el playfield
            DrawLine(a, b, new Color(0f, 0f, 0f, 0.55f), Math.Max(3f, s(7.0)), antialiased: true);

            if (dt.IsDown)
            {
                DrawLine(a, b, new Color(_palette.Border, 0.35f), Math.Max(1.5f, s(2.4)), antialiased: true);
                continue;
            }

            // Halo sutil de target activo
            if (!hc)
            {
                DrawGlow(mid, s(22), new Color(_palette.TargetColor, dt.FlashTimer > 0.0 ? 0.65f : 0.24f));
            }

            Color col = dt.FlashTimer > 0.0 ? _palette.BallHighlight : _palette.TargetColor;
            float width = Math.Max(4.5f, s(8.8));
            // Sombra
            DrawLine(a + new GodotVec2(s(1.5), s(2.5)), b + new GodotVec2(s(1.5), s(2.5)), new Color(0f, 0f, 0f, 0.38f), width, antialiased: true);
            // Bloque vertical
            DrawLine(a, b, col, width, antialiased: true);
            // Filo superior biselado
            DrawLine(a, b, _palette.BallHighlight, Math.Max(1.2f, s(2.2)), antialiased: true);
        }
    }

    private void DrawPlunger(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        double compress = _session.PlungerCharge * 34.0;
        float headY = (float)(892.0 + compress);

        // Eje metálico cromado inferior
        var rodRect = new Rect2(toScreen(new Vec2(550, headY + 8)), new GodotVec2(s(8), s(948 - (headY + 8))));
        DrawRect(rodRect, _palette.BallBase.Darkened(0.25f));
        DrawLine(rodRect.Position + new GodotVec2(s(2), 0f), new GodotVec2(rodRect.Position.X + s(2), rodRect.End.Y), _palette.BallHighlight, Math.Max(1f, s(1.6)));

        // Resorte en zigzag sombreado
        double springTop = headY + 10.0;
        double springBottom = 944.0;
        int coils = 6;
        for (int i = 0; i < coils; i++)
        {
            double y0 = springTop + (springBottom - springTop) * (i / (double)coils);
            double y1 = springTop + (springBottom - springTop) * ((i + 1) / (double)coils);
            double x0 = (i % 2 == 0) ? 543 : 565;
            double x1 = (i % 2 == 0) ? 565 : 543;
            var pa = toScreen(new Vec2(x0, y0));
            var pb = toScreen(new Vec2(x1, y1));
            DrawLine(pa + new GodotVec2(0f, s(1.2)), pb + new GodotVec2(0f, s(1.2)), new Color(0f, 0f, 0f, 0.4f), Math.Max(1.8f, s(3.0)), true);
            DrawLine(pa, pb, i % 2 == 0 ? _palette.Warning : _palette.Warning.Darkened(0.22f), Math.Max(1.5f, s(2.4)), true);
        }

        // Cabeza de goma con relieve
        var headRect = new Rect2(toScreen(new Vec2(539, headY)), new GodotVec2(s(30), s(11)));
        if (!hc)
        {
            DrawRect(new Rect2(headRect.Position + new GodotVec2(s(1.5), s(2)), headRect.Size), new Color(0f, 0f, 0f, 0.42f));
        }
        DrawRect(headRect, _palette.PrimaryAccent);
        DrawLine(headRect.Position + new GodotVec2(s(2), s(2)), new GodotVec2(headRect.End.X - s(2), headRect.Position.Y + s(2)), _palette.BallHighlight, Math.Max(1.0f, s(1.8)));
        DrawRect(headRect, _palette.Border.Darkened(0.2f), filled: false, width: 1.0f);
    }

    private void DrawFlipper(FlipperState f, Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        var p0 = toScreen(f.Pivot);
        var p1 = toScreen(f.Tip);
        float r0 = s(f.Radius * 1.18);
        float r1 = s(f.Radius * 0.78);

        GodotVec2 dir = (p1 - p0);
        float len = dir.Length();
        if (len < 1f) return;
        dir /= len;
        float baseAngle = Mathf.Atan2(dir.Y, dir.X);

        GodotVec2[] BuildTaperedPoly(float scaleR, GodotVec2 offset)
        {
            const int arcSegs = 8;
            var poly = new GodotVec2[(arcSegs + 1) * 2];
            int idx = 0;
            // Arco en el pivote (de +PI/2 a +3PI/2)
            for (int i = 0; i <= arcSegs; i++)
            {
                float a = baseAngle + Mathf.Pi * 0.5f + Mathf.Pi * (i / (float)arcSegs);
                poly[idx++] = p0 + offset + new GodotVec2(Mathf.Cos(a), Mathf.Sin(a)) * (r0 * scaleR);
            }
            // Arco en la punta (de -PI/2 a +PI/2)
            for (int i = 0; i <= arcSegs; i++)
            {
                float a = baseAngle - Mathf.Pi * 0.5f + Mathf.Pi * (i / (float)arcSegs);
                poly[idx++] = p1 + offset + new GodotVec2(Mathf.Cos(a), Mathf.Sin(a)) * (r1 * scaleR);
            }
            return poly;
        }

        // Sombra proyectada
        if (!hc)
        {
            var shadowPoly = BuildTaperedPoly(1.06f, new GodotVec2(s(3), s(5)));
            DrawColoredPolygon(shadowPoly, new Color(0f, 0f, 0f, 0.45f));
        }

        // Banda exterior de goma
        var rubberPoly = BuildTaperedPoly(1.12f, GodotVec2.Zero);
        DrawColoredPolygon(rubberPoly, _palette.FlipperTip);

        // Cuerpo principal esculpido
        var bodyPoly = BuildTaperedPoly(0.84f, GodotVec2.Zero);
        DrawColoredPolygon(bodyPoly, _palette.FlipperColor);

        // Arista especular longitudinal
        var ridgeStart = p0 - dir * (r0 * 0.15f);
        var ridgeEnd = p1;
        DrawLine(ridgeStart, ridgeEnd, _palette.BallHighlight, Math.Max(1.8f, s(3.4)), antialiased: true);

        // Perno / pivote metálico y tapa central
        DrawCircle(p0, r0 * 0.72f, _palette.Border.Darkened(0.3f));
        DrawCircle(p0, r0 * 0.56f, _palette.PrimaryAccent);
        DrawCircle(p0, r0 * 0.30f, _palette.DmdBg);
        if (!hc)
        {
            DrawCircle(p0 + new GodotVec2(-r0 * 0.18f, -r0 * 0.18f), r0 * 0.14f, _palette.BallHighlight);
        }
    }

    private void DrawBalls(Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        if (_session == null) return;
        var ballTex = _visuals.GetBallTexture(_palette);

        foreach (var ball in _session.Balls)
        {
            if (!ball.Active) continue;

            // Estela luminosa (desactivada en Movimiento Reducido)
            if (!_reducedMotion && ball.Trail.Count > 1)
            {
                for (int i = 0; i < ball.Trail.Count; i++)
                {
                    float frac = (float)(i + 1) / (ball.Trail.Count + 1);
                    var tp = toScreen(ball.Trail[i]);
                    float tr = s(ball.Radius * (0.24 + 0.56 * frac));
                    DrawCircle(tp, tr, new Color(_palette.PrimaryAccent, frac * 0.22f));
                    DrawCircle(tp, tr * 0.52f, new Color(_palette.BallHighlight, frac * 0.18f));
                }
            }

            var pos = toScreen(ball.Position);
            float r = s(ball.Radius);

            // Sombra de contacto sutil bajo la esfera
            if (!hc)
            {
                DrawGlow(pos + new GodotVec2(s(2.5), s(4.2)), r * 1.45f, new Color(0f, 0f, 0f, 0.45f));
            }

            // Textura cromada procedural con doble brillo especular
            var ballRect = new Rect2(pos.X - r, pos.Y - r, r * 2f, r * 2f);
            DrawTextureRect(ballTex, ballRect, tile: false);

            // Borde nítido para máximo contraste
            DrawArc(pos, r, 0f, Mathf.Tau, 24, hc ? _palette.BallHighlight : new Color(_palette.Border, 0.55f), hc ? 1.5f : 1.0f);
        }
    }

    private void DrawShockwaves(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        foreach (var w in _shockwaves)
        {
            float t = w.Age / w.Life;
            float eased = 1f - MathF.Pow(1f - t, 2.2f);
            float r = s(Mathf.Lerp(w.StartRadius, w.EndRadius, eased));
            float alpha = (1f - t) * 0.72f;
            DrawArc(toScreen(new Vec2(w.Pos.X, w.Pos.Y)), r, 0f, Mathf.Tau, 32, new Color(w.Color, alpha), Math.Max(1.2f, s(3.0 * (1f - t) + 0.8f)));
        }
    }

    private void DrawSparks(Func<Vec2, GodotVec2> toScreen, Func<double, float> s)
    {
        foreach (var sp in _sparks)
        {
            float t = sp.Age / sp.Life;
            float alpha = 1f - t;
            var p1 = toScreen(new Vec2(sp.Pos.X, sp.Pos.Y));
            var p0 = toScreen(new Vec2(sp.Pos.X - sp.Vel.X * 0.022f, sp.Pos.Y - sp.Vel.Y * 0.022f));
            DrawLine(p0, p1, new Color(sp.Color, alpha * 0.9f), Math.Max(1.0f, s(sp.Size)), antialiased: true);
            DrawCircle(p1, Math.Max(0.8f, s(sp.Size * 0.55f)), new Color(_palette.BallHighlight, alpha));
        }
    }

    private void DrawTableNameplate(string name, Func<Vec2, GodotVec2> toScreen, Func<double, float> s, bool hc)
    {
        var plateRect = new Rect2(toScreen(new Vec2(174, 916)), new GodotVec2(s(204), s(22)));
        if (!hc)
        {
            DrawRect(plateRect, new Color(_palette.DmdBg, 0.55f));
            DrawRect(plateRect, new Color(_palette.PrimaryAccent, 0.25f), filled: false, width: 1.0f);
        }
        DrawString(
            ThemeDB.FallbackFont,
            toScreen(new Vec2(174, 932)),
            name.ToUpperInvariant(),
            HorizontalAlignment.Center,
            s(204),
            Math.Max(10, (int)s(12)),
            new Color(_palette.TextMuted, hc ? 0.90f : 0.78f));
    }
}
