using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Lienzo 2.5D procedural del hipódromo con textura cacheada (ImageTexture):
/// césped rayado / arena / sintética, grada con siluetas de público, jardín y laguna interior,
/// barandas con postes, pórtico de meta a cuadros, caballos articulados con dorsal y jinete,
/// partículas de polvo/turf/barro y haz de flash Foto-Finish.
/// </summary>
public partial class TrackCanvas : Control
{
    private struct DustParticle
    {
        public GodotVec2 Position;
        public GodotVec2 Velocity;
        public float Life;
        public float MaxLife;
        public float Radius;
        public Color Color;
    }

    private readonly List<DustParticle> _particles = new();
    private RunHorseSession? _session;
    private GamePalette _palette = GameTheme.HipodromoClasico;
    private ImageTexture? _backdropTexture;
    private GamePaletteId _cachedPaletteId = (GamePaletteId)(-1);
    private TrackSurface _cachedSurface = (TrackSurface)(-1);
    private TrackCondition _cachedCondition = (TrackCondition)(-1);
    private int _cachedTexW;
    private int _cachedTexH;
    private int _cachedLanes;

    private bool _reducedMotion;
    private float _dashPhase;
    private float _particleEmitAccum;
    private float _flashAlpha;
    private bool _wasFinished;

    // Estado de repetición Foto-Finish 0.5x
    private bool _replayActive;
    private double _replayTimeMs;
    private double _replayMaxTimeMs;
    private double _replayStartTimeMs;

    public event Action<string>? HorseSelected;
    public event Action<bool>? ReplayStateChanged;

    public bool IsReplayActive => _replayActive;
    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            if (_reducedMotion)
            {
                _particles.Clear();
                _flashAlpha = 0f;
            }
            QueueRedraw();
        }
    }

    public override void _Ready()
    {
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        ClipContents = true;
        MouseFilter = MouseFilterEnum.Stop;
    }

    public override void _ExitTree()
    {
        DisposeBackdropTexture();
    }

    private void DisposeBackdropTexture()
    {
        if (_backdropTexture != null)
        {
            _backdropTexture.Dispose();
            _backdropTexture = null;
        }
    }

    public void AttachSession(RunHorseSession? session)
    {
        _session = session;
        _wasFinished = session?.Phase == RacePhase.Finished;
        _replayActive = false;
        _particles.Clear();
        QueueRedraw();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        _cachedPaletteId = (GamePaletteId)(-1);
        QueueRedraw();
    }

    public bool StartPhotoFinishReplay()
    {
        if (_session == null || _session.PhotoFinishFrames.Count < 2)
        {
            return false;
        }

        _replayMaxTimeMs = _session.PhotoFinishFrames[^1].RaceTimeMs;
        _replayStartTimeMs = Math.Max(0.0, _replayMaxTimeMs * 0.72);
        _replayTimeMs = _replayStartTimeMs;
        _replayActive = true;
        _flashAlpha = 0.0f;
        ReplayStateChanged?.Invoke(true);
        QueueRedraw();
        return true;
    }

    public void StopPhotoFinishReplay()
    {
        if (!_replayActive)
        {
            return;
        }

        _replayActive = false;
        ReplayStateChanged?.Invoke(false);
        QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mb || !mb.Pressed || mb.ButtonIndex != MouseButton.Left)
        {
            return;
        }

        if (_session == null || _session.Runners.Count == 0)
        {
            return;
        }

        var trackRect = ComputeTrackRect();
        if (!trackRect.HasPoint(mb.Position))
        {
            return;
        }

        int lanes = Math.Max(1, _session.Runners.Count);
        float laneHeight = trackRect.Size.Y / lanes;
        int laneIdx = Math.Clamp((int)((mb.Position.Y - trackRect.Position.Y) / laneHeight), 0, lanes - 1);
        var runner = _session.Runners.FirstOrDefault(r => r.Lane == laneIdx);
        if (runner != null)
        {
            HorseSelected?.Invoke(runner.Profile.Id);
            QueueRedraw();
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        if (!_reducedMotion)
        {
            _dashPhase = (_dashPhase + dt * 44.0f) % 24.0f;
        }

        if (_flashAlpha > 0f)
        {
            _flashAlpha = Math.Max(0f, _flashAlpha - dt * 1.9f);
        }

        if (_session != null)
        {
            bool finishedNow = _session.Phase == RacePhase.Finished;
            if (finishedNow && !_wasFinished && !_reducedMotion)
            {
                _flashAlpha = 0.85f;
            }
            _wasFinished = finishedNow;

            if (_replayActive)
            {
                double replayStepMs = delta * _session.VisualTimeScale * 500.0;
                _replayTimeMs += replayStepMs;
                if (_replayTimeMs >= _replayMaxTimeMs)
                {
                    _replayTimeMs = _replayMaxTimeMs;
                    _replayActive = false;
                    if (!_reducedMotion)
                    {
                        _flashAlpha = 0.78f;
                    }
                    ReplayStateChanged?.Invoke(false);
                }
            }
            else if (!_reducedMotion && _session.IsRunning)
            {
                EmitHoofParticles(dt);
            }
        }

        UpdateParticles(dt);
        QueueRedraw();
    }

    private void EmitHoofParticles(float dt)
    {
        if (_session == null || _session.Runners.Count == 0)
        {
            return;
        }

        _particleEmitAccum += dt;
        if (_particleEmitAccum < 0.040f)
        {
            return;
        }
        _particleEmitAccum = 0f;

        var trackRect = ComputeTrackRect();
        float laneHeight = trackRect.Size.Y / Math.Max(1, _session.Runners.Count);
        float startX = trackRect.Position.X + 74f;
        float finishX = trackRect.End.X - 72f;
        Color dustColor = (_session.Track.Surface, _session.Track.Condition) switch
        {
            (_, TrackCondition.Barro) => new Color(0.29f, 0.19f, 0.11f, 0.76f),
            (_, TrackCondition.Humedo) => new Color(0.62f, 0.76f, 0.84f, 0.56f),
            (TrackSurface.Arena, _) => new Color(0.86f, 0.69f, 0.45f, 0.60f),
            (TrackSurface.Sintetica, _) => new Color(0.55f, 0.65f, 0.74f, 0.44f),
            _ => new Color(0.52f, 0.76f, 0.44f, 0.48f)
        };

        var rng = Random.Shared;
        foreach (var r in _session.Runners)
        {
            if (r.Finished || r.CurrentSpeedMps < 2f)
            {
                continue;
            }

            float x = Mathf.Lerp(startX, finishX, (float)r.Progress);
            float y = trackRect.Position.Y + (r.Lane + 0.5f) * laneHeight + laneHeight * 0.23f;
            int count = r.IsSprinting ? 3 : 1;
            for (int i = 0; i < count; i++)
            {
                _particles.Add(new DustParticle
                {
                    Position = new GodotVec2(x - 16f - (float)rng.NextDouble() * 12f, y + (float)(rng.NextDouble() - 0.5) * 6f),
                    Velocity = new GodotVec2(-75f - (float)rng.NextDouble() * 90f, -22f - (float)rng.NextDouble() * 34f),
                    Life = 0f,
                    MaxLife = 0.28f + (float)rng.NextDouble() * 0.24f,
                    Radius = (r.IsSprinting ? 4.8f : 3.2f) + (float)rng.NextDouble() * 1.4f,
                    Color = dustColor
                });
            }
        }

        if (_particles.Count > 220)
        {
            _particles.RemoveRange(0, _particles.Count - 220);
        }
    }

    private void UpdateParticles(float dt)
    {
        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Life += dt;
            if (p.Life >= p.MaxLife)
            {
                _particles.RemoveAt(i);
                continue;
            }
            p.Position += p.Velocity * dt;
            p.Velocity = new GodotVec2(p.Velocity.X * 0.94f, p.Velocity.Y + 42f * dt);
            _particles[i] = p;
        }
    }

    private Rect2 ComputeTrackRect()
    {
        const float marginX = 24f;
        const float marginTop = 94f;
        const float marginBottom = 74f;
        return new Rect2(
            marginX,
            marginTop,
            Math.Max(220f, Size.X - marginX * 2f),
            Math.Max(180f, Size.Y - marginTop - marginBottom));
    }

    private void EnsureBackdropTexture(int width, int height, TrackConfig track, int lanes)
    {
        int w = Math.Clamp(width, 256, 1280);
        int h = Math.Clamp(height, 180, 720);
        w = ((w + 31) / 32) * 32;
        h = ((h + 31) / 32) * 32;

        if (_backdropTexture != null &&
            _cachedPaletteId == _palette.Id &&
            _cachedSurface == track.Surface &&
            _cachedCondition == track.Condition &&
            _cachedLanes == lanes &&
            _cachedTexW == w &&
            _cachedTexH == h)
        {
            return;
        }

        DisposeBackdropTexture();
        _cachedPaletteId = _palette.Id;
        _cachedSurface = track.Surface;
        _cachedCondition = track.Condition;
        _cachedLanes = lanes;
        _cachedTexW = w;
        _cachedTexH = h;

        var img = Image.CreateEmpty(w, h, false, Image.Format.Rgba8);

        var (baseColor, stripeColor) = track.Surface switch
        {
            TrackSurface.Arena => (_palette.DirtBase, _palette.DirtStripe),
            TrackSurface.Sintetica => (_palette.SynthBase, _palette.SynthStripe),
            _ => (_palette.TurfBase, _palette.TurfStripe)
        };

        if (track.Condition == TrackCondition.Humedo)
        {
            baseColor = baseColor.Darkened(0.14f);
            stripeColor = stripeColor.Darkened(0.14f);
        }
        else if (track.Condition == TrackCondition.Barro)
        {
            baseColor = baseColor.Darkened(0.26f).Lerp(new Color("#3B2818"), 0.36f);
            stripeColor = stripeColor.Darkened(0.26f).Lerp(new Color("#2C1D11"), 0.36f);
        }

        bool isHc = _palette.Id == GamePaletteId.AltoContraste;
        float laneH = h / (float)Math.Max(1, lanes);

        for (int y = 0; y < h; y++)
        {
            int laneIdx = (int)(y / laneH);
            Color laneCol = (laneIdx % 2 == 1) ? stripeColor : baseColor;
            float vy = y / (float)Math.Max(1, h - 1);
            // Subtle 2.5D curvature shading (brighter center lanes, deeper edges).
            float depthShade = isHc ? 1.0f : (0.90f + 0.14f * MathF.Sin(vy * MathF.PI));
            bool harrowRow = track.Surface == TrackSurface.Arena && (y % 4 == 0);

            for (int x = 0; x < w; x++)
            {
                if (isHc)
                {
                    img.SetPixel(x, y, laneCol);
                    continue;
                }

                // Mowed turf vertical stripes / synthetic fine grid / dirt harrow grain.
                float stripeLift = 1.0f;
                if (track.Surface == TrackSurface.Cesped)
                {
                    stripeLift = ((x / 46) % 2 == 0) ? 1.055f : 0.945f;
                }
                else if (track.Surface == TrackSurface.Arena && harrowRow)
                {
                    stripeLift = 0.955f;
                }
                else if (track.Surface == TrackSurface.Sintetica && ((x % 16 == 0) || (y % 16 == 0)))
                {
                    stripeLift = 1.035f;
                }

                uint hash = (uint)(x * 73856093 ^ y * 19349663 ^ laneIdx * 83492791);
                float grain = ((hash & 0xFF) / 255.0f - 0.5f) * (track.Surface == TrackSurface.Arena ? 0.055f : 0.032f);

                // Slight wet sheen wave when damp/muddy.
                float sheen = 0f;
                if (track.Condition == TrackCondition.Humedo)
                {
                    sheen = 0.03f * MathF.Max(0f, MathF.Sin(x * 0.045f + y * 0.03f));
                }

                float mult = depthShade * stripeLift;
                img.SetPixel(x, y, new Color(
                    Math.Clamp(laneCol.R * mult + grain + sheen, 0f, 1f),
                    Math.Clamp(laneCol.G * mult + grain + sheen, 0f, 1f),
                    Math.Clamp(laneCol.B * mult + grain + sheen * 1.3f, 0f, 1f),
                    1.0f));
            }
        }

        _backdropTexture = ImageTexture.CreateFromImage(img);
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        bool isHc = _palette.Id == GamePaletteId.AltoContraste;
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);

        var trackRect = ComputeTrackRect();
        var track = _session?.Track ?? TrackConfig.Default;
        int lanes = Math.Max(4, _session?.Runners.Count ?? _session?.LaneCount ?? 6);
        float laneHeight = trackRect.Size.Y / lanes;
        float startX = trackRect.Position.X + 74f;
        float finishX = trackRect.End.X - 72f;

        // Grada superior con techo, siluetas de público y focos nocturnos
        DrawGrandstand(trackRect, isHc);
        DrawHeaderStrip(font, trackRect, track);

        // Jardín e infield con laguna en la franja inferior
        DrawInfieldGardenAndPond(trackRect, isHc);

        // Textura procedural cacheada de la pista
        EnsureBackdropTexture((int)trackRect.Size.X, (int)trackRect.Size.Y, track, lanes);
        if (_backdropTexture != null)
        {
            DrawTextureRect(_backdropTexture, trackRect, tile: false);
        }
        else
        {
            DrawRect(trackRect, _palette.TurfBase);
        }

        // Charcos sutiles y separadores de carril
        for (int i = 0; i < lanes; i++)
        {
            var laneRect = new Rect2(trackRect.Position.X, trackRect.Position.Y + i * laneHeight, trackRect.Size.X, laneHeight);

            if (!isHc && track.Condition is TrackCondition.Humedo or TrackCondition.Barro)
            {
                Color puddle = track.Condition == TrackCondition.Barro
                    ? new Color(0.20f, 0.14f, 0.08f, 0.42f)
                    : new Color(0.65f, 0.82f, 0.94f, 0.20f);
                float px = trackRect.Position.X + 160f + ((i * 193) % Math.Max(120, (int)(trackRect.Size.X - 280f)));
                float py = laneRect.Position.Y + laneHeight * 0.56f;
                DrawPuddleEllipse(new GodotVec2(px, py), Math.Min(laneHeight * 0.42f, 34f), Math.Min(laneHeight * 0.16f, 12f), puddle);
            }

            if (i > 0)
            {
                DrawLine(
                    new GodotVec2(trackRect.Position.X, laneRect.Position.Y),
                    new GodotVec2(trackRect.End.X, laneRect.Position.Y),
                    _palette.RailColor with { A = isHc ? 0.55f : 0.28f },
                    1.5f);
            }
        }

        // Barandas blancas 2.5D con postes y sombra
        DrawRunningRail(trackRect.Position.X, trackRect.End.X, trackRect.Position.Y, isUpper: true, isHc);
        DrawRunningRail(trackRect.Position.X, trackRect.End.X, trackRect.End.Y, isUpper: false, isHc);

        // Marcadores de distancia (800m / 400m / 200m) tipo furlong posts
        DrawDistanceMarkers(font, trackRect, startX, finishX, track.DistanceMeters, isHc);

        // Arrancadero (izquierda) y pórtico de meta a cuadros (derecha)
        DrawStartingGate(font, trackRect, startX, lanes, laneHeight);
        DrawFinishGantry(font, trackRect, finishX, isHc);

        // Borde punteado animado para el carril del caballo seleccionado
        if (_session != null)
        {
            var selected = _session.GetSelectedRunner();
            if (selected != null)
            {
                var selRect = new Rect2(
                    trackRect.Position.X + 3f,
                    trackRect.Position.Y + selected.Lane * laneHeight + 3f,
                    trackRect.Size.X - 6f,
                    laneHeight - 6f);
                DrawRect(selRect, _palette.Selected with { A = 0.10f });
                DrawAnimatedDashedRect(selRect, _palette.Selected, 3.0f);
            }
        }

        // Partículas de polvo / turf / barro
        foreach (var p in _particles)
        {
            float alpha = (1f - p.Life / p.MaxLife) * p.Color.A;
            DrawCircle(p.Position, p.Radius, p.Color with { A = alpha });
        }

        // Lluvia diagonal suave cuando está Húmedo o Barro
        if (!_reducedMotion && track.Condition is TrackCondition.Humedo or TrackCondition.Barro)
        {
            DrawRainOverlay(trackRect, track.Condition == TrackCondition.Barro);
        }

        // Caballos articulados 2.5D
        DrawRunners(font, trackRect, startX, finishX, lanes, laneHeight, isHc);

        // Etiqueta inferior informativa
        string footer = _replayActive
            ? $"FOTO-FINISH · CÁMARA LENTA 0.5x · {_replayTimeMs / 1000.0:0.00} s / {_replayMaxTimeMs / 1000.0:0.00} s"
            : _session == null
                ? "Configura tu carrera para comenzar."
                : _session.Phase == RacePhase.Finished
                    ? "Meta alcanzada · Clic en un carril para seleccionar · Pulsa 'Foto-Finish 0.5x' para repetir la llegada"
                    : _session.Mode == RaceMode.GrandPrixTactico
                        ? "Grand Prix Táctico · Espacio: Sprint de tu caballo seleccionado · Clic en un carril para cambiar enfoque"
                        : "Sorteo Justo CSPRNG · 100% equiprobable sin favoritos ocultos · Clic en un carril para resaltar";
        DrawString(font, new GodotVec2(trackRect.Position.X, Size.Y - 12f), footer,
            HorizontalAlignment.Left, trackRect.Size.X, 13, _palette.TextMuted);

        // Haz dramático de cámara Foto-Finish desde el pórtico hasta la línea de meta
        if (_flashAlpha > 0.01f && !_reducedMotion)
        {
            var beam = new GodotVec2[]
            {
                new(finishX, trackRect.Position.Y - 26f),
                new(finishX - 115f, trackRect.End.Y + 6f),
                new(finishX + 48f, trackRect.End.Y + 6f)
            };
            DrawColoredPolygon(beam, new Color(1f, 0.98f, 0.88f, _flashAlpha * 0.45f));
            DrawRect(new Rect2(GodotVec2.Zero, Size), new Color(1f, 1f, 1f, _flashAlpha * 0.55f));
        }

        // Marco sutil de repetición Foto-Finish
        if (_replayActive)
        {
            DrawRect(trackRect, new Color(0f, 0f, 0f, 0.08f));
            var badgeRect = new Rect2(trackRect.End.X - 240f, trackRect.Position.Y - 38f, 232f, 26f);
            DrawRect(badgeRect, _palette.Critical);
            DrawString(font, new GodotVec2(badgeRect.Position.X + 12f, badgeRect.Position.Y + 18f),
                "● REPLAY FOTO-FINISH 0.5x", HorizontalAlignment.Left, 210f, 13, Colors.White);
        }
    }

    private void DrawGrandstand(Rect2 trackRect, bool isHc)
    {
        float standTop = 36f;
        float standH = trackRect.Position.Y - standTop - 8f;
        if (standH < 18f) return;

        var standRect = new Rect2(trackRect.Position.X, standTop, trackRect.Size.X, standH);
        if (isHc)
        {
            DrawRect(standRect, _palette.Surface);
            DrawRect(standRect, _palette.Border, filled: false, width: 1.5f);
            return;
        }

        // Grada escalonada y toldo superior
        DrawRect(standRect, _palette.Surface.Darkened(0.20f));
        DrawRect(new Rect2(standRect.Position.X, standRect.Position.Y, standRect.Size.X, 11f), _palette.SurfaceElevated.Lightened(0.10f));
        DrawLine(new GodotVec2(standRect.Position.X, standRect.Position.Y + 11f),
            new GodotVec2(standRect.End.X, standRect.Position.Y + 11f), _palette.Accent with { A = 0.45f }, 2f);

        // Siluetas variadas de público en 2 filas
        float t = _reducedMotion ? 0f : (float)Time.GetTicksMsec() / 1000.0f;
        int crowdCols = Math.Max(16, (int)(standRect.Size.X / 13f));
        Color[] crowdPalette =
        {
            new("#475569"), new("#64748B"), new("#7C2D12"), new("#1E3A8A"),
            new("#14532D"), new("#78350F"), new("#581C87"), new("#9F1239")
        };

        for (int row = 0; row < 2; row++)
        {
            float baseY = standRect.Position.Y + 23f + row * 15f;
            if (baseY > standRect.End.Y - 2f) continue;

            for (int c = 0; c < crowdCols; c++)
            {
                int seed = c * 31 + row * 97;
                float cx = standRect.Position.X + 10f + c * (standRect.Size.X - 20f) / Math.Max(1, crowdCols - 1);
                float bob = _reducedMotion ? 0f : ((_session?.Phase == RacePhase.FinalStretch || _session?.Phase == RacePhase.Finished)
                    ? MathF.Abs(MathF.Sin(t * 7f + seed * 0.4f)) * -3.5f
                    : MathF.Sin(t * 1.8f + seed * 0.3f) * 0.8f);
                var col = crowdPalette[seed % crowdPalette.Length];
                DrawCircle(new GodotVec2(cx, baseY + bob), 3.2f, col.Lightened(0.15f));
                DrawRect(new Rect2(cx - 4f, baseY + 3f + bob, 8f, 7f), col);
            }
        }

        // Focos del estadio en modo Nocturno
        if (_palette.Id == GamePaletteId.NocturnoTactico)
        {
            for (int i = 0; i < 4; i++)
            {
                float lx = standRect.Position.X + (i + 0.5f) * (standRect.Size.X / 4f);
                DrawCircle(new GodotVec2(lx, standRect.Position.Y + 4f), 26f, _palette.Accent with { A = 0.08f });
                DrawCircle(new GodotVec2(lx, standRect.Position.Y + 4f), 4f, Colors.White with { A = 0.85f });
            }
        }
    }

    private void DrawInfieldGardenAndPond(Rect2 trackRect, bool isHc)
    {
        float topY = trackRect.End.Y + 8f;
        float h = Size.Y - topY - 28f;
        if (h < 12f) return;

        var strip = new Rect2(trackRect.Position.X, topY, trackRect.Size.X, h);
        if (isHc)
        {
            DrawRect(strip, _palette.Surface);
            return;
        }

        Color infieldGrass = _palette.Id == GamePaletteId.NocturnoTactico
            ? new Color("#0E362D")
            : new Color("#1B5A37");
        DrawRect(strip, infieldGrass);

        // Laguna interior ovalada con borde claro y reflejo
        float pondCx = strip.Position.X + strip.Size.X * 0.50f;
        float pondCy = strip.Position.Y + strip.Size.Y * 0.52f;
        float pondRx = Math.Min(150f, strip.Size.X * 0.22f);
        float pondRy = Math.Max(7f, strip.Size.Y * 0.38f);
        DrawPuddleEllipse(new GodotVec2(pondCx, pondCy), pondRx + 4f, pondRy + 2f, new Color("#A3E635") with { A = 0.28f });
        DrawPuddleEllipse(new GodotVec2(pondCx, pondCy), pondRx, pondRy, new Color("#0E7490") with { A = 0.85f });
        DrawPuddleEllipse(new GodotVec2(pondCx - pondRx * 0.22f, pondCy - pondRy * 0.20f), pondRx * 0.55f, pondRy * 0.42f, new Color("#38BDF8") with { A = 0.32f });

        // Arbustos / jardín decorativo a ambos lados de la laguna
        Color bushDark = infieldGrass.Darkened(0.28f);
        Color bushLight = infieldGrass.Lightened(0.18f);
        for (int i = 0; i < 6; i++)
        {
            float bxL = strip.Position.X + 44f + i * ((pondCx - pondRx - strip.Position.X - 60f) / 6f);
            float bxR = pondCx + pondRx + 28f + i * ((strip.End.X - (pondCx + pondRx) - 60f) / 6f);
            float by = strip.Position.Y + strip.Size.Y * 0.50f;
            if (bxL < pondCx - pondRx - 16f)
            {
                DrawCircle(new GodotVec2(bxL, by), 7f, bushDark);
                DrawCircle(new GodotVec2(bxL - 1.5f, by - 1.5f), 4.5f, bushLight);
            }
            if (bxR < strip.End.X - 18f)
            {
                DrawCircle(new GodotVec2(bxR, by), 7f, bushDark);
                DrawCircle(new GodotVec2(bxR - 1.5f, by - 1.5f), 4.5f, bushLight);
            }
        }
    }

    private void DrawPuddleEllipse(GodotVec2 center, float rx, float ry, Color color)
    {
        const int segs = 20;
        var pts = new GodotVec2[segs];
        for (int i = 0; i < segs; i++)
        {
            float a = i * (Mathf.Tau / segs);
            pts[i] = new GodotVec2(center.X + MathF.Cos(a) * rx, center.Y + MathF.Sin(a) * ry);
        }
        DrawColoredPolygon(pts, color);
    }

    private void DrawRunningRail(float x0, float x1, float y, bool isUpper, bool isHc)
    {
        if (!isHc)
        {
            // Sombra proyectada por la baranda
            DrawLine(new GodotVec2(x0, y + (isUpper ? 4f : 5f)), new GodotVec2(x1, y + (isUpper ? 4f : 5f)),
                new Color(0f, 0f, 0f, 0.30f), 4.5f);
        }

        // Postes verticales de la baranda cada 48 px
        float postStep = 48f;
        float postOffsetY = isUpper ? -7f : 1f;
        for (float px = x0; px <= x1; px += postStep)
        {
            DrawRect(new Rect2(px - 2f, y + postOffsetY, 4f, 8f), _palette.RailColor.Darkened(isHc ? 0f : 0.14f));
        }

        // Barra horizontal superior
        DrawLine(new GodotVec2(x0, y), new GodotVec2(x1, y), _palette.RailColor, 4.2f);
        if (!isHc)
        {
            DrawLine(new GodotVec2(x0, y - 1f), new GodotVec2(x1, y - 1f), Colors.White with { A = 0.70f }, 1.2f);
        }
    }

    private void DrawHeaderStrip(Font font, Rect2 trackRect, TrackConfig track)
    {
        string leftTitle = $"HIPÓDROMO · {track.DisplaySummary.ToUpperInvariant()}";
        DrawString(font, new GodotVec2(trackRect.Position.X, 24f), leftTitle,
            HorizontalAlignment.Left, trackRect.Size.X - 260f, 16, _palette.Accent);

        if (_session != null)
        {
            string rightInfo = $"Carrera {_session.CurrentRaceNumber}/{_session.TotalRacesInFormat} · {_session.ElapsedSeconds:0.0} s";
            DrawString(font, new GodotVec2(trackRect.End.X - 260f, 24f), rightInfo,
                HorizontalAlignment.Right, 260f, 15, _palette.TextPrimary);
        }
    }

    private void DrawDistanceMarkers(Font font, Rect2 trackRect, float startX, float finishX, int distanceMeters, bool isHc)
    {
        int[] markers = { 800, 400, 200 };
        foreach (int remaining in markers)
        {
            if (remaining >= distanceMeters)
            {
                continue;
            }

            float progress = 1.0f - (float)remaining / distanceMeters;
            float x = Mathf.Lerp(startX, finishX, progress);
            DrawLine(
                new GodotVec2(x, trackRect.Position.Y),
                new GodotVec2(x, trackRect.End.Y),
                _palette.RailColor with { A = isHc ? 0.35f : 0.24f },
                1.8f);

            // Poste furlong con cartel indicador
            var sign = new Rect2(x - 21f, trackRect.Position.Y - 22f, 42f, 16f);
            DrawRect(sign, isHc ? _palette.Surface : new Color("#0F172A") with { A = 0.85f });
            DrawRect(sign, _palette.RailColor with { A = 0.7f }, filled: false, width: 1f);
            DrawString(font, new GodotVec2(x - 21f, trackRect.Position.Y - 10f), $"{remaining}m",
                HorizontalAlignment.Center, 42f, 11, _palette.TextPrimary);
        }
    }

    private void DrawStartingGate(Font font, Rect2 trackRect, float startX, int lanes, float laneHeight)
    {
        var gateBg = new Rect2(trackRect.Position.X + 4f, trackRect.Position.Y + 2f, 52f, trackRect.Size.Y - 4f);
        DrawRect(gateBg, new Color(0.10f, 0.14f, 0.18f, 0.74f));
        DrawRect(gateBg, _palette.RailColor with { A = 0.35f }, filled: false, width: 1.5f);
        DrawLine(new GodotVec2(startX, trackRect.Position.Y), new GodotVec2(startX, trackRect.End.Y), _palette.RailColor, 2.5f);

        for (int i = 0; i < lanes; i++)
        {
            float cy = trackRect.Position.Y + (i + 0.5f) * laneHeight;
            DrawString(font, new GodotVec2(trackRect.Position.X + 10f, cy + 5f), $"C{i + 1}",
                HorizontalAlignment.Center, 40f, 14, _palette.TextPrimary);
        }
    }

    private void DrawFinishGantry(Font font, Rect2 trackRect, float finishX, bool isHc)
    {
        const float cell = 12f;
        int rows = Math.Max(1, (int)MathF.Ceiling(trackRect.Size.Y / cell));
        for (int r = 0; r < rows; r++)
        {
            float y = trackRect.Position.Y + r * cell;
            float h = Math.Min(cell, trackRect.End.Y - y);
            DrawRect(new Rect2(finishX - cell * 0.5f, y, cell * 0.5f, h), r % 2 == 0 ? Colors.White : new Color("#0F172A"));
            DrawRect(new Rect2(finishX, y, cell * 0.5f, h), r % 2 == 0 ? new Color("#0F172A") : Colors.White);
        }

        // Pilares del pórtico
        var pillarColor = isHc ? _palette.RailColor : new Color("#E2E8F0");
        DrawRect(new Rect2(finishX - 4f, trackRect.Position.Y - 28f, 8f, 28f), pillarColor);
        DrawRect(new Rect2(finishX - 4f, trackRect.End.Y, 8f, 12f), pillarColor);

        // Viga superior del pórtico a cuadros con cámara foto-finish
        var beamRect = new Rect2(finishX - 30f, trackRect.Position.Y - 34f, 60f, 18f);
        DrawRect(beamRect, new Color("#0F172A"));
        for (int i = 0; i < 6; i++)
        {
            DrawRect(new Rect2(beamRect.Position.X + i * 10f, beamRect.Position.Y, 10f, 4f), i % 2 == 0 ? Colors.White : _palette.Accent);
        }
        DrawRect(beamRect, _palette.Accent, filled: false, width: 1.5f);
        DrawString(font, new GodotVec2(beamRect.Position.X, beamRect.Position.Y + 14f), "META",
            HorizontalAlignment.Center, 60f, 11, Colors.White);

        // Lente de cámara foto-finish
        Color laser = _replayActive || _session?.Phase == RacePhase.Finished
            ? _palette.Critical
            : _palette.Accent with { A = 0.72f };
        DrawCircle(new GodotVec2(finishX, trackRect.Position.Y - 12f), 4f, laser);
        DrawLine(new GodotVec2(finishX, trackRect.Position.Y - 4f), new GodotVec2(finishX, trackRect.End.Y + 4f), laser, 2.2f);
    }

    private void DrawRainOverlay(Rect2 trackRect, bool heavy)
    {
        int count = heavy ? 44 : 26;
        float t = (float)Time.GetTicksMsec() / 1000.0f;
        Color rainColor = heavy
            ? new Color(0.75f, 0.85f, 0.95f, 0.24f)
            : new Color(0.80f, 0.90f, 1.0f, 0.16f);

        for (int i = 0; i < count; i++)
        {
            float rx = trackRect.Position.X + ((i * 97f + t * 210f) % trackRect.Size.X);
            float ry = trackRect.Position.Y + ((i * 53f + t * 440f) % trackRect.Size.Y);
            DrawLine(new GodotVec2(rx, ry), new GodotVec2(rx - 8f, ry + 18f), rainColor, 1.4f);
        }
    }

    private void DrawRunners(Font font, Rect2 trackRect, float startX, float finishX, int lanes, float laneHeight, bool isHc)
    {
        if (_session == null || _session.Runners.Count == 0)
        {
            return;
        }

        Dictionary<string, PhotoFinishRunnerSnapshot>? replayMap = null;
        if (_replayActive)
        {
            replayMap = SampleReplayFrame(_replayTimeMs);
        }

        foreach (var r in _session.Runners)
        {
            double progress = r.Progress;
            bool isSprinting = r.IsSprinting;
            bool isBonked = r.IsBonked;
            bool isDrafting = r.IsDrafting;
            int rank = r.Rank;

            if (replayMap != null && replayMap.TryGetValue(r.Profile.Id, out var snap))
            {
                progress = snap.Progress;
                isSprinting = snap.IsSprinting;
                isBonked = snap.IsBonked;
                isDrafting = snap.IsDrafting;
                rank = snap.Rank;
            }

            float x = Mathf.Lerp(startX, finishX, (float)Math.Clamp(progress, 0.0, 1.0));
            float cy = trackRect.Position.Y + (r.Lane + 0.5f) * laneHeight;
            float bob = _reducedMotion
                ? 0f
                : MathF.Sin((float)r.StridePhase * 2.2f) * (isSprinting ? 4.4f : 2.8f);
            float horseScale = Math.Clamp(laneHeight / 66.0f, 0.68f, 1.25f);
            var pos = new GodotVec2(x, cy + bob);

            var silkColor = new Color(r.Profile.ColorHex);
            var coatColor = new Color(r.Profile.CoatHex);
            var maneColor = new Color(r.Profile.ManeHex);
            DrawHorseVector(font, pos, cy + 16f * horseScale, horseScale, coatColor, maneColor, silkColor,
                r.Profile.Pattern, r.Profile.NumberCode, (float)r.StridePhase, isSprinting, isBonked, r.IsPlayerSelected, isHc);

            // Etiqueta compacta junto al caballo
            string statusTag = isBonked ? " [FAT]" : isSprinting ? " [SPRINT]" : isDrafting ? " [REB]" : "";
            string labelText = $"#{rank} {r.DisplayName}{statusTag}";
            float labelX = progress > 0.72 ? x - 185f : x + 38f * horseScale;
            HorizontalAlignment align = progress > 0.72 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            DrawString(font, new GodotVec2(labelX, cy - laneHeight * 0.16f), labelText,
                align, 150f, 12, r.IsPlayerSelected ? _palette.Selected : _palette.TextPrimary);

            // Barra delgada de energía bajo el caballo en Grand Prix Táctico
            if (_session.Mode == RaceMode.GrandPrixTactico)
            {
                float barW = 48f * horseScale;
                float barX = x - barW * 0.5f;
                float barY = cy + laneHeight * 0.30f;
                float ratio = (float)r.StaminaRatio;
                DrawRect(new Rect2(barX, barY, barW, 4f), new Color(0f, 0f, 0f, 0.55f));
                Color barColor = isBonked ? _palette.Critical : ratio < 0.30f ? _palette.Warning : _palette.Success;
                DrawRect(new Rect2(barX, barY, barW * ratio, 4f), barColor);
            }
        }
    }

    private void DrawHorseVector(
        Font font,
        GodotVec2 center,
        float groundY,
        float scale,
        Color coatColor,
        Color maneColor,
        Color silkColor,
        SilkPattern pattern,
        string numberCode,
        float stridePhase,
        bool isSprinting,
        bool isBonked,
        bool isSelected,
        bool isHc)
    {
        float phase = _reducedMotion ? 0.5f : stridePhase * 2.2f;
        float swingA = MathF.Sin(phase);
        float swingB = MathF.Sin(phase + MathF.PI);
        float headBob = _reducedMotion ? 0f : MathF.Sin(phase - 0.6f) * (isSprinting ? 3.2f : 2.0f);

        Color coat = isBonked ? coatColor.Darkened(0.22f) : coatColor;
        Color coatDark = coat.Darkened(0.26f);
        Color coatLight = coat.Lightened(0.16f);
        Color mane = isBonked ? maneColor.Darkened(0.22f) : maneColor;
        float lum = 0.299f * coat.R + 0.587f * coat.G + 0.114f * coat.B;
        Color outline = lum > 0.55f ? new Color(0.08f, 0.10f, 0.14f, 0.85f) : new Color(0.96f, 0.98f, 1.0f, 0.50f);

        // Sombra de contacto ovalada en el suelo
        float shadowStretch = 1.0f + MathF.Abs(swingA) * 0.22f;
        DrawPuddleEllipse(new GodotVec2(center.X, groundY), 21f * scale * shadowStretch, 5.2f * scale, new Color(0f, 0f, 0f, 0.30f));

        // Estela de sprint
        if (isSprinting && !_reducedMotion)
        {
            DrawLine(center + new GodotVec2(-48f * scale, -3f * scale), center + new GodotVec2(-20f * scale, -3f * scale), _palette.Accent, 2.6f);
            DrawLine(center + new GodotVec2(-42f * scale, 5f * scale), center + new GodotVec2(-22f * scale, 5f * scale), _palette.Selected, 2.0f);
        }

        // Helper para pata articulada de 2 segmentos (muslo/hombro + caña/casco)
        void DrawArticulatedLeg(GodotVec2 hip, float thighAngle, float shinBend, Color col, float w)
        {
            var knee = hip + new GodotVec2(MathF.Sin(thighAngle) * 8.5f * scale, MathF.Cos(thighAngle) * 8.5f * scale);
            var hoof = knee + new GodotVec2(MathF.Sin(thighAngle + shinBend) * 8.0f * scale, MathF.Cos(thighAngle + shinBend) * 8.0f * scale);
            DrawLine(hip, knee, col, w, true);
            DrawLine(knee, hoof, col.Darkened(0.12f), w * 0.82f, true);
            DrawCircle(hoof, Math.Max(1.3f, 1.7f * scale), new Color("#111827"));
        }

        // Patas traseras (lejano -> cercano)
        var backHip = center + new GodotVec2(-14f * scale, 3f * scale);
        var frontShoulder = center + new GodotVec2(12f * scale, 3f * scale);
        DrawArticulatedLeg(backHip + new GodotVec2(1f * scale, -1f * scale), -0.30f + swingB * 0.65f, -0.45f - MathF.Max(0f, -swingB) * 0.5f, coatDark, 3.3f * scale);
        DrawArticulatedLeg(frontShoulder + new GodotVec2(-1f * scale, -1f * scale), 0.25f + swingA * 0.72f, 0.35f + MathF.Max(0f, -swingA) * 0.55f, coatDark, 3.2f * scale);

        // Cola ondulante de varios mechones
        float tailWave = _reducedMotion ? 0f : MathF.Sin(phase * 0.9f) * 3.5f * scale;
        var tailBase = center + new GodotVec2(-18f * scale, -3f * scale);
        var tailMid = center + new GodotVec2(-27f * scale, (isSprinting ? -2f : 1f) * scale + tailWave * 0.6f);
        var tailTip = center + new GodotVec2(-34f * scale, 5f * scale + tailWave);
        DrawLine(tailBase, tailMid, mane, 4.2f * scale, true);
        DrawLine(tailMid, tailTip, mane.Darkened(0.10f), 2.8f * scale, true);

        // Cuerpo principal con volumen 2.5D
        var bodyPts = new GodotVec2[]
        {
            center + new GodotVec2(-19f * scale, -3f * scale),
            center + new GodotVec2(-8f * scale, -7f * scale),
            center + new GodotVec2(12f * scale, -6.5f * scale),
            center + new GodotVec2(19f * scale, 3f * scale),
            center + new GodotVec2(8f * scale, 6.8f * scale),
            center + new GodotVec2(-15f * scale, 6.2f * scale)
        };
        DrawColoredPolygon(bodyPts, coat);
        if (!isHc)
        {
            // Brillo dorsal suave
            DrawLine(center + new GodotVec2(-12f * scale, -5f * scale), center + new GodotVec2(11f * scale, -4.5f * scale), coatLight, 2.2f * scale, true);
        }
        DrawPolyline(new[] { bodyPts[0], bodyPts[1], bodyPts[2], bodyPts[3], bodyPts[4], bodyPts[5], bodyPts[0] }, outline, 1.2f, true);

        // Patas cercanas (frente visual)
        DrawArticulatedLeg(backHip, -0.30f + swingA * 0.72f, -0.45f - MathF.Max(0f, -swingA) * 0.55f, coat, 3.5f * scale);
        DrawArticulatedLeg(frontShoulder, 0.25f + swingB * 0.76f, 0.35f + MathF.Max(0f, -swingB) * 0.60f, coat, 3.4f * scale);

        // Cuello y cabeza esculpida con cabeceo rítmico
        var headShift = new GodotVec2(0f, headBob * scale);
        var neckPts = new GodotVec2[]
        {
            center + new GodotVec2(10f * scale, -4f * scale),
            center + new GodotVec2(21f * scale, -14.5f * scale) + headShift,
            center + new GodotVec2(26f * scale, -12.5f * scale) + headShift,
            center + new GodotVec2(32f * scale, -8.5f * scale) + headShift,
            center + new GodotVec2(29f * scale, -3.5f * scale) + headShift,
            center + new GodotVec2(16f * scale, 3f * scale)
        };
        DrawColoredPolygon(neckPts, coat);
        DrawPolyline(new[] { neckPts[0], neckPts[1], neckPts[2], neckPts[3], neckPts[4], neckPts[5], neckPts[0] }, outline, 1.15f, true);

        // Oreja y ojo
        var earTip = center + new GodotVec2(22.5f * scale, -18.5f * scale) + headShift;
        DrawLine(center + new GodotVec2(21.5f * scale, -13.5f * scale) + headShift, earTip, coatDark, 2.2f * scale, true);
        DrawCircle(center + new GodotVec2(24.5f * scale, -9.8f * scale) + headShift, Math.Max(1.0f, 1.3f * scale), Colors.Black);

        // Crin flotante a lo largo del cuello
        DrawLine(center + new GodotVec2(10f * scale, -5f * scale),
            center + new GodotVec2(19.5f * scale, -14.5f * scale) + headShift, mane, 3.4f * scale, true);
        if (!_reducedMotion)
        {
            DrawLine(center + new GodotVec2(12f * scale, -7f * scale),
                center + new GodotVec2(7f * scale, -10.5f * scale + tailWave * 0.4f), mane, 2.2f * scale, true);
        }

        // Rienda / brida discreta
        DrawLine(center + new GodotVec2(29f * scale, -5.5f * scale) + headShift,
            center + new GodotVec2(7f * scale, -10.5f * scale), new Color("#1F2937"), 1.0f, true);

        // Mantilla / chaquetilla con patrón geométrico accesible + dorsal numérico
        var saddleRect = new Rect2(center.X - 11f * scale, center.Y - 10.5f * scale, 20f * scale, 12f * scale);
        DrawRect(saddleRect, silkColor);
        DrawSilkPattern(saddleRect, pattern);
        DrawRect(saddleRect, isSelected ? _palette.Selected : Colors.White with { A = 0.85f }, filled: false, width: 1.4f);

        int numSize = Math.Max(8, (int)(8.8f * scale));
        var numBg = new Rect2(center.X - 10f * scale, center.Y - 3.5f * scale, 12f * scale, 9f * scale);
        DrawRect(numBg, Colors.White with { A = 0.90f });
        DrawString(font, new GodotVec2(numBg.Position.X, numBg.End.Y - 1f), numberCode,
            HorizontalAlignment.Center, numBg.Size.X, numSize, new Color("#0F172A"));

        // Jinete inclinado en pose de galope (torso, brazos, casco con visera)
        var jockeyPos = center + new GodotVec2(2.5f * scale, -15.5f * scale + headBob * 0.35f * scale);
        DrawLine(center + new GodotVec2(-1f * scale, -9f * scale), jockeyPos, silkColor, 4.2f * scale, true);
        DrawLine(jockeyPos, center + new GodotVec2(10f * scale, -12f * scale), silkColor.Darkened(0.15f), 2.3f * scale, true);
        DrawCircle(jockeyPos + new GodotVec2(1.5f * scale, -2.5f * scale), 4.2f * scale, silkColor);
        DrawArc(jockeyPos + new GodotVec2(1.5f * scale, -2.5f * scale), 4.3f * scale, 0f, Mathf.Tau, 12, Colors.White, 1.1f);
        DrawLine(jockeyPos + new GodotVec2(4.0f * scale, -2.2f * scale), jockeyPos + new GodotVec2(7.5f * scale, -1.6f * scale), Colors.White, 1.6f * scale, true);
    }

    private void DrawSilkPattern(Rect2 rect, SilkPattern pattern)
    {
        Color ink = new Color("#0F172A") with { A = 0.82f };
        switch (pattern)
        {
            case SilkPattern.Stripes:
                DrawLine(new GodotVec2(rect.Position.X + rect.Size.X * 0.33f, rect.Position.Y),
                    new GodotVec2(rect.Position.X + rect.Size.X * 0.33f, rect.End.Y), Colors.White, 2f);
                DrawLine(new GodotVec2(rect.Position.X + rect.Size.X * 0.66f, rect.Position.Y),
                    new GodotVec2(rect.Position.X + rect.Size.X * 0.66f, rect.End.Y), Colors.White, 2f);
                break;
            case SilkPattern.Hoops:
                DrawLine(new GodotVec2(rect.Position.X, rect.GetCenter().Y),
                    new GodotVec2(rect.End.X, rect.GetCenter().Y), Colors.White, 2.2f);
                break;
            case SilkPattern.Diamonds:
                var c = rect.GetCenter();
                var d = new GodotVec2[]
                {
                    new(c.X, rect.Position.Y + 1f),
                    new(c.X + rect.Size.X * 0.25f, c.Y),
                    new(c.X, rect.End.Y - 1f),
                    new(c.X - rect.Size.X * 0.25f, c.Y)
                };
                DrawColoredPolygon(d, Colors.White);
                break;
            case SilkPattern.Chevrons:
                var m = rect.GetCenter();
                DrawLine(new GodotVec2(rect.Position.X + 2f, rect.End.Y - 2f), new GodotVec2(m.X, rect.Position.Y + 2f), Colors.White, 2f);
                DrawLine(new GodotVec2(m.X, rect.Position.Y + 2f), new GodotVec2(rect.End.X - 2f, rect.End.Y - 2f), Colors.White, 2f);
                break;
            case SilkPattern.Stars:
                DrawCircle(rect.GetCenter(), Math.Min(rect.Size.X, rect.Size.Y) * 0.26f, Colors.White);
                DrawCircle(rect.GetCenter(), Math.Min(rect.Size.X, rect.Size.Y) * 0.12f, ink);
                break;
        }
    }

    private Dictionary<string, PhotoFinishRunnerSnapshot> SampleReplayFrame(double timeMs)
    {
        var frames = _session!.PhotoFinishFrames;
        var a = frames[0];
        var b = frames[^1];

        for (int i = 0; i < frames.Count - 1; i++)
        {
            if (timeMs >= frames[i].RaceTimeMs && timeMs <= frames[i + 1].RaceTimeMs)
            {
                a = frames[i];
                b = frames[i + 1];
                break;
            }
        }

        double span = Math.Max(1.0, b.RaceTimeMs - a.RaceTimeMs);
        double t = Math.Clamp((timeMs - a.RaceTimeMs) / span, 0.0, 1.0);
        var mapB = b.Runners.ToDictionary(r => r.HorseId, StringComparer.OrdinalIgnoreCase);
        var result = new Dictionary<string, PhotoFinishRunnerSnapshot>(StringComparer.OrdinalIgnoreCase);

        foreach (var ra in a.Runners)
        {
            if (mapB.TryGetValue(ra.HorseId, out var rb))
            {
                result[ra.HorseId] = ra with
                {
                    Progress = ra.Progress + (rb.Progress - ra.Progress) * t,
                    Stamina = ra.Stamina + (rb.Stamina - ra.Stamina) * t,
                    Rank = t >= 0.5 ? rb.Rank : ra.Rank,
                    IsSprinting = t >= 0.5 ? rb.IsSprinting : ra.IsSprinting,
                    IsBonked = t >= 0.5 ? rb.IsBonked : ra.IsBonked,
                    IsDrafting = t >= 0.5 ? rb.IsDrafting : ra.IsDrafting
                };
            }
            else
            {
                result[ra.HorseId] = ra;
            }
        }

        return result;
    }

    private void DrawAnimatedDashedRect(Rect2 rect, Color color, float width)
    {
        DrawDashedLine(rect.Position, new GodotVec2(rect.End.X, rect.Position.Y), color, width, 12f, 7f);
        DrawDashedLine(new GodotVec2(rect.End.X, rect.Position.Y), rect.End, color, width, 12f, 7f);
        DrawDashedLine(rect.End, new GodotVec2(rect.Position.X, rect.End.Y), color, width, 12f, 7f);
        DrawDashedLine(new GodotVec2(rect.Position.X, rect.End.Y), rect.Position, color, width, 12f, 7f);
    }

    private void DrawDashedLine(GodotVec2 from, GodotVec2 to, Color color, float width, float dash, float gap)
    {
        var delta = to - from;
        float length = delta.Length();
        if (length < 1f)
        {
            return;
        }

        var dir = delta / length;
        float cycle = dash + gap;
        float offset = _reducedMotion ? 0f : _dashPhase % cycle;
        float dist = -offset;

        while (dist < length)
        {
            float s = Math.Max(0f, dist);
            float e = Math.Min(length, dist + dash);
            if (e > s)
            {
                DrawLine(from + dir * s, from + dir * e, color, width, antialiased: true);
            }
            dist += cycle;
        }
    }
}
