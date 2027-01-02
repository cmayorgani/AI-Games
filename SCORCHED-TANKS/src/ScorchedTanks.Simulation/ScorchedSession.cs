namespace ScorchedTanks.Simulation;

public sealed class ScorchedSession
{
    private static readonly string[] PlayerColors =
    [
        "#3B82F6", // Blue
        "#EF4444", // Red
        "#10B981", // Emerald
        "#F59E0B"  // Amber
    ];

    private static readonly PlayerEmblem[] PlayerEmblems =
    [
        PlayerEmblem.Circle,
        PlayerEmblem.Diamond,
        PlayerEmblem.Triangle,
        PlayerEmblem.Square
    ];

    private static readonly string[] AiNames =
    [
        "IA Víbora",
        "IA Halcón",
        "IA Coloso"
    ];

    private readonly List<SimulationEvent> _events = new();
    private Random _rng;
    private int _nextProjectileId = 1;
    private float _phaseTimer;
    private bool _terrainSettlingPending;
    private int _dirtySettleMinX;
    private int _dirtySettleMaxX;

    public MatchConfig Config { get; }
    public BiomeDef Biome { get; }
    public int Width => SimulationConstants.TerrainWidth;
    public int Height => SimulationConstants.TerrainHeight;
    public byte[] Terrain { get; }

    public int TerrainVersion { get; private set; } = 1;
    public DirtyRect PendingDirtyRect { get; private set; }

    public float Wind { get; set; }
    public int CurrentRound { get; private set; } = 1;
    public int TotalRounds => Config.TotalRounds;
    public TurnPhase Phase { get; private set; } = TurnPhase.Aiming;
    public int ActiveTankIndex { get; private set; }
    public bool IsPaused { get; set; }
    public bool TeleportTargetMode { get; set; }

    public List<TankState> Tanks { get; } = new();
    public List<BunkerStructure> Bunkers { get; } = new();
    public List<ProjectileState> Projectiles { get; } = new();
    public List<NapalmParticle> NapalmParticles { get; } = new();
    public List<ExplosionEffect> Explosions { get; } = new();
    public List<LaserBeamEffect> LaserBeams { get; } = new();
    public List<FloatingText> FloatingTexts { get; } = new();
    public RoundSummary? LastRoundSummary { get; private set; }
    public MatchSummary? FinalSummary { get; private set; }

    public TankState ActiveTank => Tanks[Math.Clamp(ActiveTankIndex, 0, Math.Max(0, Tanks.Count - 1))];
    public float Gravity => SimulationConstants.BaseGravity * Biome.GravityMultiplier;

    public ScorchedSession(MatchConfig config)
    {
        Config = config with
        {
            PlayerCount = Math.Clamp(config.PlayerCount, 2, 4),
            TotalRounds = Math.Clamp(config.TotalRounds, 1, 15)
        };
        Biome = BiomeCatalog.Get(Config.BiomeId);
        Terrain = new byte[Width * Height];
        _rng = new Random(Config.Seed);
        PendingDirtyRect = new DirtyRect(0, 0, Width - 1, Height - 1);

        CreateTanks();
        StartRound(1);
    }

    private void CreateTanks()
    {
        Tanks.Clear();
        for (int i = 0; i < Config.PlayerCount; i++)
        {
            bool isAi = Config.Mode == GameMode.VsAi && i > 0;
            string name = isAi
                ? AiNames[Math.Min(i - 1, AiNames.Length - 1)]
                : $"Jugador {i + 1}";

            var tank = new TankState
            {
                Id = i,
                Name = name,
                ColorHex = PlayerColors[i % PlayerColors.Length],
                Emblem = PlayerEmblems[i % PlayerEmblems.Length],
                IsAi = isAi,
                Credits = 240,
                Hp = 100,
                MaxHp = 100
            };

            // Give starter tactical variety so first round immediately showcases special weapons
            tank.AddAmmo(WeaponId.HeavyMortar, 2);
            tank.AddAmmo(WeaponId.Roller, 1);
            tank.AddAmmo(WeaponId.Parachute, 1);

            Tanks.Add(tank);
        }
    }

    public void StartRound(int roundNumber)
    {
        CurrentRound = roundNumber;
        int roundSeed = unchecked((Config.Seed * 7919) + (roundNumber * 104729));
        _rng = new Random(roundSeed);

        Projectiles.Clear();
        NapalmParticles.Clear();
        Explosions.Clear();
        LaserBeams.Clear();
        FloatingTexts.Clear();
        TeleportTargetMode = false;
        _terrainSettlingPending = false;
        _phaseTimer = 0f;

        GenerateTerrain(Biome, roundSeed);
        RollWind(initial: true);

        // Spread tanks evenly across the battlefield with deterministic slight jitter
        float usableMin = Width * 0.08f;
        float usableMax = Width * 0.92f;
        float step = Tanks.Count == 1 ? 0f : (usableMax - usableMin) / (Tanks.Count - 1);

        for (int i = 0; i < Tanks.Count; i++)
        {
            var tank = Tanks[i];
            float jitter = (float)((_rng.NextDouble() * 2.0) - 1.0) * (step * 0.14f);
            float tx = Math.Clamp(usableMin + (step * i) + jitter, 38f, Width - 38f);
            int ix = (int)Math.Round(tx);
            FlattenPad(ix, 13);
            int sy = FindSurfaceY(ix);

            tank.X = ix;
            tank.Y = sy;
            tank.Hp = tank.MaxHp;
            tank.ShieldHp = 0;
            tank.Alive = true;
            tank.IsFalling = false;
            tank.FallVelocityY = 0f;
            tank.ParachuteDeployed = false;
            tank.Fuel = SimulationConstants.MaxFuelPerTurn;
            tank.RoundDamage = 0;
            tank.RoundKills = 0;
            tank.RoundCreditsEarned = 0;
            tank.AiMemory = null;
            tank.AngleDeg = i < Tanks.Count / 2.0f ? 42f : 138f;
            tank.Power = 56f;
            if (tank.GetAmmo(tank.SelectedWeapon) == 0)
            {
                tank.SelectedWeapon = WeaponId.StandardShell;
            }
        }

        SpawnBunkers();

        ActiveTankIndex = (roundNumber - 1) % Tanks.Count;
        if (!Tanks[ActiveTankIndex].Alive)
        {
            ActiveTankIndex = FindNextAliveIndex(ActiveTankIndex);
        }
        Phase = TurnPhase.Aiming;
        Emit(GameEventKind.UiAlert, Width * 0.5f, 40f, 0f,
            $"Ronda {CurrentRound}/{TotalRounds} · Bioma {Biome.Name} · Turno de {ActiveTank.Name}");
    }

    public void RollWind(bool initial = false)
    {
        if (initial)
        {
            Wind = (float)Math.Round((((_rng.NextDouble() * 2.0) - 1.0) * Biome.MaxWind), 1);
        }
        else
        {
            float delta = (float)(((_rng.NextDouble() * 2.0) - 1.0) * Biome.WindVariance);
            Wind = (float)Math.Round(Math.Clamp(Wind + delta, -Biome.MaxWind, Biome.MaxWind), 1);
        }
    }

    public void GenerateTerrain(BiomeDef biome, int seed)
    {
        var rng = new Random(seed ^ 0x51F7D3);
        int[] heightMap = new int[Width];

        double p1 = rng.NextDouble() * Math.PI * 2.0;
        double p2 = rng.NextDouble() * Math.PI * 2.0;
        double p3 = rng.NextDouble() * Math.PI * 2.0;
        double p4 = rng.NextDouble() * Math.PI * 2.0;

        for (int x = 0; x < Width; x++)
        {
            double u = x / (double)Width;
            double h = biome.Profile switch
            {
                TerrainProfile.Dunes =>
                    Height * (0.66 - 0.12 * Math.Sin(u * Math.PI * 2.6 + p1)
                              - 0.06 * Math.Sin(u * Math.PI * 6.2 + p2)
                              - 0.025 * Math.Cos(u * Math.PI * 13.0 + p3)),
                TerrainProfile.Peaks =>
                    Height * (0.72 - 0.30 * Math.Pow(Math.Abs(Math.Sin(u * Math.PI * 2.4 + p1)), 0.75)
                              - 0.10 * Math.Sin(u * Math.PI * 7.5 + p2)
                              - 0.03 * Math.Cos(u * Math.PI * 18.0 + p3)),
                TerrainProfile.Craters =>
                    Height * (0.62 + 0.08 * Math.Sin(u * Math.PI * 3.0 + p1)
                              - 0.05 * Math.Cos(u * Math.PI * 8.0 + p2)),
                TerrainProfile.Calderas =>
                    Height * (0.64 - 0.22 * Math.Sin(u * Math.PI * 3.1 + p1)
                              + 0.11 * Math.Abs(Math.Cos(u * Math.PI * 6.4 + p2))
                              - 0.045 * Math.Sin(u * Math.PI * 19.0 + p3)),
                TerrainProfile.Mesas =>
                    Height * (0.68 - Quantize(0.5 + 0.5 * Math.Sin(u * Math.PI * 3.2 + p1), 3) * 0.28
                              - 0.02 * Math.Sin(u * Math.PI * 14.0 + p2)),
                TerrainProfile.RollingHills =>
                    Height * (0.65 - 0.13 * Math.Sin(u * Math.PI * 3.4 + p1)
                              - 0.05 * Math.Sin(u * Math.PI * 7.0 + p2)
                              - 0.02 * Math.Sin(u * Math.PI * 15.0 + p4)),
                TerrainProfile.Terraces =>
                    Height * (0.70 - Quantize(u * 0.75 + 0.15 * Math.Sin(u * Math.PI * 2.0 + p1), 5) * 0.28
                              + 0.04 * Math.Sin(u * Math.PI * 10.0 + p2)),
                TerrainProfile.HighRidge =>
                    Height * (0.72 - 0.28 * Math.Exp(-Math.Pow((u - 0.5) / 0.20, 2.0))
                              - 0.09 * Math.Sin(u * Math.PI * 4.5 + p1)
                              - 0.04 * Math.Cos(u * Math.PI * 11.0 + p2)),
                _ => Height * 0.65
            };

            heightMap[x] = Math.Clamp((int)Math.Round(h), (int)(Height * 0.22), Height - 32);
        }

        // Extra crater indentations for Lunar & Volcanic biomes
        if (biome.Profile == TerrainProfile.Craters)
        {
            for (int c = 0; c < 6; c++)
            {
                int cx = rng.Next(60, Width - 60);
                int r = rng.Next(26, 56);
                for (int x = Math.Max(0, cx - r); x <= Math.Min(Width - 1, cx + r); x++)
                {
                    double dx = (x - cx) / (double)r;
                    if (Math.Abs(dx) <= 1.0)
                    {
                        int dip = (int)(Math.Sqrt(1.0 - dx * dx) * r * 0.55);
                        double rim = Math.Exp(-Math.Pow((Math.Abs(dx) - 0.88) / 0.14, 2.0)) * 9.0;
                        heightMap[x] = Math.Clamp(heightMap[x] + dip - (int)rim, (int)(Height * 0.20), Height - 28);
                    }
                }
            }
        }

        Array.Clear(Terrain, 0, Terrain.Length);
        for (int x = 0; x < Width; x++)
        {
            int sy = heightMap[x];
            int topsoilDepth = 6 + ((x * 7 + seed) & 3);
            int bedrockStart = Height - 18 - (int)(Math.Abs(Math.Sin(x * 0.045 + p4)) * 10);

            for (int y = sy; y < Height; y++)
            {
                TerrainMaterial mat;
                if (y >= bedrockStart || y >= Height - SimulationConstants.BedrockFloorThickness)
                {
                    mat = TerrainMaterial.Bedrock;
                }
                else if (y < sy + topsoilDepth)
                {
                    mat = TerrainMaterial.Topsoil;
                }
                else
                {
                    mat = TerrainMaterial.Earth;
                }
                Terrain[y * Width + x] = (byte)mat;
            }
        }

        MarkTerrainDirty(0, 0, Width - 1, Height - 1);
    }

    private static double Quantize(double v, int steps)
    {
        double clamped = Math.Clamp(v, 0.0, 1.0);
        return Math.Round(clamped * steps) / steps;
    }

    private void FlattenPad(int centerX, int halfWidth)
    {
        int cx = Math.Clamp(centerX, 0, Width - 1);
        int targetY = FindSurfaceY(cx);
        for (int x = Math.Max(0, cx - halfWidth); x <= Math.Min(Width - 1, cx + halfWidth); x++)
        {
            for (int y = 0; y < targetY; y++)
            {
                Terrain[y * Width + x] = (byte)TerrainMaterial.Empty;
            }
            for (int y = targetY; y < Math.Min(Height, targetY + 6); y++)
            {
                Terrain[y * Width + x] = (byte)TerrainMaterial.Topsoil;
            }
            for (int y = Math.Min(Height, targetY + 6); y < Height - SimulationConstants.BedrockFloorThickness; y++)
            {
                if (Terrain[y * Width + x] == (byte)TerrainMaterial.Empty)
                {
                    Terrain[y * Width + x] = (byte)TerrainMaterial.Earth;
                }
            }
        }
        MarkTerrainDirty(Math.Max(0, cx - halfWidth), 0, Math.Min(Width - 1, cx + halfWidth), Height - 1);
    }

    public TerrainMaterial GetMaterial(int x, int y)
    {
        if (x < 0 || x >= Width) return TerrainMaterial.Empty;
        if (y < 0) return TerrainMaterial.Empty;
        if (y >= Height) return TerrainMaterial.Bedrock;
        return (TerrainMaterial)Terrain[y * Width + x];
    }

    public bool IsSolid(int x, int y) => GetMaterial(x, y) != TerrainMaterial.Empty;

    public int FindSurfaceY(int x)
    {
        int cx = Math.Clamp(x, 0, Width - 1);
        for (int y = 0; y < Height; y++)
        {
            if (Terrain[y * Width + cx] != (byte)TerrainMaterial.Empty)
            {
                return y;
            }
        }
        return Height - SimulationConstants.BedrockFloorThickness;
    }

    public int CarveCrater(float cx, float cy, float radius, int scorchThickness = 4)
    {
        int ir = (int)Math.Ceiling(radius);
        int outerR = ir + scorchThickness;
        int minX = Math.Max(0, (int)Math.Floor(cx - outerR));
        int maxX = Math.Min(Width - 1, (int)Math.Ceiling(cx + outerR));
        int minY = Math.Max(0, (int)Math.Floor(cy - outerR));
        int maxY = Math.Min(Height - SimulationConstants.BedrockFloorThickness - 1, (int)Math.Ceiling(cy + outerR));

        float rSq = radius * radius;
        float oSq = (radius + scorchThickness) * (radius + scorchThickness);
        int carved = 0;

        for (int y = minY; y <= maxY; y++)
        {
            float dy = y - cy;
            int rowOffset = y * Width;
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dSq = dx * dx + dy * dy;
                int idx = rowOffset + x;
                byte current = Terrain[idx];
                if (current == (byte)TerrainMaterial.Empty) continue;

                if (dSq <= rSq)
                {
                    Terrain[idx] = (byte)TerrainMaterial.Empty;
                    carved++;
                }
                else if (dSq <= oSq && current != (byte)TerrainMaterial.Bedrock)
                {
                    Terrain[idx] = (byte)TerrainMaterial.Scorched;
                }
            }
        }

        if (minX <= maxX && minY <= maxY)
        {
            MarkTerrainDirty(minX, minY, maxX, maxY);
            if (_terrainSettlingPending)
            {
                _dirtySettleMinX = Math.Min(_dirtySettleMinX, minX);
                _dirtySettleMaxX = Math.Max(_dirtySettleMaxX, maxX);
            }
            else
            {
                _dirtySettleMinX = minX;
                _dirtySettleMaxX = maxX;
                _terrainSettlingPending = true;
            }
        }

        return carved;
    }

    public int SettleTerrain(int minX, int maxX)
    {
        int x0 = Math.Clamp(minX, 0, Width - 1);
        int x1 = Math.Clamp(maxX, 0, Width - 1);
        int moved = 0;

        for (int x = x0; x <= x1; x++)
        {
            int writeY = Height - SimulationConstants.BedrockFloorThickness - 1;
            for (int readY = writeY; readY >= 0; readY--)
            {
                byte mat = Terrain[readY * Width + x];
                if (mat == (byte)TerrainMaterial.Empty) continue;
                if (readY != writeY)
                {
                    Terrain[writeY * Width + x] = mat;
                    Terrain[readY * Width + x] = (byte)TerrainMaterial.Empty;
                    moved++;
                }
                writeY--;
            }
        }

        if (moved > 0)
        {
            MarkTerrainDirty(x0, 0, x1, Height - 1);
        }
        return moved;
    }

    private void MarkTerrainDirty(int minX, int minY, int maxX, int maxY)
    {
        PendingDirtyRect = PendingDirtyRect.Union(minX, minY, maxX, maxY);
        TerrainVersion++;
    }

    public void ClearDirtyRect() => PendingDirtyRect = DirtyRect.Empty;

    public (float X, float Y) GetBarrelTip(TankState tank)
    {
        float rad = tank.AngleDeg * (MathF.PI / 180f);
        float pivotX = tank.X;
        float pivotY = tank.Y - 7f;
        return (
            pivotX + MathF.Cos(rad) * SimulationConstants.BarrelLength,
            pivotY - MathF.Sin(rad) * SimulationConstants.BarrelLength);
    }

    public void SetAim(float angleDeg, float power)
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return;
        ActiveTank.AngleDeg = Math.Clamp(angleDeg, 0f, 180f);
        ActiveTank.Power = Math.Clamp(power, SimulationConstants.MinPower, SimulationConstants.MaxPower);
    }

    public void AdjustAim(float deltaAngleDeg, float deltaPower)
    {
        SetAim(ActiveTank.AngleDeg + deltaAngleDeg, ActiveTank.Power + deltaPower);
    }

    public bool SelectWeapon(WeaponId weaponId)
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return false;
        var def = WeaponCatalog.Get(weaponId);
        if (!def.Unlimited && ActiveTank.GetAmmo(weaponId) <= 0)
        {
            return false;
        }
        ActiveTank.SelectedWeapon = weaponId;
        TeleportTargetMode = weaponId == WeaponId.Teleport;
        return true;
    }

    public void CycleWeapon(int direction)
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return;
        var available = WeaponCatalog.Weapons
            .Where(w => w.Unlimited || ActiveTank.GetAmmo(w.Id) > 0)
            .Select(w => w.Id)
            .ToList();
        if (available.Count == 0) return;

        int idx = available.IndexOf(ActiveTank.SelectedWeapon);
        if (idx < 0) idx = 0;
        idx = (idx + direction + available.Count) % available.Count;
        SelectWeapon(available[idx]);
    }

    public bool MoveActiveTank(float dx)
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive || ActiveTank.Fuel <= 0.1f) return false;
        float move = Math.Clamp(dx, -ActiveTank.Fuel, ActiveTank.Fuel);
        int targetX = Math.Clamp((int)Math.Round(ActiveTank.X + move), 20, Width - 20);
        int currentY = (int)Math.Round(ActiveTank.Y);
        int surfaceY = FindSurfaceY(targetX);

        // Allow climbing moderate slopes only
        if (currentY - surfaceY > 10) return false;

        ActiveTank.X = targetX;
        ActiveTank.Y = surfaceY;
        ActiveTank.Fuel = Math.Max(0f, ActiveTank.Fuel - Math.Abs(move));
        return true;
    }

    public bool ActivateShield()
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return false;
        if (!ActiveTank.ConsumeAmmo(WeaponId.DeflectorShield))
        {
            Emit(GameEventKind.UiAlert, ActiveTank.X, ActiveTank.Y, 0f, "Sin cargas de Escudo Deflector.");
            return false;
        }
        ActiveTank.ShieldHp = Math.Min(100, ActiveTank.ShieldHp + 50);
        AddFloatingText(ActiveTank.X, ActiveTank.Y - 26f, "+50 ESCUDO", "#38BDF8");
        Emit(GameEventKind.ShieldPing, ActiveTank.X, ActiveTank.Y, 24f,
            $"{ActiveTank.Name} activa Escudo Deflector (+50).");
        if (ActiveTank.GetAmmo(WeaponId.DeflectorShield) == 0 && ActiveTank.SelectedWeapon == WeaponId.DeflectorShield)
        {
            ActiveTank.SelectedWeapon = WeaponId.StandardShell;
        }
        return true;
    }

    public bool TeleportActiveTank(float targetX)
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return false;
        if (!ActiveTank.ConsumeAmmo(WeaponId.Teleport))
        {
            Emit(GameEventKind.UiAlert, ActiveTank.X, ActiveTank.Y, 0f, "Sin cargas de Teletransporte.");
            return false;
        }

        int destX = Math.Clamp((int)Math.Round(targetX), 24, Width - 24);
        int destY = FindSurfaceY(destX);
        float oldX = ActiveTank.X;
        float oldY = ActiveTank.Y;
        ActiveTank.X = destX;
        ActiveTank.Y = destY;
        ActiveTank.IsFalling = false;
        ActiveTank.FallVelocityY = 0f;
        TeleportTargetMode = false;
        if (ActiveTank.GetAmmo(WeaponId.Teleport) == 0)
        {
            ActiveTank.SelectedWeapon = WeaponId.StandardShell;
        }

        Emit(GameEventKind.TeleportHum, oldX, oldY, 18f, $"{ActiveTank.Name} se teletransporta.");
        Emit(GameEventKind.TeleportHum, destX, destY, 22f, "");
        AddFloatingText(destX, destY - 28f, "TELETRANSPORTE", "#C084FC");

        Phase = TurnPhase.Settling;
        _phaseTimer = 0.25f;
        return true;
    }

    public bool FireSelectedWeapon()
    {
        if (Phase != TurnPhase.Aiming || !ActiveTank.Alive) return false;

        var weapon = ActiveTank.SelectedWeapon;
        if (weapon == WeaponId.DeflectorShield)
        {
            return ActivateShield();
        }
        if (weapon == WeaponId.Parachute)
        {
            Emit(GameEventKind.UiAlert, ActiveTank.X, ActiveTank.Y, 0f,
                "El Paracaídas se despliega automáticamente al caer.");
            return false;
        }
        if (weapon == WeaponId.Teleport)
        {
            TeleportTargetMode = true;
            Emit(GameEventKind.UiAlert, ActiveTank.X, ActiveTank.Y, 0f,
                "Haz clic en el campo de batalla para teletransportarte.");
            return false;
        }

        if (!ActiveTank.ConsumeAmmo(weapon))
        {
            weapon = WeaponId.StandardShell;
            ActiveTank.SelectedWeapon = WeaponId.StandardShell;
        }

        var def = WeaponCatalog.Get(weapon);
        if (weapon == WeaponId.TacticalLaser)
        {
            FireLaserHitscan(ActiveTank, def);
            if (!def.Unlimited && ActiveTank.GetAmmo(weapon) == 0)
            {
                ActiveTank.SelectedWeapon = WeaponId.StandardShell;
            }
            return true;
        }

        var (tipX, tipY) = GetBarrelTip(ActiveTank);
        float rad = ActiveTank.AngleDeg * (MathF.PI / 180f);
        float speed = ActiveTank.Power * SimulationConstants.PowerToSpeedScale * def.SpeedMultiplier;
        float vx = MathF.Cos(rad) * speed;
        float vy = -MathF.Sin(rad) * speed;

        var proj = new ProjectileState
        {
            Id = _nextProjectileId++,
            OwnerTankId = ActiveTank.Id,
            Weapon = weapon,
            X = tipX,
            Y = tipY,
            PrevX = tipX,
            PrevY = tipY,
            Vx = vx,
            Vy = vy,
            RollDirection = vx >= 0 ? 1f : -1f,
            MaxTunnelDistance = weapon == WeaponId.BunkerBuster ? 68f : 0f,
            MaxPierceDistance = weapon == WeaponId.RailRifle ? 48f : 0f
        };
        proj.Trail.Add((tipX, tipY));
        Projectiles.Add(proj);

        if (!def.Unlimited && ActiveTank.GetAmmo(weapon) == 0)
        {
            ActiveTank.SelectedWeapon = WeaponId.StandardShell;
        }

        GameEventKind fireEvent = weapon switch
        {
            WeaponId.HeavyMortar or WeaponId.TacticalNuke => GameEventKind.MortarFire,
            WeaponId.RailRifle => GameEventKind.RailCrack,
            _ => GameEventKind.CannonFire
        };
        Emit(fireEvent, tipX, tipY, 12f, $"{ActiveTank.Name} dispara {def.Name}.");

        Phase = TurnPhase.ProjectileFlight;
        return true;
    }

    private void FireLaserHitscan(TankState shooter, WeaponDef def)
    {
        var (x, y) = GetBarrelTip(shooter);
        float startX = x;
        float startY = y;
        float rad = shooter.AngleDeg * (MathF.PI / 180f);
        float dx = MathF.Cos(rad);
        float dy = -MathF.Sin(rad);
        float step = 2.0f;
        float maxDist = 1160f;
        float endX = startX;
        float endY = startY;
        var hitTanks = new HashSet<int>();

        for (float d = 0f; d < maxDist; d += step)
        {
            float px = startX + dx * d;
            float py = startY + dy * d;
            if (px < 0 || px >= Width || py < 0 || py >= Height)
            {
                endX = Math.Clamp(px, 0, Width - 1);
                endY = Math.Clamp(py, 0, Height - 1);
                break;
            }

            endX = px;
            endY = py;

            int ix = (int)Math.Round(px);
            int iy = (int)Math.Round(py);
            var mat = GetMaterial(ix, iy);
            if (mat == TerrainMaterial.Bedrock)
            {
                break;
            }
            if (mat != TerrainMaterial.Empty)
            {
                CarveCrater(px, py, 3.2f, 2);
            }

            foreach (var t in Tanks)
            {
                if (!t.Alive || t.Id == shooter.Id || hitTanks.Contains(t.Id)) continue;
                float tdx = px - t.X;
                float tdy = py - (t.Y - 6f);
                if (tdx * tdx + tdy * tdy <= (SimulationConstants.TankRadius + 2f) * (SimulationConstants.TankRadius + 2f))
                {
                    hitTanks.Add(t.Id);
                    ApplyDamage(shooter.Id, t, (int)Math.Round(def.MaxDamage));
                }
            }

            var hitBunker = FindBunkerHit(px, py);
            if (hitBunker != null)
            {
                ApplyDamageToBunkers(shooter.Id, px, py, 16f, def.MaxDamage);
                break;
            }
        }

        if (shooter.IsAi)
        {
            RecordAiShotResult(shooter.Id, shooter.AngleDeg, shooter.Power, endX);
        }

        LaserBeams.Add(new LaserBeamEffect { X1 = startX, Y1 = startY, X2 = endX, Y2 = endY });
        Explosions.Add(new ExplosionEffect { X = endX, Y = endY, Radius = 16f, Weapon = WeaponId.TacticalLaser, Duration = 0.4f });
        Emit(GameEventKind.LaserZap, endX, endY, 16f, $"{shooter.Name} dispara Láser Táctico.");

        Phase = TurnPhase.Settling;
        _phaseTimer = 0.55f;
    }

    public void SpawnBunkers()
    {
        Bunkers.Clear();
        int targetCount = 1 + _rng.Next(3); // 1–3 deterministic fortified bunkers/watchtowers
        int nextId = 1;
        const float minTankClearance = 60f;
        const float minBunkerSpacing = 95f;

        // Sample candidate flat-ish ridges across the battlefield
        var candidates = new List<(int X, int Y, float Score)>();
        for (int x = 110; x <= Width - 110; x += 28)
        {
            if (Tanks.Any(t => MathF.Abs(t.X - x) < minTankClearance)) continue;

            int yL = FindSurfaceY(x - 14);
            int yC = FindSurfaceY(x);
            int yR = FindSurfaceY(x + 14);
            int flatness = Math.Abs(yL - yC) + Math.Abs(yR - yC);
            if (flatness > 18) continue;

            // Favor elevated, flat-ish ridges
            float score = (Height - yC) * 1.15f - flatness * 3.5f + (float)_rng.NextDouble() * 14f;
            candidates.Add((x, yC, score));
        }

        foreach (var cand in candidates.OrderByDescending(c => c.Score))
        {
            if (Bunkers.Count >= targetCount) break;
            if (Bunkers.Any(b => MathF.Abs(b.X - cand.X) < minBunkerSpacing)) continue;

            bool isWatchtower = (nextId % 2 == 0);
            float w = isWatchtower ? 22f : 34f;
            float h = isWatchtower ? 34f : 20f;
            int maxHp = isWatchtower ? 55 : 75;
            int sy = FindSurfaceY(cand.X);
            Bunkers.Add(new BunkerStructure(nextId++, cand.X, sy, w, h, maxHp, maxHp));
        }
    }

    public int ApplyDamageToBunkers(int attackerId, float cx, float cy, float blastRadius, float maxDamage)
    {
        int destroyedCount = 0;
        for (int i = 0; i < Bunkers.Count; i++)
        {
            var b = Bunkers[i];
            if (b.IsDestroyed) continue;

            float halfW = b.Width * 0.5f;
            float closestX = Math.Clamp(cx, b.X - halfW, b.X + halfW);
            float closestY = Math.Clamp(cy, b.Y - b.Height, b.Y);
            float dist = MathF.Sqrt(DistSq(cx, cy, closestX, closestY));
            if (dist > blastRadius) continue;

            float ratio = 1f - Math.Clamp(dist / Math.Max(1f, blastRadius), 0f, 1f);
            int dmg = Math.Max(1, (int)Math.Round(maxDamage * (0.28f + 0.72f * ratio)));
            int newHp = Math.Max(0, b.Hp - dmg);
            Bunkers[i] = b with { Hp = newHp };
            AddFloatingText(b.X, b.Y - b.Height - 10f, $"-{dmg}", "#FDE68A");

            if (newHp <= 0)
            {
                destroyedCount++;
                CarveCrater(b.X, b.Y - b.Height * 0.2f, Math.Max(18f, b.Width * 0.68f), 5);
                Explosions.Add(new ExplosionEffect
                {
                    X = b.X,
                    Y = b.Y - b.Height * 0.4f,
                    Radius = 28f,
                    Weapon = WeaponId.HeavyMortar,
                    Duration = 0.75f
                });
                Emit(GameEventKind.Explosion, b.X, b.Y - b.Height * 0.4f, 28f, "¡Búnker destruido! (+80 créditos)");

                if (attackerId >= 0 && attackerId < Tanks.Count)
                {
                    var attacker = Tanks[attackerId];
                    attacker.Credits += 80;
                    attacker.RoundCreditsEarned += 80;
                    attacker.Score += 100;
                    AddFloatingText(b.X, b.Y - b.Height - 24f, "+80$", "#4ADE80");
                }
            }
        }
        return destroyedCount;
    }

    public BunkerStructure? FindBunkerHit(float x, float y)
    {
        foreach (var b in Bunkers)
        {
            if (b.IsDestroyed) continue;
            float halfW = b.Width * 0.5f;
            if (x >= b.X - halfW && x <= b.X + halfW && y >= b.Y - b.Height && y <= b.Y)
            {
                return b;
            }
        }
        return null;
    }

    public void RecordAiShotResult(int shooterId, float angleDeg, float power, float impactX)
    {
        if (shooterId < 0 || shooterId >= Tanks.Count) return;
        var shooter = Tanks[shooterId];
        if (!shooter.IsAi) return;

        var target = Tanks
            .Where(t => t.Alive && t.Id != shooterId)
            .OrderBy(t => MathF.Abs(t.X - impactX))
            .FirstOrDefault();
        if (target == null) return;

        shooter.AiMemory = new AiShotMemory(
            LastAngle: angleDeg,
            LastPower: power,
            LastMissX: impactX - target.X,
            TargetTankId: target.Id);
    }

    public AiShotSolution ComputeAiShot()
    {
        var shooter = ActiveTank;
        var sol = BallisticAi.ComputeShot(this, shooter, Config.Difficulty, _rng);
        return sol;
    }

    public void Update(double deltaSeconds)
    {
        if (IsPaused) return;
        float dt = (float)Math.Clamp(deltaSeconds, 0.0, SimulationConstants.FixedMaxDt);
        if (dt <= 0f) return;

        UpdateEffects(dt);

        switch (Phase)
        {
            case TurnPhase.Aiming:
                UpdateTankGravity(dt);
                break;
            case TurnPhase.ProjectileFlight:
                UpdateProjectiles(dt);
                UpdateNapalm(dt);
                UpdateTankGravity(dt);
                if (Projectiles.Count == 0 && NapalmParticles.Count == 0)
                {
                    if (Config.EnableTerrainSettling && _terrainSettlingPending)
                    {
                        SettleTerrain(_dirtySettleMinX, _dirtySettleMaxX);
                        _terrainSettlingPending = false;
                        Emit(GameEventKind.DirtRumble, Width * 0.5f, Height * 0.7f, 0f, "");
                    }
                    else
                    {
                        _terrainSettlingPending = false;
                    }
                    Phase = TurnPhase.Settling;
                    _phaseTimer = 0.35f;
                }
                break;
            case TurnPhase.Settling:
                UpdateNapalm(dt);
                bool anyFalling = UpdateTankGravity(dt);
                _phaseTimer -= dt;
                if (!anyFalling && NapalmParticles.Count == 0 && _phaseTimer <= 0f)
                {
                    EvaluateRoundOrNextTurn();
                }
                break;
            case TurnPhase.NextTurn:
                _phaseTimer -= dt;
                if (_phaseTimer <= 0f)
                {
                    AdvanceToNextTank();
                }
                break;
        }
    }

    private void UpdateEffects(float dt)
    {
        for (int i = Explosions.Count - 1; i >= 0; i--)
        {
            Explosions[i].Age += dt;
            if (Explosions[i].Age >= Explosions[i].Duration) Explosions.RemoveAt(i);
        }

        for (int i = LaserBeams.Count - 1; i >= 0; i--)
        {
            LaserBeams[i].Age += dt;
            if (LaserBeams[i].Age >= LaserBeams[i].Duration) LaserBeams.RemoveAt(i);
        }

        for (int i = FloatingTexts.Count - 1; i >= 0; i--)
        {
            var ft = FloatingTexts[i];
            ft.Age += dt;
            ft.Y -= dt * 24f;
            if (ft.Age >= ft.Duration) FloatingTexts.RemoveAt(i);
        }
    }

    private void UpdateProjectiles(float dt)
    {
        var spawned = new List<ProjectileState>();
        float g = Gravity;

        for (int i = Projectiles.Count - 1; i >= 0; i--)
        {
            var p = Projectiles[i];
            if (!p.Active)
            {
                Projectiles.RemoveAt(i);
                continue;
            }

            var def = WeaponCatalog.Get(p.Weapon);
            p.Age += dt;
            p.PrevX = p.X;
            p.PrevY = p.Y;

            if (p.IsRolling)
            {
                UpdateRollerProjectile(p, dt, g);
                if (!p.Active) Projectiles.RemoveAt(i);
                continue;
            }

            // Sub-step movement to avoid tunneling through tanks or thin ridges
            float speed = MathF.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy);
            int steps = Math.Clamp((int)Math.Ceiling((speed * dt) / 3.0f), 1, 14);
            float subDt = dt / steps;

            for (int s = 0; s < steps && p.Active; s++)
            {
                if (!p.IsTunneling)
                {
                    p.Vx += Wind * SimulationConstants.WindToAccelScale * def.WindScale * subDt;
                    p.Vy += g * def.GravityScale * subDt;
                }

                float nextX = p.X + p.Vx * subDt;
                float nextY = p.Y + p.Vy * subDt;

                // MIRV splits at apex (when vertical velocity crosses from rising to falling)
                if (p.Weapon == WeaponId.MirvCluster && !p.IsSubmunition && !p.HasSplit && p.Age > 0.2f && p.Vy >= 0f)
                {
                    p.HasSplit = true;
                    p.Active = false;
                    Emit(GameEventKind.MirvSplit, p.X, p.Y, 16f, "¡Racimo MIRV desplegado!");
                    float[] offsets = [-68f, -34f, 0f, 34f, 68f];
                    foreach (float ox in offsets)
                    {
                        var sub = new ProjectileState
                        {
                            Id = _nextProjectileId++,
                            OwnerTankId = p.OwnerTankId,
                            Weapon = WeaponId.MirvCluster,
                            X = p.X,
                            Y = p.Y,
                            PrevX = p.X,
                            PrevY = p.Y,
                            Vx = p.Vx + ox,
                            Vy = p.Vy + Math.Abs(ox) * 0.22f,
                            IsSubmunition = true,
                            HasSplit = true
                        };
                        sub.Trail.Add((p.X, p.Y));
                        spawned.Add(sub);
                    }
                    break;
                }

                p.X = nextX;
                p.Y = nextY;

                // Out of bounds horizontally or far below
                if (p.X < -20 || p.X > Width + 20 || p.Y > Height + 10)
                {
                    p.Active = false;
                    break;
                }

                if (p.Y < -240)
                {
                    p.Active = false;
                    break;
                }

                // Direct tank hit check (skip owner for first 0.18s)
                var hitTank = FindTankHit(p.X, p.Y, p.Age < 0.18f ? p.OwnerTankId : -1);
                if (hitTank != null)
                {
                    DetonateProjectile(p);
                    break;
                }

                // Direct bunker hit check
                if (p.Weapon != WeaponId.BunkerBuster && p.Weapon != WeaponId.RailRifle && FindBunkerHit(p.X, p.Y) != null)
                {
                    DetonateProjectile(p);
                    break;
                }

                // Terrain interaction
                if (p.Y >= 0 && IsSolid((int)Math.Round(p.X), (int)Math.Round(p.Y)))
                {
                    var mat = GetMaterial((int)Math.Round(p.X), (int)Math.Round(p.Y));

                    if (p.Weapon == WeaponId.BunkerBuster && p.TunnelDistance < p.MaxTunnelDistance && mat != TerrainMaterial.Bedrock)
                    {
                        p.IsTunneling = true;
                        float stepDist = MathF.Sqrt((p.Vx * subDt) * (p.Vx * subDt) + (p.Vy * subDt) * (p.Vy * subDt));
                        p.TunnelDistance += Math.Max(1.0f, stepDist);
                        // Carve tunnel slightly behind the nose so the next sub-step checks undisturbed rock ahead
                        float spd = Math.Max(1f, MathF.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy));
                        CarveCrater(p.X - (p.Vx / spd) * 6f, p.Y - (p.Vy / spd) * 6f, 3.6f, 2);
                        if (p.TunnelDistance >= p.MaxTunnelDistance)
                        {
                            DetonateProjectile(p);
                            break;
                        }
                        continue;
                    }

                    if (p.Weapon == WeaponId.RailRifle && p.PiercedDistance < p.MaxPierceDistance && mat != TerrainMaterial.Bedrock)
                    {
                        float stepDist = MathF.Sqrt((p.Vx * subDt) * (p.Vx * subDt) + (p.Vy * subDt) * (p.Vy * subDt));
                        p.PiercedDistance += Math.Max(1.0f, stepDist);
                        float spd = Math.Max(1f, MathF.Sqrt(p.Vx * p.Vx + p.Vy * p.Vy));
                        CarveCrater(p.X - (p.Vx / spd) * 5f, p.Y - (p.Vy / spd) * 5f, 3.0f, 2);
                        continue;
                    }

                    if (p.Weapon == WeaponId.Roller && !p.IsRolling)
                    {
                        p.IsRolling = true;
                        p.Y = FindSurfaceY((int)Math.Clamp(Math.Round(p.X), 0, Width - 1)) - 2f;
                        p.RollDirection = DetermineSlopeDirection((int)Math.Round(p.X), p.Vx >= 0 ? 1f : -1f);
                        p.Vx = p.RollDirection * 95f;
                        p.Vy = 0f;
                        break;
                    }

                    DetonateProjectile(p);
                    break;
                }
                else if (p.IsTunneling)
                {
                    // Exited rock after tunneling — detonate inside cavity
                    DetonateProjectile(p);
                    break;
                }
            }

            if (p.Active)
            {
                if (p.Trail.Count == 0 || DistSq(p.Trail[^1].X, p.Trail[^1].Y, p.X, p.Y) > 16f)
                {
                    p.Trail.Add((p.X, p.Y));
                    if (p.Trail.Count > 48) p.Trail.RemoveAt(0);
                }
            }
            else
            {
                Projectiles.RemoveAt(i);
            }
        }

        if (spawned.Count > 0) Projectiles.AddRange(spawned);
    }

    private void UpdateRollerProjectile(ProjectileState p, float dt, float g)
    {
        p.RollTime += dt;
        int ix = Math.Clamp((int)Math.Round(p.X), 1, Width - 2);
        int leftY = FindSurfaceY(Math.Max(0, ix - 3));
        int rightY = FindSurfaceY(Math.Min(Width - 1, ix + 3));
        int slope = rightY - leftY; // positive means downhill to right

        float accel = slope * 28f;
        p.Vx += accel * dt;
        if (MathF.Abs(p.Vx) < 28f)
        {
            p.Vx = p.RollDirection * 32f;
        }
        p.Vx = Math.Clamp(p.Vx, -165f, 165f);
        p.X += p.Vx * dt;

        if (p.X < 4 || p.X > Width - 4)
        {
            DetonateProjectile(p);
            return;
        }

        int sy = FindSurfaceY((int)Math.Round(p.X));
        p.Y = sy - 3f;

        if (p.Trail.Count == 0 || DistSq(p.Trail[^1].X, p.Trail[^1].Y, p.X, p.Y) > 14f)
        {
            p.Trail.Add((p.X, p.Y));
            if (p.Trail.Count > 48) p.Trail.RemoveAt(0);
        }

        // Detonate near any enemy tank or after timer
        foreach (var t in Tanks)
        {
            if (!t.Alive || (t.Id == p.OwnerTankId && p.RollTime < 0.7f)) continue;
            if (DistSq(p.X, p.Y, t.X, t.Y - 6f) <= 22f * 22f)
            {
                DetonateProjectile(p);
                return;
            }
        }

        if (p.RollTime >= 2.25f)
        {
            DetonateProjectile(p);
        }
    }

    private float DetermineSlopeDirection(int x, float fallback)
    {
        int ly = FindSurfaceY(Math.Clamp(x - 6, 0, Width - 1));
        int ry = FindSurfaceY(Math.Clamp(x + 6, 0, Width - 1));
        if (ry > ly + 1) return 1f;
        if (ly > ry + 1) return -1f;
        return fallback;
    }

    private TankState? FindTankHit(float x, float y, int ignoreId)
    {
        foreach (var t in Tanks)
        {
            if (!t.Alive || t.Id == ignoreId) continue;
            float dx = x - t.X;
            float dy = y - (t.Y - 6f);
            if (dx * dx + dy * dy <= SimulationConstants.TankRadius * SimulationConstants.TankRadius)
            {
                return t;
            }
        }
        return null;
    }

    private void DetonateProjectile(ProjectileState p)
    {
        if (!p.Active) return;
        p.Active = false;

        var def = WeaponCatalog.Get(p.Weapon);
        CarveCrater(p.X, p.Y, def.CraterRadius, p.Weapon == WeaponId.TacticalNuke ? 7 : 4);
        Explosions.Add(new ExplosionEffect
        {
            X = p.X,
            Y = p.Y,
            Radius = def.BlastRadius,
            Weapon = p.Weapon,
            Duration = p.Weapon == WeaponId.TacticalNuke ? 1.25f : 0.68f
        });

        // Blast damage with linear falloff
        foreach (var t in Tanks)
        {
            if (!t.Alive) continue;
            float dist = MathF.Sqrt(DistSq(p.X, p.Y, t.X, t.Y - 6f));
            if (dist <= def.BlastRadius + SimulationConstants.TankRadius)
            {
                float ratio = 1f - Math.Clamp(dist / (def.BlastRadius + SimulationConstants.TankRadius), 0f, 1f);
                int dmg = (int)Math.Round(def.MaxDamage * (0.22f + 0.78f * ratio));
                if (dmg > 0) ApplyDamage(p.OwnerTankId, t, dmg);
            }
        }

        // Damage destructible bunkers/watchtowers within blast radius
        ApplyDamageToBunkers(p.OwnerTankId, p.X, p.Y, def.BlastRadius + 8f, def.MaxDamage);

        // Record AI shot memory for iterative bracketing on next turn
        if (!p.IsSubmunition && p.OwnerTankId >= 0 && p.OwnerTankId < Tanks.Count && Tanks[p.OwnerTankId].IsAi)
        {
            var shooter = Tanks[p.OwnerTankId];
            RecordAiShotResult(shooter.Id, shooter.AngleDeg, shooter.Power, p.X);
        }

        if (p.Weapon == WeaponId.Napalm)
        {
            SpawnNapalm(p.OwnerTankId, p.X, p.Y);
        }

        GameEventKind kind = p.Weapon == WeaponId.TacticalNuke ? GameEventKind.NuclearRumble : GameEventKind.Explosion;
        Emit(kind, p.X, p.Y, def.BlastRadius, "");
    }

    private void SpawnNapalm(int ownerTankId, float x, float y)
    {
        for (int i = 0; i < 18; i++)
        {
            float angle = (float)((_rng.NextDouble() * Math.PI * 0.9) + Math.PI * 0.05);
            float spd = 30f + (float)(_rng.NextDouble() * 88f);
            NapalmParticles.Add(new NapalmParticle
            {
                OwnerTankId = ownerTankId,
                X = x + (float)((_rng.NextDouble() - 0.5) * 10.0),
                Y = y - 4f,
                Vx = MathF.Cos(angle) * spd * (i % 2 == 0 ? 1f : -1f),
                Vy = -MathF.Sin(angle) * spd,
                MaxLife = 2.0f + (float)(_rng.NextDouble() * 1.1f)
            });
        }
        Emit(GameEventKind.NapalmBurn, x, y, 28f, "¡Fuego de Napalm extendiéndose!");
    }

    private void UpdateNapalm(float dt)
    {
        float g = Gravity * 0.9f;
        for (int i = NapalmParticles.Count - 1; i >= 0; i--)
        {
            var n = NapalmParticles[i];
            n.Life += dt;
            if (n.Life >= n.MaxLife)
            {
                NapalmParticles.RemoveAt(i);
                continue;
            }

            if (!n.Grounded)
            {
                n.Vy += g * dt;
                n.X += n.Vx * dt;
                n.Y += n.Vy * dt;
                if (n.X < 2 || n.X >= Width - 2 || n.Y >= Height - 4)
                {
                    NapalmParticles.RemoveAt(i);
                    continue;
                }
                if (IsSolid((int)Math.Round(n.X), (int)Math.Round(n.Y)))
                {
                    n.Grounded = true;
                    n.Y = FindSurfaceY((int)Math.Round(n.X)) - 1f;
                }
            }
            else
            {
                int ix = Math.Clamp((int)Math.Round(n.X), 1, Width - 2);
                int ly = FindSurfaceY(Math.Max(0, ix - 3));
                int ry = FindSurfaceY(Math.Min(Width - 1, ix + 3));
                int slope = ry - ly;
                n.Vx = Math.Clamp(n.Vx * 0.92f + slope * 16f * dt, -95f, 95f);
                if (MathF.Abs(slope) > 0 && MathF.Abs(n.Vx) < 12f)
                {
                    n.Vx = slope > 0 ? 18f : -18f;
                }
                n.X += n.Vx * dt;
                if (n.X < 2 || n.X >= Width - 2)
                {
                    NapalmParticles.RemoveAt(i);
                    continue;
                }
                int sy = FindSurfaceY((int)Math.Round(n.X));
                if (sy > n.Y + 4f)
                {
                    n.Grounded = false;
                }
                else
                {
                    n.Y = sy - 1f;
                }
            }

            n.BurnTickAccum += dt;
            if (n.BurnTickAccum >= 0.22f)
            {
                n.BurnTickAccum = 0f;
                // Scorch surface slightly & burn nearby tanks
                CarveCrater(n.X, n.Y + 1f, 2.2f, 2);
                foreach (var t in Tanks)
                {
                    if (!t.Alive) continue;
                    if (DistSq(n.X, n.Y, t.X, t.Y - 4f) <= 18f * 18f)
                    {
                        ApplyDamage(n.OwnerTankId, t, 3);
                    }
                }
            }
        }
    }

    private bool UpdateTankGravity(float dt)
    {
        bool anyFalling = false;
        foreach (var t in Tanks)
        {
            if (!t.Alive) continue;
            int tx = Math.Clamp((int)Math.Round(t.X), 0, Width - 1);
            int groundY = FindSurfaceY(tx);

            if (t.Y < groundY - 0.5f)
            {
                if (!t.IsFalling)
                {
                    t.IsFalling = true;
                    t.FallStartY = t.Y;
                    t.FallVelocityY = 0f;
                    t.ParachuteDeployed = false;
                }

                float fallDistSoFar = t.Y - t.FallStartY;
                if (!t.ParachuteDeployed && t.ParachuteCount > 0 && fallDistSoFar >= 16f)
                {
                    t.ParachuteDeployed = true;
                    Emit(GameEventKind.ParachuteDeploy, t.X, t.Y - 18f, 12f,
                        $"¡{t.Name} despliega Paracaídas!");
                }

                if (t.ParachuteDeployed)
                {
                    t.FallVelocityY = 48f; // Slow safe descent
                }
                else
                {
                    t.FallVelocityY = Math.Min(360f, t.FallVelocityY + Gravity * dt);
                }

                t.Y = Math.Min(groundY, t.Y + t.FallVelocityY * dt);
                anyFalling = true;

                if (t.Y >= groundY - 0.25f)
                {
                    float totalDrop = t.Y - t.FallStartY;
                    bool usedChute = t.ParachuteDeployed;
                    t.IsFalling = false;
                    t.FallVelocityY = 0f;
                    t.ParachuteDeployed = false;

                    if (usedChute)
                    {
                        t.ConsumeAmmo(WeaponId.Parachute);
                        AddFloatingText(t.X, t.Y - 26f, "SUAVE", "#4ADE80");
                    }
                    else if (totalDrop > 20f)
                    {
                        int fallDmg = (int)Math.Round((totalDrop - 16f) * 0.42f);
                        if (fallDmg > 0)
                        {
                            ApplyDamage(-1, t, fallDmg, isFallDamage: true);
                        }
                    }
                }
            }
            else if (t.Y > groundY + 0.5f)
            {
                t.Y = groundY;
                t.IsFalling = false;
                t.ParachuteDeployed = false;
            }
        }
        return anyFalling;
    }

    public void ApplyDamage(int attackerId, TankState target, int rawDamage, bool isFallDamage = false)
    {
        if (!target.Alive || rawDamage <= 0) return;

        int remaining = rawDamage;
        if (target.ShieldHp > 0 && !isFallDamage)
        {
            int absorbed = Math.Min(target.ShieldHp, remaining);
            target.ShieldHp -= absorbed;
            remaining -= absorbed;
            Emit(GameEventKind.ShieldPing, target.X, target.Y - 8f, 18f, "");
            if (absorbed > 0)
            {
                AddFloatingText(target.X, target.Y - 34f, $"-{absorbed} ESC", "#38BDF8");
            }
        }

        if (remaining <= 0) return;

        int actualHpLoss = Math.Min(target.Hp, remaining);
        target.Hp -= actualHpLoss;

        AddFloatingText(target.X, target.Y - 22f,
            isFallDamage ? $"-{actualHpLoss} CAÍDA" : $"-{actualHpLoss}",
            isFallDamage ? "#FDBA74" : "#F87171");

        if (attackerId >= 0 && attackerId < Tanks.Count && attackerId != target.Id)
        {
            var attacker = Tanks[attackerId];
            attacker.RoundDamage += actualHpLoss;
            attacker.TotalDamage += actualHpLoss;
            attacker.Score += actualHpLoss * 2;
        }

        if (target.Hp <= 0)
        {
            target.Hp = 0;
            target.Alive = false;
            CarveCrater(target.X, target.Y, 22f, 5);
            Explosions.Add(new ExplosionEffect { X = target.X, Y = target.Y, Radius = 30f, Weapon = WeaponId.HeavyMortar, Duration = 0.85f });
            Emit(GameEventKind.Explosion, target.X, target.Y, 30f, $"¡{target.Name} ha sido destruido!");

            if (attackerId >= 0 && attackerId < Tanks.Count && attackerId != target.Id)
            {
                var attacker = Tanks[attackerId];
                attacker.RoundKills++;
                attacker.Kills++;
                attacker.Score += 150;
            }
        }
    }

    private void EvaluateRoundOrNextTurn()
    {
        var alive = Tanks.Where(t => t.Alive).ToList();
        if (alive.Count <= 1)
        {
            ConcludeRound(alive.Count == 1 ? alive[0] : null);
            return;
        }

        Phase = TurnPhase.NextTurn;
        _phaseTimer = 0.35f;
    }

    private void AdvanceToNextTank()
    {
        RollWind(initial: false);
        ActiveTankIndex = FindNextAliveIndex(ActiveTankIndex);
        ActiveTank.Fuel = SimulationConstants.MaxFuelPerTurn;
        TeleportTargetMode = false;
        if (!WeaponCatalog.Get(ActiveTank.SelectedWeapon).Unlimited && ActiveTank.GetAmmo(ActiveTank.SelectedWeapon) <= 0)
        {
            ActiveTank.SelectedWeapon = WeaponId.StandardShell;
        }
        Phase = TurnPhase.Aiming;
        Emit(GameEventKind.UiAlert, ActiveTank.X, ActiveTank.Y - 24f, 0f,
            $"Turno de {ActiveTank.Name} · Viento {Wind:+0.0;-0.0;0.0}");
    }

    private int FindNextAliveIndex(int currentIndex)
    {
        for (int offset = 1; offset <= Tanks.Count; offset++)
        {
            int idx = (currentIndex + offset) % Tanks.Count;
            if (Tanks[idx].Alive) return idx;
        }
        return currentIndex;
    }

    private void ConcludeRound(TankState? winner)
    {
        var awards = new List<TankRoundAward>();
        if (winner != null)
        {
            winner.RoundWins++;
            winner.Score += 250;
        }

        foreach (var t in Tanks)
        {
            int earned = 100 // participation
                         + (int)Math.Round(t.RoundDamage * 1.5f)
                         + (t.RoundKills * 150)
                         + (winner != null && t.Id == winner.Id ? 220 : 0);
            t.RoundCreditsEarned = earned;
            t.Credits += earned;
            awards.Add(new TankRoundAward(t.Id, t.Name, earned, t.RoundDamage, t.RoundKills, t.Alive));
        }

        LastRoundSummary = new RoundSummary(
            CurrentRound,
            winner?.Id ?? -1,
            winner?.Name ?? "Empate",
            winner == null,
            awards);

        if (CurrentRound >= TotalRounds)
        {
            var ordered = Tanks
                .OrderByDescending(t => t.RoundWins)
                .ThenByDescending(t => t.Score)
                .ThenByDescending(t => t.Kills)
                .ThenByDescending(t => t.TotalDamage)
                .ToList();

            var standings = ordered.Select((t, idx) => new TankStanding(
                idx + 1, t.Id, t.Name, t.ColorHex, t.Emblem,
                t.RoundWins, t.Score, t.Kills, t.TotalDamage, t.Credits)).ToList();

            FinalSummary = new MatchSummary(ordered[0].Id, ordered[0].Name, TotalRounds, standings);
            Phase = TurnPhase.MatchOver;
            Emit(GameEventKind.MatchOver, Width * 0.5f, Height * 0.35f, 0f,
                $"¡Partida terminada! Campeón: {ordered[0].Name}");
        }
        else
        {
            Phase = TurnPhase.RoundOver;
            Emit(GameEventKind.RoundOver, Width * 0.5f, Height * 0.35f, 0f,
                winner != null
                    ? $"Ronda {CurrentRound} ganada por {winner.Name}. ¡Abre la Tienda!"
                    : $"Ronda {CurrentRound} terminó en empate. ¡Abre la Tienda!");
        }
    }

    public ShopResult BuyWeapon(int tankId, WeaponId weaponId)
    {
        if (Phase != TurnPhase.RoundOver)
        {
            return new ShopResult(false, "La tienda solo está disponible entre rondas.");
        }
        if (tankId < 0 || tankId >= Tanks.Count)
        {
            return new ShopResult(false, "Jugador no válido.");
        }

        var tank = Tanks[tankId];
        var def = WeaponCatalog.Get(weaponId);
        if (def.Unlimited || def.Price <= 0)
        {
            return new ShopResult(false, "Este objeto ya es ilimitado.");
        }
        if (tank.Credits < def.Price)
        {
            return new ShopResult(false, $"Créditos insuficientes (necesitas {def.Price}).");
        }

        tank.Credits -= def.Price;
        tank.AddAmmo(weaponId, def.PackSize);
        Emit(GameEventKind.CashChime, tank.X, tank.Y, 0f, "");
        return new ShopResult(true, $"{tank.Name} compró {def.Name} (+{def.PackSize}).");
    }

    public ShopResult BuyRepairKit(int tankId)
    {
        if (Phase != TurnPhase.RoundOver)
        {
            return new ShopResult(false, "La tienda solo está disponible entre rondas.");
        }
        if (tankId < 0 || tankId >= Tanks.Count)
        {
            return new ShopResult(false, "Jugador no válido.");
        }
        var tank = Tanks[tankId];
        if (tank.Credits < SimulationConstants.RepairKitPrice)
        {
            return new ShopResult(false, $"Créditos insuficientes (necesitas {SimulationConstants.RepairKitPrice}).");
        }
        tank.Credits -= SimulationConstants.RepairKitPrice;
        tank.MaxHp = Math.Min(150, tank.MaxHp + 15);
        tank.Hp = tank.MaxHp;
        Emit(GameEventKind.CashChime, tank.X, tank.Y, 0f, "");
        return new ShopResult(true, $"{tank.Name} reforzó blindaje (+15 HP máx: {tank.MaxHp}).");
    }

    public void PerformAiShop(int tankId)
    {
        if (Phase != TurnPhase.RoundOver || tankId < 0 || tankId >= Tanks.Count) return;
        var tank = Tanks[tankId];
        if (!tank.IsAi) return;

        // Simple priority shopping for AI
        WeaponId[] wishList =
        [
            WeaponId.TacticalNuke,
            WeaponId.TacticalLaser,
            WeaponId.RailRifle,
            WeaponId.MirvCluster,
            WeaponId.BunkerBuster,
            WeaponId.HeavyMortar,
            WeaponId.Roller,
            WeaponId.DeflectorShield,
            WeaponId.Parachute
        ];

        for (int tries = 0; tries < 4; tries++)
        {
            var pick = wishList[_rng.Next(wishList.Length)];
            var def = WeaponCatalog.Get(pick);
            if (tank.Credits >= def.Price)
            {
                BuyWeapon(tankId, pick);
            }
        }
    }

    public void ProceedToNextRound()
    {
        if (Phase != TurnPhase.RoundOver) return;
        foreach (var t in Tanks)
        {
            if (t.IsAi) PerformAiShop(t.Id);
        }
        StartRound(CurrentRound + 1);
    }

    public List<(float X, float Y)> SamplePreviewArc(int points = 8, float dtStep = 0.085f)
    {
        var result = new List<(float X, float Y)>(points);
        if (!ActiveTank.Alive) return result;
        var def = WeaponCatalog.Get(ActiveTank.SelectedWeapon);
        var (x, y) = GetBarrelTip(ActiveTank);
        result.Add((x, y));

        if (ActiveTank.SelectedWeapon is WeaponId.DeflectorShield or WeaponId.Parachute or WeaponId.Teleport)
        {
            return result;
        }

        if (ActiveTank.SelectedWeapon == WeaponId.TacticalLaser)
        {
            float rad = ActiveTank.AngleDeg * (MathF.PI / 180f);
            for (int i = 1; i < points; i++)
            {
                result.Add((x + MathF.Cos(rad) * i * 24f, y - MathF.Sin(rad) * i * 24f));
            }
            return result;
        }

        float angleRad = ActiveTank.AngleDeg * (MathF.PI / 180f);
        float speed = ActiveTank.Power * SimulationConstants.PowerToSpeedScale * def.SpeedMultiplier;
        float vx = MathF.Cos(angleRad) * speed;
        float vy = -MathF.Sin(angleRad) * speed;
        float g = Gravity * def.GravityScale;

        for (int i = 1; i < points; i++)
        {
            vx += Wind * SimulationConstants.WindToAccelScale * def.WindScale * dtStep;
            vy += g * dtStep;
            x += vx * dtStep;
            y += vy * dtStep;
            result.Add((x, y));
        }
        return result;
    }

    public IReadOnlyList<SimulationEvent> DrainEvents()
    {
        if (_events.Count == 0) return Array.Empty<SimulationEvent>();
        var copy = _events.ToList();
        _events.Clear();
        return copy;
    }

    private void Emit(GameEventKind kind, float x, float y, float radius, string message)
    {
        _events.Add(new SimulationEvent(kind, x, y, radius, message));
    }

    private void AddFloatingText(float x, float y, string text, string colorHex)
    {
        FloatingTexts.Add(new FloatingText { X = x, Y = y, Text = text, ColorHex = colorHex });
    }

    private static float DistSq(float x1, float y1, float x2, float y2)
    {
        float dx = x1 - x2;
        float dy = y1 - y2;
        return dx * dx + dy * dy;
    }
}
