namespace Asteroides.Simulation;

public readonly record struct InputFrame(
    bool ThrustUp = false,
    bool ThrustDown = false,
    bool ThrustLeft = false,
    bool ThrustRight = false,
    bool Fire = false,
    bool Brake = false,
    float? MouseAimAngle = null);

/// <summary>
/// Simulación determinista pura de ASTEROIDES — Gravedad Cero (sin dependencias de Godot).
/// Espacio toroidal 1920x1080 con inercia newtoniana real (0G).
/// </summary>
public sealed class AsteroidesSession
{
    public const float ArenaWidth = 1920f;
    public const float ArenaHeight = 1080f;
    public const float ShipThrustAccel = 460f;
    public const float ShipBrakeDecel = 560f;
    public const float InertiaAssistDrag = 1.35f;
    public const float MaxShipSpeed = 620f;
    public const float ProjectileSpeed = 940f;
    public const float FireCooldown = 0.16f;
    public const float WaveBreatherDuration = 2.0f;
    public const float SafeSpawnDistance = 280f;
    public const float VolatileShockwaveRadius = 220f;
    public const float PulseShockwaveRadius = 320f;
    public const float PowerUpDuration = 10.0f;

    private readonly Random _rng;
    private readonly List<Asteroid> _asteroids = new();
    private readonly List<Projectile> _projectiles = new();
    private readonly List<PowerUp> _powerUps = new();
    private readonly List<ExplosionEvent> _explosions = new();
    private readonly List<DebrisParticle> _debris = new();
    private readonly List<AudioEvent> _audioEvents = new();
    private readonly int _initialHighScore;
    private int _nextId = 1;
    private float _infiniteSpawnTimer = 6.5f;
    private float _iceTrailAccumulator;

    public GameMode Mode { get; }
    public int Seed { get; }
    public bool InertiaAssist { get; set; }
    public bool Paused { get; private set; }
    public bool IsGameOver { get; private set; }

    public Ship Ship { get; }
    public IReadOnlyList<Asteroid> Asteroids => _asteroids;
    public IReadOnlyList<Projectile> Projectiles => _projectiles;
    public IReadOnlyList<PowerUp> PowerUps => _powerUps;
    public IReadOnlyList<ExplosionEvent> Explosions => _explosions;
    public IReadOnlyList<DebrisParticle> Debris => _debris;

    public int Wave { get; private set; } = 1;
    public int WavesCleared { get; private set; }
    public float WaveBreatherTimer { get; private set; }
    public bool InWaveBreather => WaveBreatherTimer > 0f;

    public int Score { get; private set; }
    public int HighScore { get; private set; }
    public int Combo { get; private set; }
    public int MaxCombo { get; private set; }
    public int ComboMultiplier => 1 + Math.Min(Combo / 3, 4);
    public int AsteroidsDestroyed { get; private set; }
    public int ShotsFired { get; private set; }
    public int ShotsHit { get; private set; }
    public int ChainReactions { get; private set; }
    public float ElapsedSeconds { get; private set; }
    public float ScreenShakeIntensity { get; private set; }

    public AsteroidesSession(
        GameMode mode = GameMode.Oleadas,
        int seed = 1337,
        int initialHighScore = 0,
        bool inertiaAssist = false,
        bool spawnInitialWave = true)
    {
        Mode = mode;
        Seed = seed;
        _initialHighScore = initialHighScore;
        HighScore = initialHighScore;
        InertiaAssist = inertiaAssist;
        _rng = new Random(seed);
        Ship = new Ship(new Vec2(ArenaWidth * 0.5f, ArenaHeight * 0.5f))
        {
            InvulnerabilityTimer = 2.0f
        };

        if (spawnInitialWave)
        {
            SpawnWave(1);
        }
    }

    public void SetPaused(bool paused) => Paused = paused;

    public IReadOnlyList<AudioEvent> DrainAudioEvents()
    {
        if (_audioEvents.Count == 0)
        {
            return Array.Empty<AudioEvent>();
        }
        var copy = _audioEvents.ToArray();
        _audioEvents.Clear();
        return copy;
    }

    public void Step(float dt, InputFrame input)
    {
        if (Paused || IsGameOver || dt <= 0f)
        {
            return;
        }

        // Fixed-step safety clamp inside simulation callers with large frame spikes
        const float maxSubStep = 1f / 60f;
        float remaining = dt;
        while (remaining > 1e-6f)
        {
            float stepDt = MathF.Min(remaining, maxSubStep);
            StepInternal(stepDt, input);
            remaining -= stepDt;
            // Only fire on first substep so a huge dt doesn't burst multiple shots unintentionally
            input = input with { Fire = input.Fire && Ship.FireCooldownTimer <= 0f };
        }
    }

    private void StepInternal(float dt, InputFrame input)
    {
        ElapsedSeconds += dt;
        ScreenShakeIntensity = MathF.Max(0f, ScreenShakeIntensity - dt * 2.4f);

        UpdateShip(dt, input);
        UpdateProjectiles(dt);
        UpdateAsteroids(dt);
        UpdatePowerUps(dt);
        ResolveProjectileHits();
        ResolveShipCollisions();
        UpdateEffects(dt);
        UpdateWaveLogic(dt);
    }

    private void UpdateShip(float dt, InputFrame input)
    {
        if (Ship.InvulnerabilityTimer > 0f)
        {
            Ship.InvulnerabilityTimer = MathF.Max(0f, Ship.InvulnerabilityTimer - dt);
        }
        if (Ship.FireCooldownTimer > 0f)
        {
            Ship.FireCooldownTimer = MathF.Max(0f, Ship.FireCooldownTimer - dt);
        }
        if (Ship.DoubleShotTimer > 0f)
        {
            Ship.DoubleShotTimer = MathF.Max(0f, Ship.DoubleShotTimer - dt);
        }
        if (Ship.PiercingLaserTimer > 0f)
        {
            Ship.PiercingLaserTimer = MathF.Max(0f, Ship.PiercingLaserTimer - dt);
        }

        if (!Ship.ShieldActive && Ship.ShieldRegenTimer > 0f)
        {
            float regenRate = Mode == GameMode.Practica ? 2.0f : 1.0f;
            Ship.ShieldRegenTimer -= dt * regenRate;
            if (Ship.ShieldRegenTimer <= 0f)
            {
                Ship.ShieldActive = true;
                Ship.ShieldRegenTimer = 0f;
            }
        }

        float tx = (input.ThrustRight ? 1f : 0f) - (input.ThrustLeft ? 1f : 0f);
        float ty = (input.ThrustDown ? 1f : 0f) - (input.ThrustUp ? 1f : 0f);
        var thrustDir = new Vec2(tx, ty).Normalized();
        Ship.ActiveThrust = thrustDir;
        Ship.Braking = input.Brake;

        if (thrustDir.LengthSquared > 0.01f)
        {
            Ship.LastThrustDirection = thrustDir;
            if (!input.MouseAimAngle.HasValue)
            {
                Ship.FacingAngle = thrustDir.Angle;
            }
            Ship.Velocity += thrustDir * (ShipThrustAccel * dt);
        }

        if (input.MouseAimAngle.HasValue)
        {
            Ship.FacingAngle = input.MouseAimAngle.Value;
        }

        // Freno inercial (Shift): desacelera activamente contra el vector velocidad
        if (input.Brake && Ship.Velocity.LengthSquared > 1e-4f)
        {
            float speed = Ship.Velocity.Length;
            float drop = ShipBrakeDecel * dt;
            Ship.Velocity = speed <= drop ? Vec2.Zero : Ship.Velocity * ((speed - drop) / speed);
        }
        else if (InertiaAssist && thrustDir.LengthSquared <= 0.01f && Ship.Velocity.LengthSquared > 1e-4f)
        {
            // Asistencia inercial opcional (desactivada por defecto en 0G real)
            float factor = MathF.Max(0f, 1f - InertiaAssistDrag * dt);
            Ship.Velocity *= factor;
            if (Ship.Velocity.Length < 4f)
            {
                Ship.Velocity = Vec2.Zero;
            }
        }

        // En 0G real (InertiaAssist == false y sin freno), la velocidad se conserva indefinidamente.
        Ship.Velocity = Vec2.ClampLength(Ship.Velocity, MaxShipSpeed);
        Ship.Position = Wrap(Ship.Position + Ship.Velocity * dt);

        if (input.Fire && Ship.FireCooldownTimer <= 0f)
        {
            FireWeapon();
        }
    }

    private void FireWeapon()
    {
        Ship.FireCooldownTimer = FireCooldown;
        var dir = Vec2.FromAngle(Ship.FacingAngle);
        var perp = dir.Perpendicular();
        bool piercing = Ship.HasPiercingLaser;

        if (Ship.HasDoubleShot)
        {
            SpawnProjectile(Ship.Position + dir * 24f + perp * 9f, dir * ProjectileSpeed, piercing);
            SpawnProjectile(Ship.Position + dir * 24f - perp * 9f, dir * ProjectileSpeed, piercing);
            ShotsFired += 2;
        }
        else
        {
            SpawnProjectile(Ship.Position + dir * 24f, dir * ProjectileSpeed, piercing);
            ShotsFired += 1;
        }

        _audioEvents.Add(new AudioEvent(AudioEventKind.Laser, piercing ? 1.25f : 1f));
    }

    private void SpawnProjectile(Vec2 pos, Vec2 vel, bool piercing)
    {
        _projectiles.Add(new Projectile(
            _nextId++,
            Wrap(pos),
            vel,
            lifetime: piercing ? 1.5f : 1.2f,
            piercing: piercing,
            radius: piercing ? 6f : 4f));
    }

    private void UpdateProjectiles(float dt)
    {
        for (int i = _projectiles.Count - 1; i >= 0; i--)
        {
            var p = _projectiles[i];
            if (!p.Alive)
            {
                _projectiles.RemoveAt(i);
                continue;
            }

            p.PreviousPosition = p.Position;
            p.Position = Wrap(p.Position + p.Velocity * dt);
            p.RemainingLifetime -= dt;
            if (p.RemainingLifetime <= 0f)
            {
                if (!p.HitSomething)
                {
                    Combo = 0;
                }
                _projectiles.RemoveAt(i);
            }
        }
    }

    private void UpdateAsteroids(float dt)
    {
        _iceTrailAccumulator += dt;
        bool recordTrail = _iceTrailAccumulator >= 0.045f;
        if (recordTrail)
        {
            _iceTrailAccumulator = 0f;
        }

        for (int i = _asteroids.Count - 1; i >= 0; i--)
        {
            var a = _asteroids[i];
            if (!a.Alive)
            {
                _asteroids.RemoveAt(i);
                continue;
            }

            a.Position = Wrap(a.Position + a.Velocity * dt);
            a.Rotation += a.AngularVelocity * dt;
            a.PulsePhase += dt * (a.Kind == AsteroidKind.Volatil ? 5.2f : 1.8f);

            if (a.Kind == AsteroidKind.Helado && recordTrail)
            {
                a.IceTrail.Add(a.Position);
                if (a.IceTrail.Count > 10)
                {
                    a.IceTrail.RemoveAt(0);
                }
            }
        }
    }

    private void UpdatePowerUps(float dt)
    {
        for (int i = _powerUps.Count - 1; i >= 0; i--)
        {
            var p = _powerUps[i];
            if (!p.Alive)
            {
                _powerUps.RemoveAt(i);
                continue;
            }

            p.Position = Wrap(p.Position + p.Velocity * dt);
            p.PulsePhase += dt * 4.2f;
            p.RemainingLifetime -= dt;
            if (p.RemainingLifetime <= 0f)
            {
                _powerUps.RemoveAt(i);
            }
        }
    }

    private void ResolveProjectileHits()
    {
        for (int pi = 0; pi < _projectiles.Count; pi++)
        {
            var p = _projectiles[pi];
            if (!p.Alive)
            {
                continue;
            }

            int asteroidCount = _asteroids.Count;
            for (int ai = 0; ai < asteroidCount; ai++)
            {
                var a = _asteroids[ai];
                if (!a.Alive || p.HitAsteroidIds.Contains(a.Id))
                {
                    continue;
                }

                float hitDist = a.Radius + p.Radius;
                if (ToroidalDistance(p.Position, a.Position) <= hitDist)
                {
                    p.HitAsteroidIds.Add(a.Id);
                    p.HitSomething = true;
                    ShotsHit += 1;
                    Combo += 1;
                    if (Combo > MaxCombo)
                    {
                        MaxCombo = Combo;
                    }

                    DamageAsteroid(a, p.Velocity.Normalized(), allowDrop: true);

                    if (!p.Piercing)
                    {
                        p.Alive = false;
                        break;
                    }
                }
            }
        }

        _projectiles.RemoveAll(p => !p.Alive);
        _asteroids.RemoveAll(a => !a.Alive);
    }

    private void DamageAsteroid(Asteroid root, Vec2 impactDir, bool allowDrop)
    {
        // Cola explícita para resolver reacciones en cadena volátiles de forma determinista y sin recursión profunda.
        var queue = new Queue<(Asteroid Target, Vec2 Dir, bool IsChain)>();
        queue.Enqueue((root, impactDir.LengthSquared > 0.01f ? impactDir.Normalized() : Vec2.Right, false));

        while (queue.Count > 0)
        {
            var (asteroid, dir, isChain) = queue.Dequeue();
            if (!asteroid.Alive)
            {
                continue;
            }

            asteroid.Hp -= 1;
            if (asteroid.Hp > 0)
            {
                SpawnSparks(asteroid.Position, 8, asteroid.Kind);
                _audioEvents.Add(new AudioEvent(AudioEventKind.MetalHit, 0.9f));
                continue;
            }

            asteroid.Alive = false;
            AsteroidsDestroyed += 1;
            if (isChain)
            {
                ChainReactions += 1;
            }

            AddScore(asteroid.BaseScore * ComboMultiplier);

            float explosionRadius = asteroid.Kind == AsteroidKind.Volatil
                ? VolatileShockwaveRadius
                : asteroid.Radius * 1.9f;
            float explosionDur = asteroid.Size switch
            {
                AsteroidSize.Colosal => 0.72f,
                AsteroidSize.Grande => 0.54f,
                AsteroidSize.Mediano => 0.40f,
                _ => 0.28f
            };

            _explosions.Add(new ExplosionEvent(
                asteroid.Position,
                explosionRadius,
                explosionDur,
                asteroid.Kind,
                isShockwave: asteroid.Kind == AsteroidKind.Volatil));
            SpawnDebris(asteroid);

            ScreenShakeIntensity = MathF.Min(1f, ScreenShakeIntensity + asteroid.Size switch
            {
                AsteroidSize.Colosal => 0.55f,
                AsteroidSize.Grande => 0.32f,
                AsteroidSize.Mediano => 0.16f,
                _ => 0.08f
            });

            _audioEvents.Add(new AudioEvent(
                asteroid.Kind == AsteroidKind.Volatil
                    ? AudioEventKind.ExplosionVolatil
                    : asteroid.Size switch
                    {
                        AsteroidSize.Colosal or AsteroidSize.Grande => AudioEventKind.ExplosionGrande,
                        AsteroidSize.Mediano => AudioEventKind.ExplosionMediana,
                        _ => AudioEventKind.ExplosionPequena
                    },
                asteroid.Kind == AsteroidKind.Volatil ? 1.35f : 1f));

            // Capturamos vecinos existentes antes de fragmentar para evitar modificar la colección
            // y para que los fragmentos recién nacidos no se autodestruyan con la misma onda expansiva.
            var existingNeighbors = asteroid.Kind == AsteroidKind.Volatil
                ? _asteroids.ToArray()
                : Array.Empty<Asteroid>();

            SplitAsteroid(asteroid, dir);

            if (allowDrop && asteroid.Size != AsteroidSize.Pequeno && _rng.NextDouble() < 0.18)
            {
                SpawnRandomPowerUp(asteroid.Position);
            }

            if (asteroid.Kind == AsteroidKind.Volatil)
            {
                ScreenShakeIntensity = MathF.Min(1f, ScreenShakeIntensity + 0.5f);
                foreach (var other in existingNeighbors)
                {
                    if (!other.Alive || other.Id == asteroid.Id)
                    {
                        continue;
                    }
                    Vec2 delta = ToroidalDelta(asteroid.Position, other.Position);
                    float dist = delta.Length;
                    if (dist <= VolatileShockwaveRadius + other.Radius)
                    {
                        Vec2 pushDir = dist > 1e-4f ? delta / dist : Vec2.Right;
                        queue.Enqueue((other, pushDir, true));
                    }
                }
            }
        }
    }

    private void SplitAsteroid(Asteroid parent, Vec2 impactDir)
    {
        if (parent.NextSize is not AsteroidSize childSize)
        {
            return;
        }

        int childCount = _rng.Next(2, 4); // 2..3 fragmentos
        float childMass = childSize switch
        {
            AsteroidSize.Grande => 4f,
            AsteroidSize.Mediano => 2f,
            _ => 1f
        };

        float speedScale = parent.Kind == AsteroidKind.Helado ? 1.4f : 1.0f;
        float scatterSpeed = (62f + (float)_rng.NextDouble() * 44f) * speedScale;
        Vec2 perp = impactDir.Perpendicular();
        float baseAngle = perp.Angle;

        // Generamos impulsos relativos cuya suma es exactamente cero para conservar el momento lineal total:
        // Σ (m_i * v_i) = M_total * v_parent
        var offsets = new Vec2[childCount];
        Vec2 sumOffsets = Vec2.Zero;
        for (int i = 0; i < childCount; i++)
        {
            float angle = baseAngle + (i / (float)childCount) * MathF.Tau + ((float)_rng.NextDouble() - 0.5f) * 0.25f;
            float mag = scatterSpeed * (0.85f + (float)_rng.NextDouble() * 0.3f);
            offsets[i] = Vec2.FromAngle(angle, mag);
            sumOffsets += offsets[i];
        }
        Vec2 meanOffset = sumOffsets / childCount;

        for (int i = 0; i < childCount; i++)
        {
            Vec2 balancedScatter = offsets[i] - meanOffset;
            Vec2 childVel = parent.Velocity + balancedScatter;
            // Separación espacial ligera para evitar superposición inmediata
            Vec2 spawnOffset = balancedScatter.Normalized() * (parent.Radius * 0.35f);
            float spin = ((float)_rng.NextDouble() - 0.5f) * 2.8f;

            var child = new Asteroid(
                _nextId++,
                childSize,
                parent.Kind,
                Wrap(parent.Position + spawnOffset),
                childVel,
                (float)_rng.NextDouble() * MathF.Tau,
                spin,
                _rng.Next());

            // Evita aviso de variable sin usar si se ajusta la masa en pruebas futuras
            _ = childMass;
            _asteroids.Add(child);
        }
    }

    private void ResolveShipCollisions()
    {
        // Recogida de potenciadores
        for (int i = _powerUps.Count - 1; i >= 0; i--)
        {
            var p = _powerUps[i];
            if (!p.Alive)
            {
                continue;
            }
            if (ToroidalDistance(Ship.Position, p.Position) <= Ship.Radius + p.Radius)
            {
                ApplyPowerUp(p.Kind);
                p.Alive = false;
                _powerUps.RemoveAt(i);
            }
        }

        if (Ship.IsInvulnerable)
        {
            return;
        }

        foreach (var a in _asteroids)
        {
            if (!a.Alive)
            {
                continue;
            }

            if (ToroidalDistance(Ship.Position, a.Position) <= Ship.Radius + a.Radius * 0.88f)
            {
                HandleShipHit(a);
                break;
            }
        }
    }

    private void HandleShipHit(Asteroid hitter)
    {
        Vec2 pushDir = ToroidalDelta(hitter.Position, Ship.Position).Normalized();
        if (pushDir.LengthSquared < 0.01f)
        {
            pushDir = Vec2.Up;
        }

        if (Ship.ShieldActive)
        {
            Ship.ShieldActive = false;
            Ship.ShieldRegenTimer = Ship.DefaultShieldRegenSeconds;
            Ship.InvulnerabilityTimer = 1.6f;
            Ship.Velocity = Vec2.ClampLength(Ship.Velocity + pushDir * 180f, MaxShipSpeed);
            _explosions.Add(new ExplosionEvent(Ship.Position, 110f, 0.35f, isShockwave: true));
            TriggerRepulsivePulse(Ship.Position, 190f, 220f, emitEvent: false);
            ScreenShakeIntensity = MathF.Min(1f, ScreenShakeIntensity + 0.45f);
            _audioEvents.Add(new AudioEvent(AudioEventKind.ShieldHit, 1f));
            return;
        }

        Combo = 0;
        _explosions.Add(new ExplosionEvent(Ship.Position, 130f, 0.55f, isShockwave: true));
        SpawnSparks(Ship.Position, 18, null);
        ScreenShakeIntensity = 0.9f;

        if (Mode == GameMode.Practica)
        {
            Ship.Reset(new Vec2(ArenaWidth * 0.5f, ArenaHeight * 0.5f), keepLives: true);
            _audioEvents.Add(new AudioEvent(AudioEventKind.ShipDestroyed, 0.8f));
            return;
        }

        Ship.Lives -= 1;
        _audioEvents.Add(new AudioEvent(AudioEventKind.ShipDestroyed, 1.2f));

        if (Ship.Lives <= 0)
        {
            Ship.Lives = 0;
            IsGameOver = true;
            if (Score > HighScore)
            {
                HighScore = Score;
            }
            return;
        }

        Ship.Reset(new Vec2(ArenaWidth * 0.5f, ArenaHeight * 0.5f), keepLives: true);
        TriggerRepulsivePulse(Ship.Position, 260f, 200f, emitEvent: false);
    }

    public void ApplyPowerUp(PowerUpKind kind)
    {
        _audioEvents.Add(new AudioEvent(AudioEventKind.PowerUp, 1f));
        AddScore(100);

        switch (kind)
        {
            case PowerUpKind.DobleDisparo:
                Ship.DoubleShotTimer = MathF.Max(Ship.DoubleShotTimer, PowerUpDuration);
                break;
            case PowerUpKind.LaserPerforante:
                Ship.PiercingLaserTimer = MathF.Max(Ship.PiercingLaserTimer, PowerUpDuration);
                break;
            case PowerUpKind.EscudoExtra:
                Ship.ShieldActive = true;
                Ship.ShieldRegenTimer = 0f;
                Ship.InvulnerabilityTimer = MathF.Max(Ship.InvulnerabilityTimer, 2.5f);
                break;
            case PowerUpKind.PulsoChoque:
                TriggerRepulsivePulse(Ship.Position, PulseShockwaveRadius, 340f, emitEvent: true);
                break;
        }
    }

    private void TriggerRepulsivePulse(Vec2 origin, float radius, float impulseSpeed, bool emitEvent)
    {
        if (emitEvent)
        {
            _explosions.Add(new ExplosionEvent(origin, radius, 0.48f, isShockwave: true, isPulse: true));
            _audioEvents.Add(new AudioEvent(AudioEventKind.Pulse, 1.1f));
            ScreenShakeIntensity = MathF.Min(1f, ScreenShakeIntensity + 0.35f);
        }

        foreach (var a in _asteroids)
        {
            if (!a.Alive)
            {
                continue;
            }
            Vec2 delta = ToroidalDelta(origin, a.Position);
            float dist = delta.Length;
            if (dist <= radius + a.Radius)
            {
                Vec2 dir = dist > 1e-4f ? delta / dist : Vec2.Right;
                float falloff = Math.Clamp(1f - dist / MathF.Max(1f, radius + a.Radius), 0.25f, 1f);
                float massScale = MathF.Min(1f, 2f / MathF.Max(1f, a.Mass));
                a.Velocity += dir * (impulseSpeed * falloff * massScale);
            }
        }
    }

    private void UpdateEffects(float dt)
    {
        for (int i = _explosions.Count - 1; i >= 0; i--)
        {
            var e = _explosions[i];
            e.Age += dt;
            e.Radius = e.MaxRadius * (1f - MathF.Pow(1f - e.Progress, 3f));
            if (e.Finished)
            {
                _explosions.RemoveAt(i);
            }
        }

        for (int i = _debris.Count - 1; i >= 0; i--)
        {
            var d = _debris[i];
            d.Age += dt;
            d.Position = Wrap(d.Position + d.Velocity * dt);
            d.Rotation += d.AngularVelocity * dt;
            if (d.Finished)
            {
                _debris.RemoveAt(i);
            }
        }
    }

    private void UpdateWaveLogic(float dt)
    {
        if (Mode == GameMode.Infinito)
        {
            _infiniteSpawnTimer -= dt;
            if (_infiniteSpawnTimer <= 0f || _asteroids.Count == 0)
            {
                Wave += 1;
                int count = _asteroids.Count == 0 ? 4 + Math.Min(Wave, 5) : 1 + Math.Min(Wave / 3, 3);
                for (int i = 0; i < count; i++)
                {
                    SpawnAsteroidAwayFromShip(PickWaveSize(Wave), PickWaveKind(Wave), Wave);
                }
                _infiniteSpawnTimer = MathF.Max(4.0f, 8.0f - Wave * 0.25f);
            }
            return;
        }

        if (WaveBreatherTimer > 0f)
        {
            WaveBreatherTimer -= dt;
            if (WaveBreatherTimer <= 0f)
            {
                WaveBreatherTimer = 0f;
                Wave += 1;
                SpawnWave(Wave);
            }
            return;
        }

        if (_asteroids.Count == 0)
        {
            WavesCleared += 1;
            AddScore(200 * Wave);
            WaveBreatherTimer = WaveBreatherDuration;
            _audioEvents.Add(new AudioEvent(AudioEventKind.WaveCleared, 1f));
        }
    }

    public void SpawnWave(int wave)
    {
        Wave = wave;
        int count = Math.Clamp(3 + wave, 4, 10);
        for (int i = 0; i < count; i++)
        {
            var size = i == 0 && wave >= 3 ? AsteroidSize.Colosal : PickWaveSize(wave);
            var kind = PickWaveKind(wave);
            SpawnAsteroidAwayFromShip(size, kind, wave);
        }
        _audioEvents.Add(new AudioEvent(AudioEventKind.WaveStart, 1f));
    }

    private AsteroidSize PickWaveSize(int wave)
    {
        double roll = _rng.NextDouble();
        if (wave >= 4 && roll < 0.22)
        {
            return AsteroidSize.Colosal;
        }
        if (roll < 0.60)
        {
            return AsteroidSize.Grande;
        }
        return AsteroidSize.Mediano;
    }

    private AsteroidKind PickWaveKind(int wave)
    {
        double roll = _rng.NextDouble();
        if (wave == 1)
        {
            return roll < 0.78 ? AsteroidKind.Rocoso : AsteroidKind.Helado;
        }
        if (wave == 2)
        {
            return roll switch
            {
                < 0.55 => AsteroidKind.Rocoso,
                < 0.80 => AsteroidKind.Helado,
                _ => AsteroidKind.Metalico
            };
        }
        return roll switch
        {
            < 0.42 => AsteroidKind.Rocoso,
            < 0.64 => AsteroidKind.Helado,
            < 0.82 => AsteroidKind.Metalico,
            _ => AsteroidKind.Volatil
        };
    }

    private void SpawnAsteroidAwayFromShip(AsteroidSize size, AsteroidKind kind, int wave)
    {
        Vec2 pos = Vec2.Zero;
        for (int attempt = 0; attempt < 40; attempt++)
        {
            pos = new Vec2(
                (float)_rng.NextDouble() * ArenaWidth,
                (float)_rng.NextDouble() * ArenaHeight);
            if (ToroidalDistance(pos, Ship.Position) >= SafeSpawnDistance + size switch
                {
                    AsteroidSize.Colosal => 78f,
                    AsteroidSize.Grande => 52f,
                    _ => 30f
                })
            {
                break;
            }
        }

        float baseSpeed = 58f + MathF.Min(wave * 11f, 95f) + (float)_rng.NextDouble() * 48f;
        if (kind == AsteroidKind.Helado)
        {
            baseSpeed *= 1.45f;
        }
        if (size == AsteroidSize.Colosal)
        {
            baseSpeed *= 0.72f;
        }

        float angle = (float)_rng.NextDouble() * MathF.Tau;
        float spin = ((float)_rng.NextDouble() - 0.5f) * (size == AsteroidSize.Colosal ? 0.9f : 1.8f);

        _asteroids.Add(new Asteroid(
            _nextId++,
            size,
            kind,
            pos,
            Vec2.FromAngle(angle, baseSpeed),
            (float)_rng.NextDouble() * MathF.Tau,
            spin,
            _rng.Next()));
    }

    private void SpawnRandomPowerUp(Vec2 pos)
    {
        var values = Enum.GetValues<PowerUpKind>();
        var kind = values[_rng.Next(values.Length)];
        float angle = (float)_rng.NextDouble() * MathF.Tau;
        _powerUps.Add(new PowerUp(_nextId++, kind, Wrap(pos), Vec2.FromAngle(angle, 38f)));
    }

    private void SpawnDebris(Asteroid asteroid)
    {
        int count = asteroid.Size switch
        {
            AsteroidSize.Colosal => 16,
            AsteroidSize.Grande => 12,
            AsteroidSize.Mediano => 8,
            _ => 6
        };

        for (int i = 0; i < count; i++)
        {
            float angle = (float)_rng.NextDouble() * MathF.Tau;
            float speed = 60f + (float)_rng.NextDouble() * 190f;
            bool isSpark = i % 2 == 0;
            _debris.Add(new DebrisParticle(
                asteroid.Position,
                asteroid.Velocity * 0.4f + Vec2.FromAngle(angle, speed),
                (float)_rng.NextDouble() * MathF.Tau,
                ((float)_rng.NextDouble() - 0.5f) * 8f,
                duration: 0.35f + (float)_rng.NextDouble() * 0.55f,
                size: isSpark ? 3f : 5f + (float)_rng.NextDouble() * 6f,
                kind: asteroid.Kind,
                isSpark: isSpark));
        }
    }

    private void SpawnSparks(Vec2 origin, int count, AsteroidKind? kind)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = (float)_rng.NextDouble() * MathF.Tau;
            float speed = 90f + (float)_rng.NextDouble() * 210f;
            _debris.Add(new DebrisParticle(
                origin,
                Vec2.FromAngle(angle, speed),
                0f,
                0f,
                duration: 0.25f + (float)_rng.NextDouble() * 0.35f,
                size: 2.5f + (float)_rng.NextDouble() * 2f,
                kind: kind,
                isSpark: true));
        }
    }

    private void AddScore(int points)
    {
        Score += points;
        if (Score > HighScore)
        {
            HighScore = Score;
        }
    }

    /// <summary>
    /// Helper de prueba y escenario controlado para inyectar un asteroide concreto.
    /// </summary>
    public Asteroid AddAsteroid(AsteroidSize size, AsteroidKind kind, Vec2 position, Vec2 velocity, int? shapeSeed = null)
    {
        var asteroid = new Asteroid(
            _nextId++,
            size,
            kind,
            Wrap(position),
            velocity,
            0f,
            0.5f,
            shapeSeed ?? _rng.Next());
        _asteroids.Add(asteroid);
        return asteroid;
    }

    /// <summary>
    /// Helper de prueba y escenario controlado para inyectar un potenciador concreto.
    /// </summary>
    public PowerUp AddPowerUp(PowerUpKind kind, Vec2 position, Vec2 velocity)
    {
        var p = new PowerUp(_nextId++, kind, Wrap(position), velocity);
        _powerUps.Add(p);
        return p;
    }

    public SessionSummary BuildSummary()
    {
        bool isNew = Score > _initialHighScore;
        return new SessionSummary(
            Mode: Mode,
            Seed: Seed,
            Score: Score,
            HighScore: HighScore,
            IsNewHighScore: isNew,
            WaveReached: Wave,
            WavesCleared: WavesCleared,
            AsteroidsDestroyed: AsteroidsDestroyed,
            ShotsFired: ShotsFired,
            ShotsHit: ShotsHit,
            MaxCombo: MaxCombo,
            ChainReactions: ChainReactions,
            ElapsedSeconds: ElapsedSeconds);
    }

    public static Vec2 Wrap(Vec2 p)
    {
        float x = p.X % ArenaWidth;
        if (x < 0f) x += ArenaWidth;
        float y = p.Y % ArenaHeight;
        if (y < 0f) y += ArenaHeight;
        return new Vec2(x, y);
    }

    public static Vec2 ToroidalDelta(Vec2 from, Vec2 to)
    {
        float dx = to.X - from.X;
        float dy = to.Y - from.Y;
        if (dx > ArenaWidth * 0.5f) dx -= ArenaWidth;
        else if (dx < -ArenaWidth * 0.5f) dx += ArenaWidth;
        if (dy > ArenaHeight * 0.5f) dy -= ArenaHeight;
        else if (dy < -ArenaHeight * 0.5f) dy += ArenaHeight;
        return new Vec2(dx, dy);
    }

    public static float ToroidalDistance(Vec2 a, Vec2 b) => ToroidalDelta(a, b).Length;
}
