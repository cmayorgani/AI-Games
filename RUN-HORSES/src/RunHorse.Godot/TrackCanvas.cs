using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RunHorse.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RunHorse.GodotUi;

/// <summary>
/// Lienzo 2D de la pista hípica con superficies/clima, caballos vectoriales con chaquetillas geométricas,
/// partículas de polvo/barro, borde punteado animado en el carril seleccionado y repetición Foto-Finish 0.5x.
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
        QueueRedraw();
    }

    public bool StartPhotoFinishReplay()
    {
        if (_session == null || _session.PhotoFinishFrames.Count < 2)
        {
            return false;
        }

        _replayMaxTimeMs = _session.PhotoFinishFrames[^1].RaceTimeMs;
        // Mostrar los últimos 28% de la carrera (recta final + llegada) en cámara lenta 0.5x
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
        int laneIdx = Mathf.Clamp((int)((mb.Position.Y - trackRect.Position.Y) / laneHeight), 0, lanes - 1);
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
            _flashAlpha = Math.Max(0f, _flashAlpha - dt * 2.2f);
        }

        if (_session != null)
        {
            bool finishedNow = _session.Phase == RacePhase.Finished;
            if (finishedNow && !_wasFinished && !_reducedMotion)
            {
                _flashAlpha = 0.65f;
            }
            _wasFinished = finishedNow;

            if (_replayActive)
            {
                // Cámara lenta 0.5x sobre la recta final en tiempo visual
                double replayStepMs = delta * _session.VisualTimeScale * 500.0;
                _replayTimeMs += replayStepMs;
                if (_replayTimeMs >= _replayMaxTimeMs)
                {
                    _replayTimeMs = _replayMaxTimeMs;
                    _replayActive = false;
                    if (!_reducedMotion)
                    {
                        _flashAlpha = 0.55f;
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
        if (_particleEmitAccum < 0.045f)
        {
            return;
        }
        _particleEmitAccum = 0f;

        var trackRect = ComputeTrackRect();
        float laneHeight = trackRect.Size.Y / Math.Max(1, _session.Runners.Count);
        float startX = trackRect.Position.X + 74f;
        float finishX = trackRect.End.X - 72f;
        Color dustColor = _session.Track.Condition switch
        {
            TrackCondition.Barro => new Color(0.28f, 0.19f, 0.11f, 0.72f),
            TrackCondition.Humedo => new Color(0.55f, 0.65f, 0.68f, 0.52f),
            _ => _session.Track.Surface == TrackSurface.Arena
                ? new Color(0.84f, 0.67f, 0.45f, 0.55f)
                : new Color(0.75f, 0.85f, 0.72f, 0.35f)
        };

        var rng = Random.Shared;
        foreach (var r in _session.Runners)
        {
            if (r.Finished || r.CurrentSpeedMps < 2f)
            {
                continue;
            }

            float x = Mathf.Lerp(startX, finishX, (float)r.Progress);
            float y = trackRect.Position.Y + (r.Lane + 0.5f) * laneHeight + laneHeight * 0.24f;
            int count = r.IsSprinting ? 2 : 1;
            for (int i = 0; i < count; i++)
            {
                _particles.Add(new DustParticle
                {
                    Position = new GodotVec2(x - 18f - (float)rng.NextDouble() * 10f, y + (float)(rng.NextDouble() - 0.5) * 6f),
                    Velocity = new GodotVec2(-60f - (float)rng.NextDouble() * 75f, -15f - (float)rng.NextDouble() * 28f),
                    Life = 0f,
                    MaxLife = 0.28f + (float)rng.NextDouble() * 0.22f,
                    Radius = r.IsSprinting ? 4.5f : 3.0f,
                    Color = dustColor
                });
            }
        }

        if (_particles.Count > 180)
        {
            _particles.RemoveRange(0, _particles.Count - 180);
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
            p.Velocity *= 0.94f;
            _particles[i] = p;
        }
    }

    private Rect2 ComputeTrackRect()
    {
        const float marginX = 24f;
        const float marginTop = 58f;
        const float marginBottom = 42f;
        return new Rect2(
            marginX,
            marginTop,
            Math.Max(220f, Size.X - marginX * 2f),
            Math.Max(180f, Size.Y - marginTop - marginBottom));
    }

    public override void _Draw()
    {
        var font = ThemeDB.FallbackFont;
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);

        var trackRect = ComputeTrackRect();
        var track = _session?.Track ?? TrackConfig.Default;

        // Grada superior y marco exterior
        DrawHeaderStrip(font, trackRect, track);

        // Superficie base y clima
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
            baseColor = baseColor.Darkened(0.28f).Lerp(new Color("#3B2818"), 0.35f);
            stripeColor = stripeColor.Darkened(0.28f).Lerp(new Color("#2C1D11"), 0.35f);
        }

        DrawRect(trackRect, baseColor);

        int lanes = Math.Max(4, _session?.Runners.Count ?? _session?.LaneCount ?? 6);
        float laneHeight = trackRect.Size.Y / lanes;
        float startX = trackRect.Position.X + 74f;
        float finishX = trackRect.End.X - 72f;

        // Carriles alternados
        for (int i = 0; i < lanes; i++)
        {
            var laneRect = new Rect2(trackRect.Position.X, trackRect.Position.Y + i * laneHeight, trackRect.Size.X, laneHeight);
            if (i % 2 == 1)
            {
                DrawRect(laneRect, stripeColor);
            }

            // Charcos sutiles si está húmedo o con barro
            if (track.Condition is TrackCondition.Humedo or TrackCondition.Barro)
            {
                Color puddle = track.Condition == TrackCondition.Barro
                    ? new Color(0.20f, 0.14f, 0.08f, 0.34f)
                    : new Color(0.65f, 0.80f, 0.90f, 0.16f);
                float px = trackRect.Position.X + 160f + ((i * 193) % Math.Max(120, (int)(trackRect.Size.X - 280f)));
                float py = laneRect.Position.Y + laneHeight * 0.55f;
                DrawCircle(new GodotVec2(px, py), Math.Min(laneHeight * 0.24f, 22f), puddle);
            }

            // Separadores de carril
            if (i > 0)
            {
                DrawLine(
                    new GodotVec2(trackRect.Position.X, laneRect.Position.Y),
                    new GodotVec2(trackRect.End.X, laneRect.Position.Y),
                    _palette.RailColor with { A = 0.28f },
                    1.5f);
            }
        }

        // Barandas blancas superior e inferior
        DrawLine(trackRect.Position, new GodotVec2(trackRect.End.X, trackRect.Position.Y), _palette.RailColor, 4f);
        DrawLine(new GodotVec2(trackRect.Position.X, trackRect.End.Y), trackRect.End, _palette.RailColor, 4f);

        // Marcadores de distancia (800m / 400m / 200m)
        DrawDistanceMarkers(font, trackRect, startX, finishX, track.DistanceMeters);

        // Arrancadero (izquierda) y línea de meta con láser (derecha)
        DrawStartingGate(font, trackRect, startX, lanes, laneHeight);
        DrawFinishLine(font, trackRect, finishX);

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
                DrawRect(selRect, _palette.Selected with { A = 0.11f });
                DrawAnimatedDashedRect(selRect, _palette.Selected, 3.2f);
            }
        }

        // Partículas de polvo / barro detrás de los cascos
        foreach (var p in _particles)
        {
            float alpha = (1f - p.Life / p.MaxLife) * p.Color.A;
            DrawCircle(p.Position, p.Radius, p.Color with { A = alpha });
        }

        // Lluvia diagonal suave cuando está Húmedo o Barro (si no hay ReducedMotion)
        if (!_reducedMotion && track.Condition is TrackCondition.Humedo or TrackCondition.Barro)
        {
            DrawRainOverlay(trackRect, track.Condition == TrackCondition.Barro);
        }

        // Caballos vectoriales
        DrawRunners(font, trackRect, startX, finishX, lanes, laneHeight);

        // Etiqueta inferior informativa
        string footer = _replayActive
            ? $"FOTO-FINISH · CÁMARA LENTA 0.5x · {_replayTimeMs / 1000.0:0.00} s / {_replayMaxTimeMs / 1000.0:0.00} s"
            : _session == null
                ? "Configura tu carrera para comenzar."
                : _session.Phase == RacePhase.Finished
                    ? $"Meta alcanzada · Clic en un carril para seleccionar · Pulsa 'Foto-Finish 0.5x' para repetir la llegada"
                    : _session.Mode == RaceMode.GrandPrixTactico
                        ? "Grand Prix Táctico · Espacio: Sprint de tu caballo seleccionado · Clic en un carril para cambiar enfoque"
                        : "Sorteo Justo CSPRNG · 100% equiprobable sin favoritos ocultos · Clic en un carril para resaltar";
        DrawString(font, new GodotVec2(trackRect.Position.X, Size.Y - 14f), footer,
            HorizontalAlignment.Left, trackRect.Size.X, 14, _palette.TextMuted);

        // Destello breve de cámara Foto-Finish
        if (_flashAlpha > 0.01f)
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), new Color(1f, 1f, 1f, _flashAlpha));
        }

        // Marco sutil de repetición Foto-Finish
        if (_replayActive)
        {
            DrawRect(trackRect, new Color(0f, 0f, 0f, 0.08f));
            var badgeRect = new Rect2(trackRect.End.X - 240f, trackRect.Position.Y - 38f, 232f, 28f);
            DrawRect(badgeRect, _palette.Critical);
            DrawString(font, new GodotVec2(badgeRect.Position.X + 12f, badgeRect.Position.Y + 19f),
                "● REPLAY FOTO-FINISH 0.5x", HorizontalAlignment.Left, 210f, 13, Colors.White);
        }
    }

    private void DrawHeaderStrip(Font font, Rect2 trackRect, TrackConfig track)
    {
        string leftTitle = $"HIPÓDROMO · {track.DisplaySummary.ToUpperInvariant()}";
        DrawString(font, new GodotVec2(trackRect.Position.X, 34f), leftTitle,
            HorizontalAlignment.Left, trackRect.Size.X - 260f, 17, _palette.Accent);

        if (_session != null)
        {
            string rightInfo = $"Carrera {_session.CurrentRaceNumber}/{_session.TotalRacesInFormat} · {_session.ElapsedSeconds:0.0} s";
            DrawString(font, new GodotVec2(trackRect.End.X - 260f, 34f), rightInfo,
                HorizontalAlignment.Right, 260f, 16, _palette.TextPrimary);
        }
    }

    private void DrawDistanceMarkers(Font font, Rect2 trackRect, float startX, float finishX, int distanceMeters)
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
                _palette.RailColor with { A = 0.25f },
                2f);
            DrawString(font, new GodotVec2(x - 24f, trackRect.Position.Y - 8f), $"{remaining}m",
                HorizontalAlignment.Center, 48f, 13, _palette.TextMuted);
        }
    }

    private void DrawStartingGate(Font font, Rect2 trackRect, float startX, int lanes, float laneHeight)
    {
        var gateBg = new Rect2(trackRect.Position.X + 4f, trackRect.Position.Y + 2f, 52f, trackRect.Size.Y - 4f);
        DrawRect(gateBg, new Color(0.12f, 0.16f, 0.20f, 0.65f));
        DrawLine(new GodotVec2(startX, trackRect.Position.Y), new GodotVec2(startX, trackRect.End.Y), _palette.RailColor, 2.5f);

        for (int i = 0; i < lanes; i++)
        {
            float cy = trackRect.Position.Y + (i + 0.5f) * laneHeight;
            DrawString(font, new GodotVec2(trackRect.Position.X + 10f, cy + 5f), $"C{i + 1}",
                HorizontalAlignment.Center, 40f, 14, _palette.TextPrimary);
        }
    }

    private void DrawFinishLine(Font font, Rect2 trackRect, float finishX)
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

        // Línea láser de Foto-Finish
        Color laser = _replayActive || _session?.Phase == RacePhase.Finished
            ? _palette.Critical
            : _palette.Accent with { A = 0.72f };
        DrawLine(new GodotVec2(finishX, trackRect.Position.Y - 4f), new GodotVec2(finishX, trackRect.End.Y + 4f), laser, 2.5f);
        DrawString(font, new GodotVec2(finishX - 24f, trackRect.Position.Y - 8f), "META",
            HorizontalAlignment.Center, 48f, 13, _palette.Accent);
    }

    private void DrawRainOverlay(Rect2 trackRect, bool heavy)
    {
        int count = heavy ? 42 : 24;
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

    private void DrawRunners(Font font, Rect2 trackRect, float startX, float finishX, int lanes, float laneHeight)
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
                : MathF.Sin((float)r.StridePhase * 2.1f) * (isSprinting ? 4.2f : 2.6f);
            float horseScale = Mathf.Clamp(laneHeight / 68.0f, 0.68f, 1.25f);
            var pos = new GodotVec2(x, cy + bob);

            var silkColor = new Color(r.Profile.ColorHex);
            var coatColor = new Color(r.Profile.CoatHex);
            var maneColor = new Color(r.Profile.ManeHex);
            DrawHorseVector(pos, horseScale, coatColor, maneColor, silkColor, r.Profile.Pattern, (float)r.StridePhase, isSprinting, isBonked, r.IsPlayerSelected);

            // Etiqueta compacta junto al caballo (posición, nombre y estado táctico)
            string statusTag = isBonked ? " [FAT]" : isSprinting ? " [SPRINT]" : isDrafting ? " [REB]" : "";
            string labelText = $"#{rank} {r.DisplayName}{statusTag}";
            float labelX = progress > 0.72 ? x - 185f : x + 36f * horseScale;
            HorizontalAlignment align = progress > 0.72 ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            DrawString(font, new GodotVec2(labelX, cy - laneHeight * 0.18f), labelText,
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
        GodotVec2 center,
        float scale,
        Color coatColor,
        Color maneColor,
        Color silkColor,
        SilkPattern pattern,
        float stridePhase,
        bool isSprinting,
        bool isBonked,
        bool isSelected)
    {
        float swing = _reducedMotion ? 0.35f : MathF.Sin(stridePhase * 2.1f);
        float swingOpp = -swing;

        Color coat = isBonked ? coatColor.Darkened(0.22f) : coatColor;
        Color coatDark = coat.Darkened(0.24f);
        Color mane = isBonked ? maneColor.Darkened(0.22f) : maneColor;
        float lum = 0.299f * coat.R + 0.587f * coat.G + 0.114f * coat.B;
        Color outline = lum > 0.55f ? new Color(0.08f, 0.10f, 0.14f, 0.85f) : new Color(0.96f, 0.98f, 1.0f, 0.55f);

        // Sombra suave
        DrawCircle(center + new GodotVec2(0, 15f * scale), 15f * scale, new Color(0f, 0f, 0f, 0.25f));

        // Estela de sprint
        if (isSprinting && !_reducedMotion)
        {
            DrawLine(center + new GodotVec2(-46f * scale, -2f * scale), center + new GodotVec2(-20f * scale, -2f * scale), _palette.Accent, 2.5f);
            DrawLine(center + new GodotVec2(-40f * scale, 6f * scale), center + new GodotVec2(-22f * scale, 6f * scale), _palette.Selected, 2.0f);
        }

        // Patas animadas
        var backHip = center + new GodotVec2(-14f * scale, 4f * scale);
        var frontShoulder = center + new GodotVec2(12f * scale, 4f * scale);
        DrawLine(backHip, backHip + new GodotVec2((-8f + swing * 11f) * scale, 14f * scale), coatDark, 3.2f * scale);
        DrawLine(backHip, backHip + new GodotVec2((2f + swingOpp * 10f) * scale, 13f * scale), coat, 2.8f * scale);
        DrawLine(frontShoulder, frontShoulder + new GodotVec2((6f + swingOpp * 12f) * scale, 14f * scale), coatDark, 3.2f * scale);
        DrawLine(frontShoulder, frontShoulder + new GodotVec2((12f + swing * 12f) * scale, 13f * scale), coat, 2.8f * scale);

        // Cola con color de crin propio
        DrawLine(center + new GodotVec2(-18f * scale, -3f * scale),
            center + new GodotVec2(-30f * scale, (3f + swing * 2.5f) * scale), mane, 3.8f * scale);

        // Cuerpo principal del caballo con contorno de alto contraste
        var bodyPts = new GodotVec2[]
        {
            center + new GodotVec2(-19f * scale, -4f * scale),
            center + new GodotVec2(14f * scale, -6f * scale),
            center + new GodotVec2(19f * scale, 4f * scale),
            center + new GodotVec2(-16f * scale, 6f * scale)
        };
        DrawColoredPolygon(bodyPts, coat);
        DrawPolyline(new[] { bodyPts[0], bodyPts[1], bodyPts[2], bodyPts[3], bodyPts[0] }, outline, 1.3f, true);

        // Cuello y cabeza
        var neckPts = new GodotVec2[]
        {
            center + new GodotVec2(10f * scale, -4f * scale),
            center + new GodotVec2(22f * scale, -14f * scale),
            center + new GodotVec2(31f * scale, -9f * scale),
            center + new GodotVec2(27f * scale, -3f * scale),
            center + new GodotVec2(16f * scale, 3f * scale)
        };
        DrawColoredPolygon(neckPts, coat);
        DrawPolyline(new[] { neckPts[0], neckPts[1], neckPts[2], neckPts[3], neckPts[4], neckPts[0] }, outline, 1.2f, true);

        // Crin a lo largo del cuello
        DrawLine(center + new GodotVec2(11f * scale, -5f * scale),
            center + new GodotVec2(21f * scale, -14f * scale), mane, 3.2f * scale, true);

        // Chaquetilla (seda) + patrón geométrico accesible sobre la montura
        var saddleRect = new Rect2(center.X - 10f * scale, center.Y - 11f * scale, 18f * scale, 11f * scale);
        DrawRect(saddleRect, silkColor);
        DrawSilkPattern(saddleRect, pattern);
        DrawRect(saddleRect, isSelected ? _palette.Selected : Colors.White with { A = 0.8f }, filled: false, width: 1.5f);

        // Jinete compacto (casco + torso)
        DrawCircle(center + new GodotVec2(1f * scale, -15f * scale), 4.6f * scale, silkColor);
        DrawArc(center + new GodotVec2(1f * scale, -15f * scale), 4.8f * scale, 0f, Mathf.Tau, 12, Colors.White, 1.2f);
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
            float s = Mathf.Max(0f, dist);
            float e = Mathf.Min(length, dist + dash);
            if (e > s)
            {
                DrawLine(from + dir * s, from + dir * e, color, width, antialiased: true);
            }
            dist += cycle;
        }
    }
}
