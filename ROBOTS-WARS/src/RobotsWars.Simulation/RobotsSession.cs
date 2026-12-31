namespace RobotsWars.Simulation;

public sealed class RobotsSession
{
    public const double PlayerBaseSpeed = 3.2;
    public const double EmpShockwaveRadius = 5.2;
    public const double EmpStunDuration = 3.0;
    public const double EmpDroneDeathRadius = 4.6;
    public const double OverheatCoolThreshold = 0.35;

    private Random _rng;
    private int _nextEntityId = 1;
    private readonly List<Enemy> _enemies = new();
    private readonly List<Bullet> _bullets = new();
    private readonly List<Pickup> _pickups = new();
    private readonly List<ExplosionEvent> _explosions = new();
    private readonly Dictionary<GridCoord, RoomRecord> _visitedRooms = new();
    private readonly Dictionary<EnemyKind, int> _killsByClass = new();
    private readonly Queue<AudioEventKind> _audioEvents = new();

    private Vec2 _moveInput;
    private Vec2 _fireInput;
    private Vec2? _mouseAimDir;
    private bool _mouseFireHeld;
    private bool _exitsUnlockedBroadcast;

    public CombatRulesMode RulesMode { get; private set; }
    public PaceMode PaceMode { get; private set; }
    public int Seed { get; private set; }
    public GameState State { get; private set; } = GameState.Ready;
    public ArenaMap Map { get; private set; } = new();
    public PlayerState Player { get; } = new();

    public int RoomNumber { get; private set; } = 1;
    public GridCoord CurrentRoomCoord { get; private set; } = new(0, 0);
    public bool IsBossRoom => RoomNumber % 5 == 0;
    public bool RoomCleared => _enemies.Count == 0;
    public bool ExitsOpen => RulesMode == CombatRulesMode.ClasicoArcade || RoomCleared;

    public int Score { get; private set; }
    public int RoomsCleared { get; private set; }
    public int BossesDefeated { get; private set; }
    public int ShotsFired { get; private set; }
    public int ShotsHit { get; private set; }
    public int DamageTaken { get; private set; }
    public int ShieldBlocks { get; private set; }
    public int DashesUsed { get; private set; }
    public int EmpPulsesUsed { get; private set; }
    public double ElapsedSeconds { get; private set; }
    public string CauseOfDeath { get; private set; } = string.Empty;

    public IReadOnlyList<Enemy> Enemies => _enemies;
    public IReadOnlyList<Bullet> Bullets => _bullets;
    public IReadOnlyList<Pickup> Pickups => _pickups;
    public IReadOnlyList<ExplosionEvent> Explosions => _explosions;
    public IReadOnlyDictionary<GridCoord, RoomRecord> VisitedRooms => _visitedRooms;
    public IReadOnlyDictionary<EnemyKind, int> KillsByClass => _killsByClass;

    public RobotsSession(
        CombatRulesMode rulesMode = CombatRulesMode.Tactico,
        PaceMode paceMode = PaceMode.Normal,
        int seed = 1337)
    {
        RulesMode = rulesMode;
        PaceMode = paceMode;
        Seed = seed;
        _rng = new Random(seed);
        ResetRun(rulesMode, paceMode, seed, startImmediately: false);
    }

    public void ResetRun(
        CombatRulesMode? rulesMode = null,
        PaceMode? paceMode = null,
        int? seed = null,
        bool startImmediately = true)
    {
        if (rulesMode.HasValue)
        {
            RulesMode = rulesMode.Value;
        }
        if (paceMode.HasValue)
        {
            PaceMode = paceMode.Value;
        }
        if (seed.HasValue)
        {
            Seed = seed.Value;
        }

        _rng = new Random(Seed);
        _nextEntityId = 1;
        _visitedRooms.Clear();
        _killsByClass.Clear();
        _audioEvents.Clear();
        _moveInput = Vec2.Zero;
        _fireInput = Vec2.Zero;
        _mouseAimDir = null;
        _mouseFireHeld = false;

        Score = 0;
        RoomsCleared = 0;
        BossesDefeated = 0;
        ShotsFired = 0;
        ShotsHit = 0;
        DamageTaken = 0;
        ShieldBlocks = 0;
        DashesUsed = 0;
        EmpPulsesUsed = 0;
        ElapsedSeconds = 0;
        CauseOfDeath = string.Empty;

        RoomNumber = 1;
        CurrentRoomCoord = new GridCoord(0, 0);
        Player.ResetForNewRun(RulesMode, new Vec2(ArenaMap.GridWidth / 2.0, ArenaMap.GridHeight / 2.0));
        BuildRoom(RoomNumber, CurrentRoomCoord, enteredFrom: null);
        State = startImmediately ? GameState.Running : GameState.Ready;
    }

    public void Start()
    {
        if (State == GameState.Ready)
        {
            State = GameState.Running;
        }
        else if (State == GameState.Paused)
        {
            State = GameState.Running;
        }
        else if (State == GameState.GameOver)
        {
            ResetRun(startImmediately: true);
        }
    }

    public void SetPaused(bool paused)
    {
        if (State == GameState.Running && paused)
        {
            State = GameState.Paused;
        }
        else if (State == GameState.Paused && !paused)
        {
            State = GameState.Running;
        }
    }

    public void SetPaceMode(PaceMode paceMode) => PaceMode = paceMode;

    public void SetMovementInput(Vec2 rawDirection)
    {
        _moveInput = rawDirection.LengthSquared > 1e-6 ? rawDirection.Normalized() : Vec2.Zero;
    }

    public void SetFireInput(Vec2 rawDirection)
    {
        _fireInput = rawDirection.LengthSquared > 1e-6 ? rawDirection.Normalized() : Vec2.Zero;
        if (_fireInput.LengthSquared > 1e-6)
        {
            Player.AimDir = _fireInput;
        }
    }

    public void SetMouseAim(Vec2? worldDirection, bool fireHeld)
    {
        if (worldDirection.HasValue && worldDirection.Value.LengthSquared > 1e-6)
        {
            _mouseAimDir = worldDirection.Value.Normalized();
            Player.AimDir = _mouseAimDir.Value;
        }
        else
        {
            _mouseAimDir = null;
        }
        _mouseFireHeld = fireHeld;
    }

    public void ClearInputs()
    {
        _moveInput = Vec2.Zero;
        _fireInput = Vec2.Zero;
        _mouseFireHeld = false;
    }

    public bool TrySelectWeapon(WeaponKind weapon)
    {
        if (!Player.UnlockedWeapons.Contains(weapon))
        {
            return false;
        }
        if (weapon == WeaponKind.PulsoEmp && Player.EmpCharges <= 0)
        {
            return false;
        }
        Player.ActiveWeapon = weapon;
        return true;
    }

    public bool TriggerDash()
    {
        if (State != GameState.Running || RulesMode != CombatRulesMode.Tactico)
        {
            return false;
        }
        if (Player.DashCooldown > 0 || Player.IsDashing)
        {
            return false;
        }

        var dir = _moveInput.LengthSquared > 1e-6 ? _moveInput : Player.AimDir;
        if (dir.LengthSquared <= 1e-6)
        {
            dir = new Vec2(1, 0);
        }

        Player.DashDir = dir.Normalized();
        Player.DashTimer = PlayerState.DefaultDashDuration;
        Player.DashCooldown = Player.DashCooldownDuration;
        Player.InvulnerableTimer = Math.Max(Player.InvulnerableTimer, PlayerState.DefaultDashDuration + 0.08);
        DashesUsed++;
        _audioEvents.Enqueue(AudioEventKind.Dash);
        return true;
    }

    public bool TriggerEmpPulse()
    {
        if (State != GameState.Running || Player.EmpCharges <= 0)
        {
            return false;
        }

        Player.EmpCharges--;
        EmpPulsesUsed++;
        EmitEmpWave(Player.Position, EmpShockwaveRadius, EmpStunDuration, clearEnemyBullets: true);
        _audioEvents.Enqueue(AudioEventKind.EmpPulse);
        if (Player.ActiveWeapon == WeaponKind.PulsoEmp && Player.EmpCharges <= 0)
        {
            Player.ActiveWeapon = WeaponKind.Plasma;
        }
        return true;
    }

    public AudioEventKind[] DrainAudioEvents()
    {
        if (_audioEvents.Count == 0)
        {
            return Array.Empty<AudioEventKind>();
        }
        var arr = _audioEvents.ToArray();
        _audioEvents.Clear();
        return arr;
    }

    /// <summary>
    /// Método auxiliar determinista para pruebas unitarias y colocación de arena.
    /// </summary>
    public void SpawnEnemyForTest(Enemy enemy) => _enemies.Add(enemy);

    public void ClearEnemiesForTest() => _enemies.Clear();

    public void Step(double dt)
    {
        if (dt <= 0 || State != GameState.Running)
        {
            return;
        }

        // Acotar dt para estabilidad física si ocurre un lag spike.
        dt = Math.Min(dt, 0.05);
        ElapsedSeconds += dt;

        double pace = CombatLabels.PaceMultiplier(PaceMode);

        UpdateExplosions(dt);
        UpdatePlayer(dt, pace);
        UpdateEnemies(dt, pace);
        UpdateBullets(dt, pace);
        UpdatePickups(dt);

        if (!_exitsUnlockedBroadcast && RoomCleared)
        {
            _exitsUnlockedBroadcast = true;
            RoomsCleared++;
            _visitedRooms[CurrentRoomCoord] = new RoomRecord(CurrentRoomCoord, RoomNumber, IsBossRoom, true);
            Score += IsBossRoom ? 500 : 150;
            if (RulesMode == CombatRulesMode.Tactico)
            {
                _audioEvents.Enqueue(AudioEventKind.GateUnlock);
            }
        }

        CheckExitTransition();
    }

    private void BuildRoom(int roomNumber, GridCoord coord, ExitDirection? enteredFrom)
    {
        _enemies.Clear();
        _bullets.Clear();
        _pickups.Clear();
        _explosions.Clear();

        bool bossRoom = roomNumber % 5 == 0;
        Map = ArenaMap.Generate(roomNumber, Seed, bossRoom, includeElectricFloors: RulesMode == CombatRulesMode.Tactico);
        _exitsUnlockedBroadcast = false;

        var spawn = Map.SpawnPositionForEntry(enteredFrom);
        Player.Position = spawn;
        Player.InvulnerableTimer = Math.Max(Player.InvulnerableTimer, 0.75);

        var roomRng = new Random(unchecked(Seed * 1009 ^ roomNumber * 6151 ^ coord.X * 197 ^ coord.Y * 353));

        if (bossRoom)
        {
            var bossPos = FindSafeSpawn(spawn, roomRng, minDistance: 5.5, preferredCenter: true);
            _enemies.Add(Enemy.Create(_nextEntityId++, EnemyKind.SectorBoss, bossPos, 0.2));
            // Escolta táctica mínima
            _enemies.Add(Enemy.Create(_nextEntityId++, EnemyKind.EmpDrone, FindSafeSpawn(spawn, roomRng, minDistance: 5.0)));
            _enemies.Add(Enemy.Create(_nextEntityId++, EnemyKind.Scout, FindSafeSpawn(spawn, roomRng, minDistance: 5.0)));
        }
        else
        {
            int count = Math.Min(10, 3 + roomNumber);
            for (int i = 0; i < count; i++)
            {
                var kind = PickEnemyClass(roomNumber, i, roomRng);
                var pos = FindSafeSpawn(spawn, roomRng, minDistance: 4.5);
                _enemies.Add(Enemy.Create(_nextEntityId++, kind, pos, i * 0.17));
            }
        }

        _visitedRooms[coord] = new RoomRecord(coord, roomNumber, bossRoom, Cleared: _enemies.Count == 0);
    }

    private static EnemyKind PickEnemyClass(int roomNumber, int index, Random rng)
    {
        if (roomNumber == 1)
        {
            return index switch
            {
                0 => EnemyKind.Scout,
                1 => EnemyKind.Trooper,
                2 => EnemyKind.Trooper,
                _ => EnemyKind.Scout
            };
        }

        int roll = rng.Next(100);
        if (roomNumber == 2)
        {
            return roll switch
            {
                < 30 => EnemyKind.Scout,
                < 60 => EnemyKind.Trooper,
                < 80 => EnemyKind.Heavy,
                _ => EnemyKind.EmpDrone
            };
        }

        return roll switch
        {
            < 20 => EnemyKind.Scout,
            < 44 => EnemyKind.Trooper,
            < 62 => EnemyKind.Heavy,
            < 82 => EnemyKind.Sniper,
            _ => EnemyKind.EmpDrone
        };
    }

    private Vec2 FindSafeSpawn(Vec2 playerPos, Random rng, double minDistance, bool preferredCenter = false)
    {
        if (preferredCenter)
        {
            var center = new Vec2(ArenaMap.GridWidth / 2.0, ArenaMap.GridHeight / 2.0);
            if (Map.CanOccupy(center, 0.9, exitsLocked: true) && center.DistanceTo(playerPos) >= minDistance * 0.7)
            {
                return center;
            }
        }

        for (int attempt = 0; attempt < 120; attempt++)
        {
            int gx = rng.Next(2, ArenaMap.GridWidth - 2);
            int gy = rng.Next(2, ArenaMap.GridHeight - 2);
            var pos = new Vec2(gx + 0.5, gy + 0.5);
            if (!Map.CanOccupy(pos, 0.55, exitsLocked: true))
            {
                continue;
            }
            if (pos.DistanceTo(playerPos) < minDistance)
            {
                continue;
            }
            bool overlapsEnemy = false;
            foreach (var e in _enemies)
            {
                if (e.Position.DistanceTo(pos) < 1.6)
                {
                    overlapsEnemy = true;
                    break;
                }
            }
            if (!overlapsEnemy)
            {
                return pos;
            }
        }

        return new Vec2(ArenaMap.GridWidth - 3.5, 3.5);
    }

    private void UpdatePlayer(double dt, double pace)
    {
        Player.InvulnerableTimer = Math.Max(0, Player.InvulnerableTimer - dt);
        Player.DashCooldown = Math.Max(0, Player.DashCooldown - dt);
        Player.FireCooldown = Math.Max(0, Player.FireCooldown - dt);
        Player.ElectricTickTimer = Math.Max(0, Player.ElectricTickTimer - dt);

        // Recarga de escudo en modo Táctico
        if (RulesMode == CombatRulesMode.Tactico && !Player.ShieldActive)
        {
            Player.ShieldRechargeTimer -= dt;
            if (Player.ShieldRechargeTimer <= 0)
            {
                Player.ShieldActive = true;
                Player.ShieldRechargeTimer = 0;
            }
        }

        // Enfriamiento del arma (escalado proporcionalmente a la nueva cadencia)
        double coolRate = Player.Overheated ? 0.28 : 0.30;
        Player.WeaponHeat = Math.Max(0, Player.WeaponHeat - coolRate * dt);
        if (Player.Overheated && Player.WeaponHeat <= OverheatCoolThreshold)
        {
            Player.Overheated = false;
        }

        // Movimiento
        bool exitsLocked = !ExitsOpen;
        if (Player.IsDashing)
        {
            Player.DashTimer = Math.Max(0, Player.DashTimer - dt);
            Player.Velocity = Player.DashDir * (PlayerState.DefaultDashSpeed * pace);
        }
        else
        {
            Player.Velocity = _moveInput * (PlayerBaseSpeed * pace);
        }

        if (Player.Velocity.LengthSquared > 1e-6)
        {
            Player.Position = Map.ResolveMovement(Player.Position, Player.Velocity * dt, Player.Radius, exitsLocked);
            Player.AnimPhase += dt * (Player.IsDashing ? 18.0 : 8.5) * pace;
        }

        // Suelo electrificado (no daña durante Dash)
        if (!Player.IsDashing && Map.IsElectricAt(Player.Position) && Player.ElectricTickTimer <= 0)
        {
            Player.ElectricTickTimer = 1.0;
            ApplyPlayerDamage("Descarga de suelo electrificado");
        }

        // Disparo (WASD o ratón opcional)
        Vec2 desiredFire = _fireInput.LengthSquared > 1e-6
            ? _fireInput
            : (_mouseFireHeld && _mouseAimDir.HasValue ? _mouseAimDir.Value : Vec2.Zero);

        if (desiredFire.LengthSquared > 1e-6)
        {
            Player.AimDir = desiredFire;
            TryFirePlayerWeapon(desiredFire, pace);
        }
    }

    private void TryFirePlayerWeapon(Vec2 dir, double pace)
    {
        if (Player.FireCooldown > 0)
        {
            return;
        }

        if (Player.ActiveWeapon == WeaponKind.PulsoEmp)
        {
            if (Player.EmpCharges > 0)
            {
                TriggerEmpPulse();
                Player.FireCooldown = 0.55;
            }
            return;
        }

        if (RulesMode == CombatRulesMode.Tactico && Player.Overheated)
        {
            return;
        }

        double bulletSpeed = 8.0 * Math.Max(0.85, pace);
        Vec2 muzzle = Player.Position + dir * (Player.Radius + 0.16);

        switch (Player.ActiveWeapon)
        {
            case WeaponKind.Plasma:
                _bullets.Add(new Bullet(_nextEntityId++, true, muzzle, dir * bulletSpeed, 0.14, 1, WeaponKind.Plasma));
                ShotsFired++;
                Player.FireCooldown = 0.24;
                AddWeaponHeat(0.11);
                _audioEvents.Enqueue(AudioEventKind.PlayerPlasma);
                break;

            case WeaponKind.LaserPerforante:
                _bullets.Add(new Bullet(_nextEntityId++, true, muzzle, dir * (bulletSpeed * 1.45), 0.13, 2, WeaponKind.LaserPerforante, piercing: true, maxLife: 2.5));
                ShotsFired++;
                Player.FireCooldown = 0.38;
                AddWeaponHeat(0.22);
                ConsumeSpecialAmmo(WeaponKind.LaserPerforante);
                _audioEvents.Enqueue(AudioEventKind.PlayerLaser);
                break;

            case WeaponKind.Dispersion:
                for (int i = -2; i <= 2; i++)
                {
                    var spreadDir = dir.Rotated(i * 0.14);
                    _bullets.Add(new Bullet(_nextEntityId++, true, muzzle, spreadDir * (bulletSpeed * 0.92), 0.11, 1, WeaponKind.Dispersion, maxLife: 1.1));
                    ShotsFired++;
                }
                Player.FireCooldown = 0.46;
                AddWeaponHeat(0.26);
                ConsumeSpecialAmmo(WeaponKind.Dispersion);
                _audioEvents.Enqueue(AudioEventKind.PlayerSpread);
                break;
        }
    }

    private void AddWeaponHeat(double amount)
    {
        if (RulesMode != CombatRulesMode.Tactico)
        {
            return;
        }
        Player.WeaponHeat = Math.Min(1.0, Player.WeaponHeat + amount);
        if (Player.WeaponHeat >= 1.0 && !Player.Overheated)
        {
            Player.Overheated = true;
            _audioEvents.Enqueue(AudioEventKind.Overheat);
        }
    }

    private void ConsumeSpecialAmmo(WeaponKind weapon)
    {
        if (!Player.WeaponAmmo.TryGetValue(weapon, out int ammo))
        {
            return;
        }
        ammo--;
        if (ammo <= 0)
        {
            Player.WeaponAmmo.Remove(weapon);
            Player.UnlockedWeapons.Remove(weapon);
            if (Player.ActiveWeapon == weapon)
            {
                Player.ActiveWeapon = WeaponKind.Plasma;
            }
        }
        else
        {
            Player.WeaponAmmo[weapon] = ammo;
        }
    }

    private void UpdateEnemies(double dt, double pace)
    {
        for (int i = _enemies.Count - 1; i >= 0; i--)
        {
            var e = _enemies[i];
            if (e.StunTimer > 0)
            {
                e.StunTimer = Math.Max(0, e.StunTimer - dt);
                e.IsTelegraphing = false;
                continue;
            }

            Vec2 toPlayer = Player.Position - e.Position;
            double distToPlayer = toPlayer.Length;
            Vec2 dirToPlayer = toPlayer.Normalized();
            bool hasLos = Map.HasLineOfSight(e.Position, Player.Position);

            e.Facing = dirToPlayer.LengthSquared > 1e-6 ? dirToPlayer : e.Facing;
            e.TurretAngle += dt * (e.TurretsActive ? 1.8 : 0.4);

            // Movimiento diferenciado por clase
            Vec2 moveDir = Vec2.Zero;
            if (e.Kind == EnemyKind.Sniper)
            {
                if (e.IsTelegraphing)
                {
                    moveDir = Vec2.Zero;
                }
                else if (distToPlayer < 6.0 && hasLos)
                {
                    moveDir = dirToPlayer * -0.7;
                }
                else if (!hasLos || distToPlayer > 11.5)
                {
                    moveDir = Map.FindNextStep(e.Position, Player.Position, avoidElectric: true);
                }
            }
            else if (e.Kind == EnemyKind.EmpDrone)
            {
                // Orbita/acorta distancia
                var path = hasLos ? dirToPlayer : Map.FindNextStep(e.Position, Player.Position);
                var tangent = new Vec2(-dirToPlayer.Y, dirToPlayer.X);
                moveDir = distToPlayer < 3.5 ? (tangent * 0.8 + dirToPlayer * 0.2).Normalized() : path;
            }
            else if (e.IsBoss)
            {
                var path = hasLos ? dirToPlayer : Map.FindNextStep(e.Position, Player.Position);
                moveDir = distToPlayer > 4.2 ? path : new Vec2(-dirToPlayer.Y, dirToPlayer.X) * 0.6;
            }
            else
            {
                moveDir = hasLos ? dirToPlayer : Map.FindNextStep(e.Position, Player.Position, avoidElectric: e.Kind != EnemyKind.Heavy);
            }

            if (moveDir.LengthSquared > 1e-6)
            {
                e.Velocity = moveDir * (e.Speed * pace);
                e.Position = Map.ResolveMovement(e.Position, e.Velocity * dt, e.Radius, exitsLocked: true);
                e.AnimPhase += dt * (e.Speed * 2.8) * pace;
            }

            // Separación simple entre enemigos
            for (int j = 0; j < _enemies.Count; j++)
            {
                if (i == j)
                {
                    continue;
                }
                var other = _enemies[j];
                Vec2 diff = e.Position - other.Position;
                double minDist = e.Radius + other.Radius + 0.08;
                double d = diff.Length;
                if (d > 1e-5 && d < minDist)
                {
                    double sepFactor = Math.Min(0.5, dt * 10.0);
                    var push = diff / d * ((minDist - d) * sepFactor);
                    e.Position = Map.ResolveMovement(e.Position, push, e.Radius, exitsLocked: true);
                }
            }

            // Contacto físico con el jugador
            if (e.Position.DistanceTo(Player.Position) < e.Radius + Player.Radius * 0.88)
            {
                ApplyPlayerDamage($"Colisión con {Enemy.DisplayName(e.Kind)}");
            }

            // Lógica de disparo con verificación de línea de visión (HasLineOfSight)
            if (e.Kind == EnemyKind.Sniper)
            {
                UpdateSniperWeapon(e, dt, pace, hasLos);
            }
            else
            {
                e.FireCooldown -= dt;
                if (e.FireCooldown <= 0 && hasLos)
                {
                    FireEnemyWeapon(e, dirToPlayer, pace);
                    e.FireCooldown = e.FireInterval / Math.Max(0.75, pace);
                }
            }
        }
    }

    private void UpdateSniperWeapon(Enemy sniper, double dt, double pace, bool hasLos)
    {
        if (sniper.IsTelegraphing)
        {
            sniper.TelegraphTimer -= dt;
            if (sniper.TelegraphTimer <= 0)
            {
                sniper.IsTelegraphing = false;
                var dir = (sniper.TelegraphTarget - sniper.Position).Normalized();
                if (dir.LengthSquared <= 1e-6)
                {
                    dir = sniper.Facing;
                }
                Vec2 muzzle = sniper.Position + dir * (sniper.Radius + 0.16);
                _bullets.Add(new Bullet(_nextEntityId++, false, muzzle, dir * (sniper.ProjectileSpeed * pace), 0.13, 1, WeaponKind.LaserPerforante));
                _audioEvents.Enqueue(AudioEventKind.EnemyShot);
                sniper.FireCooldown = sniper.FireInterval / Math.Max(0.75, pace);
            }
            return;
        }

        sniper.FireCooldown -= dt;
        if (sniper.FireCooldown <= 0 && hasLos)
        {
            sniper.IsTelegraphing = true;
            sniper.TelegraphTimer = sniper.TelegraphDuration;
            sniper.TelegraphTarget = Player.Position;
            _audioEvents.Enqueue(AudioEventKind.SniperTelegraph);
        }
    }

    private void FireEnemyWeapon(Enemy e, Vec2 dir, double pace)
    {
        double speed = e.ProjectileSpeed * pace;
        Vec2 muzzle = e.Position + dir * (e.Radius + 0.16);

        switch (e.Kind)
        {
            case EnemyKind.Heavy:
                for (int k = -1; k <= 1; k++)
                {
                    var d = dir.Rotated(k * 0.22);
                    _bullets.Add(new Bullet(_nextEntityId++, false, muzzle, d * speed, 0.16, 1, WeaponKind.Plasma));
                }
                break;

            case EnemyKind.SectorBoss:
                int volley = e.TurretsActive ? 5 : 3;
                int half = volley / 2;
                for (int k = -half; k <= half; k++)
                {
                    var d = dir.Rotated(k * 0.20);
                    _bullets.Add(new Bullet(_nextEntityId++, false, muzzle, d * speed, 0.17, 1, WeaponKind.Plasma));
                }
                if (e.TurretsActive)
                {
                    var t1 = new Vec2(Math.Cos(e.TurretAngle), Math.Sin(e.TurretAngle));
                    var t2 = t1 * -1;
                    _bullets.Add(new Bullet(_nextEntityId++, false, e.Position + t1 * 0.9, t1 * (speed * 0.85), 0.14, 1, WeaponKind.Plasma));
                    _bullets.Add(new Bullet(_nextEntityId++, false, e.Position + t2 * 0.9, t2 * (speed * 0.85), 0.14, 1, WeaponKind.Plasma));
                }
                break;

            case EnemyKind.EmpDrone:
                _bullets.Add(new Bullet(_nextEntityId++, false, muzzle, dir * speed, 0.14, 1, WeaponKind.PulsoEmp));
                break;

            default:
                _bullets.Add(new Bullet(_nextEntityId++, false, muzzle, dir * speed, 0.13, 1, WeaponKind.Plasma));
                break;
        }

        _audioEvents.Enqueue(AudioEventKind.EnemyShot);
    }

    private void UpdateBullets(double dt, double pace)
    {
        for (int i = _bullets.Count - 1; i >= 0; i--)
        {
            var b = _bullets[i];
            b.RemainingLife -= dt;
            if (b.RemainingLife <= 0)
            {
                _bullets.RemoveAt(i);
                continue;
            }

            b.Position += b.Velocity * dt;
            int gx = (int)Math.Floor(b.Position.X);
            int gy = (int)Math.Floor(b.Position.Y);

            if (!Map.InBounds(gx, gy))
            {
                _bullets.RemoveAt(i);
                continue;
            }

            var cell = Map.GetCell(gx, gy);
            if (cell == CellType.Wall)
            {
                _explosions.Add(new ExplosionEvent(b.Position, 0.45, 0, 0.22, false, "cyan"));
                _bullets.RemoveAt(i);
                continue;
            }

            if (cell == CellType.Barrier)
            {
                bool destroyed = Map.DamageBarrierAt(gx, gy, b.Damage);
                _explosions.Add(new ExplosionEvent(
                    new Vec2(gx + 0.5, gy + 0.5),
                    destroyed ? 1.15 : 0.55,
                    0,
                    destroyed ? 0.35 : 0.22,
                    false,
                    destroyed ? "orange" : "cyan"));
                _audioEvents.Enqueue(destroyed ? AudioEventKind.BarrierDestroy : AudioEventKind.BarrierCrack);
                _bullets.RemoveAt(i);
                continue;
            }

            if (b.FromPlayer)
            {
                bool consumed = false;
                for (int j = _enemies.Count - 1; j >= 0; j--)
                {
                    var e = _enemies[j];
                    if (b.HitEnemyIds.Contains(e.Id))
                    {
                        continue;
                    }
                    if (e.Position.DistanceTo(b.Position) <= e.Radius + b.Radius)
                    {
                        b.HitEnemyIds.Add(e.Id);
                        ShotsHit++;
                        DamageEnemy(e, b.Damage);
                        if (!b.Piercing)
                        {
                            consumed = true;
                            break;
                        }
                    }
                }
                if (consumed)
                {
                    _bullets.RemoveAt(i);
                }
            }
            else
            {
                if (Player.Position.DistanceTo(b.Position) <= Player.Radius + b.Radius)
                {
                    ApplyPlayerDamage("Impacto de proyectil hostil");
                    _bullets.RemoveAt(i);
                }
            }
        }

        _ = pace;
    }

    private void DamageEnemy(Enemy e, int damage)
    {
        if (e.TurretsActive)
        {
            e.TurretHp = Math.Max(0, e.TurretHp - damage);
            if (e.TurretHp == 0)
            {
                _explosions.Add(new ExplosionEvent(e.Position, 1.8, 0, 0.45, false, "orange"));
                Score += 300;
            }
            else
            {
                // Mientras las torretas sigan activas, absorben la mitad del impacto
                e.Hp -= Math.Max(1, damage / 2);
            }
        }
        else
        {
            e.Hp -= damage;
        }

        if (e.Hp > 0)
        {
            _explosions.Add(new ExplosionEvent(e.Position, 0.55, 0, 0.18, false, "yellow"));
            return;
        }

        _enemies.Remove(e);
        Score += e.ScoreValue;
        _killsByClass[e.Kind] = _killsByClass.GetValueOrDefault(e.Kind) + 1;

        if (e.IsBoss)
        {
            BossesDefeated++;
            _explosions.Add(new ExplosionEvent(e.Position, 2.8, 0, 0.75, false, "orange"));
            _audioEvents.Enqueue(AudioEventKind.BossDestroy);
            TrySpawnPickup(e.Position, forcePickup: true);
        }
        else if (e.Kind == EnemyKind.EmpDrone)
        {
            EmitEmpWave(e.Position, EmpDroneDeathRadius, EmpStunDuration, clearEnemyBullets: false);
            _audioEvents.Enqueue(AudioEventKind.EmpPulse);
            TrySpawnPickup(e.Position, forcePickup: false);
        }
        else
        {
            _explosions.Add(new ExplosionEvent(e.Position, e.Radius * 2.5, 0, 0.42, false, "orange"));
            _audioEvents.Enqueue(AudioEventKind.EnemyDestroy);
            TrySpawnPickup(e.Position, forcePickup: false);
        }
    }

    private void EmitEmpWave(Vec2 center, double radius, double stunDuration, bool clearEnemyBullets)
    {
        _explosions.Add(new ExplosionEvent(center, radius, 0, 0.55, IsEmp: true, ColorHint: "cyan"));

        foreach (var enemy in _enemies)
        {
            if (enemy.Position.DistanceTo(center) <= radius)
            {
                enemy.StunTimer = Math.Max(enemy.StunTimer, stunDuration);
                enemy.IsTelegraphing = false;
            }
        }

        if (clearEnemyBullets)
        {
            _bullets.RemoveAll(b => !b.FromPlayer && b.Position.DistanceTo(center) <= radius);
        }
    }

    private void TrySpawnPickup(Vec2 pos, bool forcePickup)
    {
        if (!forcePickup && _rng.NextDouble() > 0.32)
        {
            return;
        }

        double roll = _rng.NextDouble();
        if (roll < 0.30 && RulesMode == CombatRulesMode.Tactico && Player.HullHp < Player.MaxHullHp)
        {
            _pickups.Add(new Pickup(_nextEntityId++, PickupKind.Reparacion, pos));
        }
        else if (roll < 0.58)
        {
            _pickups.Add(new Pickup(_nextEntityId++, PickupKind.PulsoEmp, pos, WeaponKind.PulsoEmp));
        }
        else
        {
            var weapon = _rng.Next(2) == 0 ? WeaponKind.LaserPerforante : WeaponKind.Dispersion;
            _pickups.Add(new Pickup(_nextEntityId++, PickupKind.Arma, pos, weapon));
        }
    }

    private void UpdatePickups(double dt)
    {
        for (int i = _pickups.Count - 1; i >= 0; i--)
        {
            var p = _pickups[i];
            p.RemainingLife -= dt;
            p.PulsePhase += dt * 4.0;
            if (p.RemainingLife <= 0)
            {
                _pickups.RemoveAt(i);
                continue;
            }

            if (p.Position.DistanceTo(Player.Position) <= Player.Radius + p.Radius)
            {
                ApplyPickup(p);
                _pickups.RemoveAt(i);
            }
        }
    }

    private void ApplyPickup(Pickup p)
    {
        switch (p.Kind)
        {
            case PickupKind.Reparacion:
                Player.HullHp = Math.Min(Player.MaxHullHp, Player.HullHp + 1);
                Score += 50;
                break;

            case PickupKind.PulsoEmp:
                Player.EmpCharges = Math.Min(5, Player.EmpCharges + 1);
                Player.UnlockedWeapons.Add(WeaponKind.PulsoEmp);
                Score += 75;
                break;

            case PickupKind.Arma when p.Weapon.HasValue:
                var w = p.Weapon.Value;
                Player.UnlockedWeapons.Add(w);
                int grant = w == WeaponKind.LaserPerforante ? 10 : 8;
                Player.WeaponAmmo[w] = Player.WeaponAmmo.GetValueOrDefault(w) + grant;
                Player.ActiveWeapon = w;
                Score += 75;
                break;
        }
        _audioEvents.Enqueue(AudioEventKind.Pickup);
    }

    private void ApplyPlayerDamage(string cause)
    {
        if (State != GameState.Running || Player.InvulnerableTimer > 0)
        {
            return;
        }

        if (RulesMode == CombatRulesMode.Tactico && Player.ShieldActive)
        {
            Player.ShieldActive = false;
            Player.ShieldRechargeTimer = Player.ShieldRechargeDuration;
            Player.InvulnerableTimer = 0.85;
            ShieldBlocks++;
            _explosions.Add(new ExplosionEvent(Player.Position, 1.35, 0, 0.35, true, "cyan"));
            _audioEvents.Enqueue(AudioEventKind.ShieldCrack);
            return;
        }

        DamageTaken++;
        Player.HullHp--;
        Player.InvulnerableTimer = 1.0;

        if (Player.HullHp <= 0)
        {
            CauseOfDeath = cause;
            State = GameState.GameOver;
            _explosions.Add(new ExplosionEvent(Player.Position, 2.2, 0, 0.65, false, "orange"));
            _audioEvents.Enqueue(AudioEventKind.GameOver);
        }
        else
        {
            _explosions.Add(new ExplosionEvent(Player.Position, 1.0, 0, 0.28, false, "orange"));
            _audioEvents.Enqueue(AudioEventKind.HullHit);
        }
    }

    private void UpdateExplosions(double dt)
    {
        for (int i = _explosions.Count - 1; i >= 0; i--)
        {
            var next = _explosions[i] with { Age = _explosions[i].Age + dt };
            if (next.Finished)
            {
                _explosions.RemoveAt(i);
            }
            else
            {
                _explosions[i] = next;
            }
        }
    }

    private void CheckExitTransition()
    {
        if (!ExitsOpen)
        {
            return;
        }

        ExitDirection? exit = null;
        if (Player.Position.Y <= 0.55)
        {
            exit = ExitDirection.North;
        }
        else if (Player.Position.Y >= ArenaMap.GridHeight - 0.55)
        {
            exit = ExitDirection.South;
        }
        else if (Player.Position.X <= 0.55)
        {
            exit = ExitDirection.West;
        }
        else if (Player.Position.X >= ArenaMap.GridWidth - 0.55)
        {
            exit = ExitDirection.East;
        }

        if (!exit.HasValue)
        {
            return;
        }

        CurrentRoomCoord = exit.Value switch
        {
            ExitDirection.North => new GridCoord(CurrentRoomCoord.X, CurrentRoomCoord.Y - 1),
            ExitDirection.South => new GridCoord(CurrentRoomCoord.X, CurrentRoomCoord.Y + 1),
            ExitDirection.West => new GridCoord(CurrentRoomCoord.X - 1, CurrentRoomCoord.Y),
            ExitDirection.East => new GridCoord(CurrentRoomCoord.X + 1, CurrentRoomCoord.Y),
            _ => CurrentRoomCoord
        };

        RoomNumber++;
        Score += 100;
        BuildRoom(RoomNumber, CurrentRoomCoord, exit.Value);
        _audioEvents.Enqueue(AudioEventKind.RoomTransition);
    }

    public SessionSummary BuildSummary()
    {
        int totalKills = _killsByClass.Values.Sum();
        double accuracy = ShotsFired > 0 ? Math.Round(100.0 * ShotsHit / ShotsFired, 1) : 0.0;
        return new SessionSummary(
            RoomsCleared: RoomsCleared,
            TotalRoomsVisited: _visitedRooms.Count,
            Score: Score,
            TotalKills: totalKills,
            KillsByClass: new Dictionary<EnemyKind, int>(_killsByClass),
            ShotsFired: ShotsFired,
            ShotsHit: ShotsHit,
            AccuracyPercent: accuracy,
            DamageTaken: DamageTaken,
            ShieldBlocks: ShieldBlocks,
            DashesUsed: DashesUsed,
            EmpPulsesUsed: EmpPulsesUsed,
            BossesDefeated: BossesDefeated,
            ElapsedSeconds: Math.Round(ElapsedSeconds, 1),
            CauseOfDeath: string.IsNullOrEmpty(CauseOfDeath) ? "Misión finalizada" : CauseOfDeath,
            RulesMode: RulesMode,
            PaceMode: PaceMode,
            Seed: Seed);
    }
}
