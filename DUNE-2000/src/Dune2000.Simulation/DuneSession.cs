using System;
using System.Collections.Generic;
using System.Linq;

namespace Dune2000.Simulation;

public sealed class DuneSession
{
    public const double FixedMaxDt = 0.05;
    public const double ErosionRatePerSecond = 1.6;
    public const double HarvesterHarvestRate = 75.0;
    public const double HarvesterUnloadRate = 240.0;
    public const double DeviationDurationSeconds = 14.0;
    public const double StealthRevealRange = 2.6;
    public const int BuildAdjacencyRange = 2;

    private readonly Random _rng;
    private readonly List<Building> _buildings = new();
    private readonly List<Unit> _units = new();
    private readonly List<Sandworm> _worms = new();
    private readonly List<Projectile> _projectiles = new();
    private readonly List<VisualEffect> _effects = new();
    private readonly List<GameEvent> _pendingEvents = new();
    private readonly Dictionary<TeamId, FactionState> _factions = new();
    private readonly List<SimVec2> _wormPatrolPoints = new();
    private readonly List<SimVec2> _bloomPoints = new();

    private DuneAi? _enemyAi;
    private DuneAi? _enemy2Ai;
    private readonly Dictionary<int, List<int>> _controlGroups = new();
    private int _nextId = 1;
    private int _obstacleGridVersion;
    private double _fogTimer;
    private double _spiceBloomTimer = 42.0;
    private double _starportPriceTimer = 25.0;
    private double _starportPriceFactor = 1.0;

    public MapDef CurrentMap { get; private set; }
    public TileCell[,] Tiles { get; private set; }
    public int Width => CurrentMap.Width;
    public int Height => CurrentMap.Height;

    public GameMode Mode { get; private set; }
    public Difficulty Difficulty { get; private set; }
    public CampaignMissionDef? CurrentMission { get; private set; }
    public GameOutcome Outcome { get; private set; } = GameOutcome.Playing;
    public string OutcomeReason { get; private set; } = string.Empty;
    public double ElapsedSeconds { get; private set; }
    public bool IsPaused { get; set; }
    public bool EnableAi { get; set; } = true;
    public bool EnableSandworms { get; set; } = true;
    public bool ThreeHouseSkirmish { get; private set; }
    public double StarportPriceFactor => _starportPriceFactor;
    public string LastStatusMessage { get; private set; } = "Listo para conquistar Arrakis.";

    public IReadOnlyList<Building> Buildings => _buildings;
    public IReadOnlyList<Unit> Units => _units;
    public IReadOnlyList<Sandworm> Worms => _worms;
    public IReadOnlyList<Projectile> Projectiles => _projectiles;
    public IReadOnlyList<VisualEffect> Effects => _effects;

    public DuneSession(
        HouseId playerHouse = HouseId.Atreides,
        HouseId enemyHouse = HouseId.Harkonnen,
        string mapId = "arrakeen_basin",
        Difficulty difficulty = Difficulty.Comandante,
        GameMode mode = GameMode.Skirmish,
        CampaignMissionDef? mission = null,
        int? seedOverride = null,
        bool threeHouseSkirmish = false)
    {
        Mode = mode;
        CurrentMission = mission;
        Difficulty = mission?.Difficulty ?? difficulty;
        ThreeHouseSkirmish = threeHouseSkirmish && mission == null;
        CurrentMap = MapCatalog.MapsById.TryGetValue(mission?.MapId ?? mapId, out var map)
            ? map
            : MapCatalog.Maps[0];
        _rng = new Random(seedOverride ?? (CurrentMap.Seed + (int)playerHouse * 97 + (int)enemyHouse * 31 + (ThreeHouseSkirmish ? 13 : 0)));
        Tiles = MapCatalog.GenerateMap(CurrentMap, out _wormPatrolPoints, out _bloomPoints);

        InitializeMatch(playerHouse, enemyHouse, mission);
    }

    public FactionState GetFaction(TeamId team) => _factions[team];
    public FactionState PlayerFaction => _factions[TeamId.Player];
    public FactionState EnemyFaction => _factions[TeamId.Enemy];
    public FactionState? Enemy2Faction => _factions.TryGetValue(TeamId.Enemy2, out var f) ? f : null;
    public bool HasFaction(TeamId team) => _factions.ContainsKey(team);

    public IReadOnlyList<GameEvent> DrainEvents()
    {
        if (_pendingEvents.Count == 0)
        {
            return Array.Empty<GameEvent>();
        }

        var copy = _pendingEvents.ToList();
        _pendingEvents.Clear();
        return copy;
    }

    private void InitializeMatch(HouseId playerHouse, HouseId enemyHouse, CampaignMissionDef? mission)
    {
        int playerSolaris = mission?.PlayerStartSolaris ?? 3000;
        int enemySolaris = mission?.EnemyStartSolaris ?? (Difficulty switch
        {
            Difficulty.Iniciado => 1800,
            Difficulty.Comandante => 2600,
            _ => 3200
        });

        _factions[TeamId.Player] = new FactionState
        {
            Team = TeamId.Player,
            House = playerHouse,
            IsAi = false,
            Solaris = playerSolaris
        };

        _factions[TeamId.Enemy] = new FactionState
        {
            Team = TeamId.Enemy,
            House = enemyHouse,
            IsAi = true,
            Solaris = enemySolaris
        };

        // Player starting assets
        int px = CurrentMap.PlayerSpawnX;
        int py = CurrentMap.PlayerSpawnY;
        if (mission != null && !mission.StartWithBaseBuilt)
        {
            // Mission 1 starts with MCV ready to deploy + scout escort
            SpawnUnit(TeamId.Player, UnitType.Mcv, new SimVec2(px + 1.5, py + 1.5));
            SpawnUnit(TeamId.Player, UnitType.LightInfantry, new SimVec2(px + 4.0, py + 1.0));
            SpawnUnit(TeamId.Player, UnitType.LightInfantry, new SimVec2(px + 4.0, py + 2.5));
            SpawnUnit(TeamId.Player, HouseCatalog.HousesById[playerHouse].LightScoutUnit, new SimVec2(px + 2.0, py + 4.0));
            LastStatusMessage = "Despliega tu MCV en la meseta de roca para fundar tu base.";
        }
        else
        {
            PlaceConcreteImmediate(TeamId.Player, px, py, 3, 2);
            SpawnBuildingInternal(TeamId.Player, BuildingType.ConstructionYard, px, py, onFullConcrete: true);
            PlaceConcreteImmediate(TeamId.Player, px + 4, py, 2, 2);
            SpawnBuildingInternal(TeamId.Player, BuildingType.WindTrap, px + 4, py, onFullConcrete: true);
            PlaceConcreteImmediate(TeamId.Player, px, py + 3, 3, 2);
            var playerRef = SpawnBuildingInternal(TeamId.Player, BuildingType.Refinery, px, py + 3, onFullConcrete: true);
            SpawnHarvesterForRefinery(playerRef);
            SpawnUnit(TeamId.Player, HouseCatalog.HousesById[playerHouse].LightScoutUnit, new SimVec2(px + 6.5, py + 1.5));
            SpawnUnit(TeamId.Player, UnitType.LightInfantry, new SimVec2(px + 5.5, py + 3.5));
            SpawnUnit(TeamId.Player, UnitType.Trooper, new SimVec2(px + 6.5, py + 3.5));
        }

        // Enemy starting base (parity with player in Skirmish and early Campaign missions)
        int ex = CurrentMap.EnemySpawnX;
        int ey = CurrentMap.EnemySpawnY;
        PlaceConcreteImmediate(TeamId.Enemy, ex, ey, 3, 2);
        SpawnBuildingInternal(TeamId.Enemy, BuildingType.ConstructionYard, ex, ey, onFullConcrete: true);
        PlaceConcreteImmediate(TeamId.Enemy, ex - 3, ey, 2, 2);
        SpawnBuildingInternal(TeamId.Enemy, BuildingType.WindTrap, ex - 3, ey, onFullConcrete: true);
        PlaceConcreteImmediate(TeamId.Enemy, ex, ey + 3, 3, 2);
        var enemyRef = SpawnBuildingInternal(TeamId.Enemy, BuildingType.Refinery, ex, ey + 3, onFullConcrete: true);
        SpawnHarvesterForRefinery(enemyRef);
        if (mission != null && mission.Index >= 2)
        {
            PlaceConcreteImmediate(TeamId.Enemy, ex - 3, ey + 3, 2, 2);
            SpawnBuildingInternal(TeamId.Enemy, BuildingType.Barracks, ex - 3, ey + 3, onFullConcrete: true);
        }

        var enemyScout = HouseCatalog.HousesById[enemyHouse].LightScoutUnit;
        if (mission != null && !mission.StartWithBaseBuilt)
        {
            // Misión 1: defensa inicial mínima mientras el jugador despliega su MCV
            SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(ex - 1.5, ey + 5.8));
            SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(ex - 2.3, ey + 5.8));
        }
        else if (mission == null)
        {
            // Escaramuza: paridad justa con el jugador según dificultad
            switch (Difficulty)
            {
                case Difficulty.Iniciado:
                    SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(ex - 1.5, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, enemyScout, new SimVec2(ex - 2.3, ey + 5.8));
                    break;
                case Difficulty.Comandante:
                    SpawnUnit(TeamId.Enemy, enemyScout, new SimVec2(ex - 1.5, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(ex - 2.3, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, UnitType.Trooper, new SimVec2(ex - 3.1, ey + 5.8));
                    break;
                default:
                    SpawnUnit(TeamId.Enemy, enemyScout, new SimVec2(ex - 1.5, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, UnitType.LightInfantry, new SimVec2(ex - 2.3, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, UnitType.Trooper, new SimVec2(ex - 3.1, ey + 5.8));
                    SpawnUnit(TeamId.Enemy, UnitType.Quad, new SimVec2(ex - 3.9, ey + 5.8));
                    break;
            }
        }
        else
        {
            // Campaña Misiones 2-6: escalado progresivo
            int totalEnemy = 2 + mission.ExtraEnemyUnits;
            for (int i = 0; i < totalEnemy; i++)
            {
                var uType = i % 4 == 3 ? UnitType.Quad : (i % 2 == 1 ? UnitType.Trooper : enemyScout);
                SpawnUnit(TeamId.Enemy, uType, new SimVec2(ex - 1.5 - (i * 0.6), ey + 5.8));
            }
        }

        // Spawn sandworms on open sand
        int wormCount = mission?.WormCount ?? CurrentMap.InitialWormCount;
        for (int i = 0; i < wormCount && _wormPatrolPoints.Count > 0; i++)
        {
            var pt = _wormPatrolPoints[i % _wormPatrolPoints.Count];
            var safe = FindNearestSandTile(pt);
            _worms.Add(new Sandworm
            {
                Id = _nextId++,
                Position = safe,
                TargetPos = _wormPatrolPoints[(i + 1) % _wormPatrolPoints.Count],
                PatrolIndex = (i + 1) % _wormPatrolPoints.Count
            });
        }

        bool extraGrace = mission != null && !mission.StartWithBaseBuilt;
        _enemyAi = new DuneAi(TeamId.Enemy, Difficulty, extraGrace);

        if (ThreeHouseSkirmish)
        {
            var thirdHouse = Enum.GetValues<HouseId>()
                .FirstOrDefault(h => h != playerHouse && h != enemyHouse);
            if (thirdHouse == playerHouse || thirdHouse == enemyHouse)
            {
                thirdHouse = HouseId.Ordos;
            }

            _factions[TeamId.Enemy2] = new FactionState
            {
                Team = TeamId.Enemy2,
                House = thirdHouse,
                IsAi = true,
                Solaris = enemySolaris
            };

            var (e2x, e2y) = ChooseThirdHouseSpawn(px, py, ex, ey);
            PrepareThirdHousePlateau(e2x, e2y);
            PlaceConcreteImmediate(TeamId.Enemy2, e2x, e2y, 3, 2);
            SpawnBuildingInternal(TeamId.Enemy2, BuildingType.ConstructionYard, e2x, e2y, onFullConcrete: true);
            PlaceConcreteImmediate(TeamId.Enemy2, e2x + 4, e2y, 2, 2);
            SpawnBuildingInternal(TeamId.Enemy2, BuildingType.WindTrap, e2x + 4, e2y, onFullConcrete: true);
            PlaceConcreteImmediate(TeamId.Enemy2, e2x, e2y + 3, 3, 2);
            var e2Ref = SpawnBuildingInternal(TeamId.Enemy2, BuildingType.Refinery, e2x, e2y + 3, onFullConcrete: true);
            SpawnHarvesterForRefinery(e2Ref);

            var e2Scout = HouseCatalog.HousesById[thirdHouse].LightScoutUnit;
            SpawnUnit(TeamId.Enemy2, e2Scout, new SimVec2(e2x + 5.5, e2y + 5.5));
            SpawnUnit(TeamId.Enemy2, UnitType.LightInfantry, new SimVec2(e2x + 4.3, e2y + 5.5));
            if (Difficulty != Difficulty.Iniciado)
            {
                SpawnUnit(TeamId.Enemy2, UnitType.Trooper, new SimVec2(e2x + 3.2, e2y + 5.5));
            }
            if (Difficulty == Difficulty.Emperador)
            {
                SpawnUnit(TeamId.Enemy2, UnitType.Quad, new SimVec2(e2x + 6.5, e2y + 5.5));
            }

            _enemy2Ai = new DuneAi(TeamId.Enemy2, Difficulty, extraGrace);
        }

        foreach (var team in _factions.Keys.ToList())
        {
            RecalculatePowerAndSilos(team);
        }
        UpdateFogOfWar();
    }

    private (int X, int Y) ChooseThirdHouseSpawn(int px, int py, int ex, int ey)
    {
        var pVec = new SimVec2(px + 2.5, py + 2.5);
        var eVec = new SimVec2(ex + 1.5, ey + 2.5);
        var candidates = new (int X, int Y)[]
        {
            (Math.Clamp(px, 6, Width - 12), Math.Clamp(ey, 6, Height - 12)),
            (Math.Clamp(ex - 4, 6, Width - 12), Math.Clamp(py - 2, 6, Height - 12)),
            (Math.Clamp(Width / 2 - 3, 8, Width - 12), 7),
            (Math.Clamp(Width / 2 - 3, 8, Width - 12), Math.Clamp(Height - 13, 8, Height - 12)),
            (8, 8),
            (Math.Clamp(Width - 14, 8, Width - 12), Math.Clamp(Height - 13, 8, Height - 12))
        };

        (int X, int Y) best = candidates[0];
        double bestScore = -1.0;
        foreach (var c in candidates)
        {
            var cVec = new SimVec2(c.X + 2.5, c.Y + 2.5);
            double minDist = Math.Min(cVec.DistanceTo(pVec), cVec.DistanceTo(eVec));
            if (minDist > bestScore)
            {
                bestScore = minDist;
                best = c;
            }
        }
        return best;
    }

    private void PrepareThirdHousePlateau(int x0, int y0)
    {
        for (int dy = -2; dy <= 7; dy++)
        {
            for (int dx = -2; dx <= 8; dx++)
            {
                int x = x0 + dx;
                int y = y0 + dy;
                if (!InBounds(x, y)) continue;
                var cell = Tiles[x, y];
                if (cell.BuildingId != 0) continue;
                cell.Terrain = TerrainType.Rock;
                cell.SpiceAmount = 0;
            }
        }

        // Nearby spice patch so the third House harvester starts gathering quickly
        int sx = Math.Clamp(x0 + 10, 3, Width - 4);
        int sy = Math.Clamp(y0 + 7, 3, Height - 4);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                int x = sx + dx;
                int y = sy + dy;
                if (!InBounds(x, y)) continue;
                var cell = Tiles[x, y];
                if (cell.BuildingId != 0 || cell.Terrain == TerrainType.Cliff) continue;
                double d = Math.Sqrt(dx * dx + dy * dy);
                if (d <= 2.3)
                {
                    cell.Terrain = d <= 1.2 ? TerrainType.SpiceRich : TerrainType.SpiceLight;
                    cell.SpiceAmount = Math.Max(cell.SpiceAmount, d <= 1.2 ? 260 : 140);
                }
            }
        }
    }

    public void Update(double rawDt)
    {
        if (IsPaused || Outcome != GameOutcome.Playing)
        {
            return;
        }

        double dt = Math.Clamp(rawDt, 0.0, FixedMaxDt);
        if (dt <= 0.0)
        {
            return;
        }

        ElapsedSeconds += dt;

        // Tick status & cooldown timers
        foreach (var team in _factions.Keys)
        {
            UpdateFactionTimers(team, dt);
        }

        // Starport market fluctuation
        _starportPriceTimer -= dt;
        if (_starportPriceTimer <= 0.0)
        {
            _starportPriceTimer = 28.0;
            _starportPriceFactor = 0.85 + (_rng.NextDouble() * 0.35);
        }

        // Periodic Spice Blooms
        _spiceBloomTimer -= dt;
        if (_spiceBloomTimer <= 0.0)
        {
            _spiceBloomTimer = 46.0 + (_rng.NextDouble() * 18.0);
            TriggerNextSpiceBloom();
        }

        foreach (var team in _factions.Keys)
        {
            UpdateProduction(team, dt);
        }
        UpdateBuildings(dt);
        UpdateUnits(dt);
        UpdateProjectiles(dt);
        if (EnableSandworms)
        {
            UpdateSandworms(dt);
        }
        UpdateEffects(dt);

        if (EnableAi && _enemyAi != null)
        {
            _enemyAi.Update(this, dt);
        }
        if (EnableAi && _enemy2Ai != null)
        {
            _enemy2Ai.Update(this, dt);
        }

        foreach (var team in _factions.Keys)
        {
            RecalculatePowerAndSilos(team);
        }

        _fogTimer -= dt;
        if (_fogTimer <= 0.0)
        {
            _fogTimer = 0.25;
            UpdateFogOfWar();
        }

        CleanupDeadEntities();
        CheckOutcome();
    }

    // ------------------------------------------------------------------
    // Queries & helpers
    // ------------------------------------------------------------------

    public bool InBounds(int tx, int ty) => tx >= 0 && ty >= 0 && tx < Width && ty < Height;

    public TileCell GetTile(int tx, int ty) => Tiles[Math.Clamp(tx, 0, Width - 1), Math.Clamp(ty, 0, Height - 1)];

    public Building? GetBuilding(int id) => _buildings.FirstOrDefault(b => b.Id == id && b.IsAlive);

    public Unit? GetUnit(int id) => _units.FirstOrDefault(u => u.Id == id && u.IsAlive);

    public HashSet<BuildingType> GetOwnedBuildingTypes(TeamId team) =>
        _buildings.Where(b => b.Team == team && b.IsAlive).Select(b => b.Type).ToHashSet();

    public IReadOnlyList<Unit> GetSelectedPlayerUnits() =>
        _units.Where(u => u.Team == TeamId.Player && u.IsAlive && u.IsSelected && !u.IsCarried).ToList();

    public int GetStarportPrice(UnitType type)
    {
        var def = HouseCatalog.UnitsByType[type];
        int basePrice = def.StarportBasePrice > 0 ? def.StarportBasePrice : def.Cost;
        return Math.Max(35, (int)Math.Round(basePrice * _starportPriceFactor));
    }

    public bool IsUnitVisibleToTeam(Unit unit, TeamId viewerTeam)
    {
        if (!unit.IsAlive || unit.IsCarried) return false;
        if (unit.Team == viewerTeam) return true;

        var def = HouseCatalog.UnitsByType[unit.Type];
        if (!def.IsStealth || unit.RevealTimer > 0.0)
        {
            if (viewerTeam == TeamId.Player)
            {
                int tx = Math.Clamp((int)unit.Position.X, 0, Width - 1);
                int ty = Math.Clamp((int)unit.Position.Y, 0, Height - 1);
                return Tiles[tx, ty].Fog == FogState.Visible;
            }
            return true;
        }

        // Stealth units are only visible if an enemy unit/building is close
        bool nearUnit = _units.Any(other => other.Team == viewerTeam && other.IsAlive && !other.IsCarried &&
                                            other.Position.DistanceTo(unit.Position) <= StealthRevealRange);
        if (nearUnit) return true;

        return _buildings.Any(b => b.Team == viewerTeam && b.IsAlive &&
                                   b.Center.DistanceTo(unit.Position) <= StealthRevealRange + 0.8);
    }

    public bool IsWormActiveNear(SimVec2 pos, double range) =>
        _worms.Any(w => w.State is WormState.Alerted or WormState.Surfacing or WormState.Engulfing &&
                        w.Position.DistanceTo(pos) <= range);

    public string GetNextRecommendedStep()
    {
        if (Outcome == GameOutcome.Victory) return "¡Victoria en Arrakis! Revisa el resumen o avanza de misión.";
        if (Outcome == GameOutcome.Defeat) return "Tu presencia cayó. Reinicia la batalla con otra estrategia.";

        var p = PlayerFaction;
        var owned = GetOwnedBuildingTypes(TeamId.Player);

        var activeWorm = _worms.FirstOrDefault(w => w.State is WormState.Alerted or WormState.Surfacing or WormState.Engulfing);
        if (activeWorm != null)
        {
            return "¡Alarma sísmica! Shai-Hulud detectó vibraciones: retira cosechadoras y tropas hacia la roca.";
        }

        if (p.HasLowPower)
        {
            return "Déficit de energía: construye una Trampa de Viento para reactivar el radar y las torretas.";
        }

        if (!owned.Contains(BuildingType.ConstructionYard))
        {
            if (_units.Any(u => u.Team == TeamId.Player && u.IsAlive && u.Type == UnitType.Mcv))
            {
                return "Paso 1: Selecciona tu MCV y pulsa Desplegar (D) sobre roca firme.";
            }
            return "Construye o protege tu Centro de Construcción.";
        }

        if (!owned.Contains(BuildingType.WindTrap))
        {
            return "Paso 2: Coloca una Trampa de Viento (energía) sobre losas de hormigón.";
        }

        if (!owned.Contains(BuildingType.Refinery))
        {
            return "Paso 3: Pon Losas de Hormigón y construye una Refinería (incluye Cosechadora gratis).";
        }

        if (p.Solaris >= p.SiloCapacity * 0.9)
        {
            return "Silos casi llenos: construye un Silo de Especia o gasta Solaris en ejército.";
        }

        if (!owned.Contains(BuildingType.Barracks))
        {
            return "Paso 4: Construye un Cuartel para entrenar infantería y defender la meseta.";
        }

        if (!owned.Contains(BuildingType.LightFactory))
        {
            return "Paso 5: Construye una Fábrica Ligera para explorar y hostigar al enemigo.";
        }

        if (!owned.Contains(BuildingType.Outpost))
        {
            return "Paso 6: Construye un Puesto Avanzado (Outpost) para activar el minimapa radar.";
        }

        if (!owned.Contains(BuildingType.HeavyFactory))
        {
            return "Paso 7: Levanta la Fábrica Pesada para desplegar Tanques de Combate y Artillería.";
        }

        if (p.ReadyBuilding.HasValue)
        {
            return $"Estructura lista: coloca tu {HouseCatalog.BuildingsByType[p.ReadyBuilding.Value].Name} sobre roca.";
        }

        if (p.PalaceReady)
        {
            return "¡Palacio cargado! Activa tu superarma de Casa desde la pestaña Puerto / Superarma.";
        }

        if (p.House == HouseId.Atreides && p.AirstrikeReady && owned.Contains(BuildingType.HighTechFactory))
        {
            return "Ataque aéreo Ornitóptero listo: lánzalo contra la base rival.";
        }

        if (!owned.Contains(BuildingType.IxResearchCenter))
        {
            return "Investiga el Centro Ix para desbloquear tu tanque especial de Casa.";
        }

        if (!owned.Contains(BuildingType.Palace))
        {
            return "Construye el Starport o el Palacio para desatar tu arma definitiva.";
        }

        return "Coordina tanques y artillería contra el enemigo; vigila tus cosechadoras del gusano.";
    }

    // ------------------------------------------------------------------
    // Player & AI Commands
    // ------------------------------------------------------------------

    public PlacementEvaluation EvaluatePlacement(TeamId team, BuildingType type, int tileX, int tileY)
    {
        if (!HouseCatalog.BuildingsByType.TryGetValue(type, out var def))
        {
            return new PlacementEvaluation(PlacementStatus.Invalid, "Edificio desconocido.");
        }

        if (type == BuildingType.ConcreteSlab)
        {
            bool anyValid = false;
            for (int dy = 0; dy < def.Height; dy++)
            {
                for (int dx = 0; dx < def.Width; dx++)
                {
                    int x = tileX + dx;
                    int y = tileY + dy;
                    if (!InBounds(x, y)) continue;
                    var cell = Tiles[x, y];
                    if (cell.Terrain == TerrainType.Rock && !cell.HasConcrete && cell.BuildingId == 0)
                    {
                        anyValid = true;
                    }
                }
            }

            if (!anyValid)
            {
                return new PlacementEvaluation(PlacementStatus.Invalid, "Requiere roca libre para colocar losas.");
            }

            if (!IsNearFriendlyBuilding(team, tileX, tileY, def.Width, def.Height, BuildAdjacencyRange + 1))
            {
                return new PlacementEvaluation(PlacementStatus.Invalid, "Demasiado lejos de tu base.");
            }

            return new PlacementEvaluation(PlacementStatus.ValidConcrete, "Losa de hormigón lista (evita 50 % HP).");
        }

        bool allConcrete = true;
        for (int dy = 0; dy < def.Height; dy++)
        {
            for (int dx = 0; dx < def.Width; dx++)
            {
                int x = tileX + dx;
                int y = tileY + dy;
                if (!InBounds(x, y))
                {
                    return new PlacementEvaluation(PlacementStatus.Invalid, "Fuera de los límites del mapa.");
                }

                var cell = Tiles[x, y];
                if (cell.Terrain is not (TerrainType.Rock or TerrainType.Concrete))
                {
                    return new PlacementEvaluation(PlacementStatus.Invalid, "Solo se puede construir sobre roca firme.");
                }

                if (cell.BuildingId != 0)
                {
                    return new PlacementEvaluation(PlacementStatus.Invalid, "Espacio ocupado por otro edificio.");
                }

                if (!cell.HasConcrete && cell.Terrain != TerrainType.Concrete)
                {
                    allConcrete = false;
                }
            }
        }

        if (type != BuildingType.ConstructionYard &&
            !IsNearFriendlyBuilding(team, tileX, tileY, def.Width, def.Height, BuildAdjacencyRange))
        {
            return new PlacementEvaluation(PlacementStatus.Invalid, "Debe estar adyacente a tu base.");
        }

        return allConcrete
            ? new PlacementEvaluation(PlacementStatus.ValidConcrete, "Losa completa: 100 % HP sin erosión.")
            : new PlacementEvaluation(PlacementStatus.ValidBareRock, "Roca sin losa: 50 % HP inicial + erosión.");
    }

    public CommandResult StartBuildingConstruction(TeamId team, BuildingType type)
    {
        var faction = GetFaction(team);
        var owned = GetOwnedBuildingTypes(team);

        if (!HouseCatalog.CanBuildBuilding(type, owned))
        {
            return Fail("Faltan edificios prerrequisito.");
        }

        if (faction.ActiveBuilding != null)
        {
            return Fail("Ya hay una construcción en curso.");
        }

        if (faction.ReadyBuilding.HasValue)
        {
            return Fail("Coloca primero la estructura que ya está lista.");
        }

        var def = HouseCatalog.BuildingsByType[type];
        if (faction.Solaris < def.Cost)
        {
            return Fail($"Solaris insuficientes ({def.Cost} requeridos).");
        }

        faction.Solaris -= def.Cost;
        faction.ActiveBuilding = new ProductionItem
        {
            IsBuilding = true,
            BuildingType = type,
            CostPaid = def.Cost,
            TotalTime = def.BuildTime
        };

        return Ok($"Construyendo {def.Name}...");
    }

    public CommandResult PlaceBuilding(TeamId team, BuildingType type, int tileX, int tileY, bool freeImmediate = false)
    {
        var faction = GetFaction(team);
        if (!freeImmediate && faction.ReadyBuilding != type)
        {
            return Fail("Ese edificio no está listo para colocarse.");
        }

        var eval = EvaluatePlacement(team, type, tileX, tileY);
        if (eval.Status == PlacementStatus.Invalid)
        {
            return Fail(eval.Reason);
        }

        var def = HouseCatalog.BuildingsByType[type];
        if (type == BuildingType.ConcreteSlab)
        {
            PlaceConcreteImmediate(team, tileX, tileY, def.Width, def.Height);
            if (!freeImmediate)
            {
                faction.ReadyBuilding = null;
            }
            EmitEvent(GameEventKind.BuildingPlaced, new SimVec2(tileX + 1, tileY + 1), team, "Losas colocadas");
            return Ok("Losas de hormigón instaladas.");
        }

        bool fullConcrete = eval.Status == PlacementStatus.ValidConcrete;
        var building = SpawnBuildingInternal(team, type, tileX, tileY, fullConcrete);
        if (!freeImmediate)
        {
            faction.ReadyBuilding = null;
        }

        if (type == BuildingType.Refinery)
        {
            SpawnHarvesterForRefinery(building);
        }

        faction.BuildingsBuilt++;
        RecalculatePowerAndSilos(team);
        UpdateFogOfWar();
        EmitEvent(GameEventKind.BuildingPlaced, building.Center, team, def.Name);

        return fullConcrete
            ? Ok($"{def.Name} construido al 100 % HP.")
            : Ok($"{def.Name} en roca pelada: ¡50 % HP y sujeto a erosión!");
    }

    public void PlaceConcreteImmediate(TeamId team, int tileX, int tileY, int width, int height)
    {
        for (int dy = 0; dy < height; dy++)
        {
            for (int dx = 0; dx < width; dx++)
            {
                int x = tileX + dx;
                int y = tileY + dy;
                if (!InBounds(x, y)) continue;
                var cell = Tiles[x, y];
                if (cell.Terrain == TerrainType.Rock)
                {
                    cell.HasConcrete = true;
                    cell.Terrain = TerrainType.Concrete;
                }
            }
        }
    }

    public CommandResult CancelBuildingConstruction(TeamId team)
    {
        var faction = GetFaction(team);
        if (faction.ActiveBuilding != null)
        {
            faction.Solaris += faction.ActiveBuilding.CostPaid;
            faction.ActiveBuilding = null;
            return Ok("Construcción cancelada (Solaris reembolsados).");
        }
        if (faction.ReadyBuilding.HasValue)
        {
            faction.Solaris += HouseCatalog.BuildingsByType[faction.ReadyBuilding.Value].Cost;
            faction.ReadyBuilding = null;
            return Ok("Estructura cancelada y reembolsada.");
        }
        return Fail("No hay ninguna construcción para cancelar.");
    }

    public CommandResult QueueUnit(TeamId team, UnitType type)
    {
        var faction = GetFaction(team);
        var owned = GetOwnedBuildingTypes(team);

        if (!HouseCatalog.CanBuildUnit(type, faction.House, owned))
        {
            return Fail("Unidad bloqueada para tu Casa o faltan edificios.");
        }

        var def = HouseCatalog.UnitsByType[type];
        if (faction.Solaris < def.Cost)
        {
            return Fail($"Solaris insuficientes ({def.Cost}).");
        }

        var queue = GetQueueForProducer(faction, def.ProducerBuilding);
        if (queue.Count >= 6)
        {
            return Fail("Cola de producción llena (máximo 6).");
        }

        faction.Solaris -= def.Cost;
        queue.Add(new ProductionItem
        {
            IsBuilding = false,
            UnitType = type,
            CostPaid = def.Cost,
            TotalTime = def.BuildTime
        });

        return Ok($"{def.Name} añadido a la cola.");
    }

    public CommandResult AddToStarportCart(TeamId team, UnitType type)
    {
        var faction = GetFaction(team);
        if (!GetOwnedBuildingTypes(team).Contains(BuildingType.Starport))
        {
            return Fail("Construye primero un Puerto Espacial CHOAM.");
        }
        if (faction.StarportCart.Count >= 5)
        {
            return Fail("Pedido máximo de 5 unidades por Carryall.");
        }
        var def = HouseCatalog.UnitsByType[type];
        if (!def.AvailableInStarport || (def.HouseOnly.HasValue && def.HouseOnly.Value != faction.House))
        {
            return Fail("Unidad no disponible en CHOAM para tu Casa.");
        }
        faction.StarportCart.Add(type);
        return Ok($"{def.ShortName} añadido al pedido CHOAM.");
    }

    public void ClearStarportCart(TeamId team) => GetFaction(team).StarportCart.Clear();

    public CommandResult PlaceStarportOrder(TeamId team)
    {
        var faction = GetFaction(team);
        var starport = _buildings.FirstOrDefault(b => b.Team == team && b.IsAlive && b.Type == BuildingType.Starport);
        if (starport == null)
        {
            return Fail("Necesitas un Starport operativo.");
        }
        if (faction.StarportCart.Count == 0)
        {
            return Fail("El carrito CHOAM está vacío.");
        }
        if (faction.StarportCooldown > 0.0)
        {
            return Fail($"Entrega CHOAM en camino ({Math.Ceiling(faction.StarportCooldown)} s).");
        }

        int total = faction.StarportCart.Sum(GetStarportPrice);
        if (faction.Solaris < total)
        {
            return Fail($"Solaris insuficientes ({total} necesarios).");
        }

        faction.Solaris -= total;
        var payload = faction.StarportCart.ToList();
        faction.StarportCart.Clear();
        faction.StarportCooldown = 16.0;

        // Spawn delivery Carryall flying in from map edge
        var entryPos = new SimVec2(team == TeamId.Player ? 1.5 : Width - 1.5, Math.Clamp(starport.Center.Y, 2.0, Height - 2.0));
        var carryall = SpawnUnit(team, UnitType.Carryall, entryPos);
        carryall.IsStarportDelivery = true;
        carryall.DropTarget = starport.Center;
        carryall.DeliveryPayload.AddRange(payload);
        carryall.Altitude = 1.0;

        return Ok($"Pedido CHOAM ({total} Solaris) confirmado: Carryall en ruta.");
    }

    public CommandResult DeployMcv(int unitId, TeamId? expectedTeam = null)
    {
        var unit = GetUnit(unitId);
        if (unit == null || unit.Type != UnitType.Mcv)
        {
            return Fail("Selecciona un vehículo MCV.");
        }
        if (expectedTeam.HasValue && unit.Team != expectedTeam.Value)
        {
            return Fail("No controlas este MCV.");
        }

        int tx = Math.Clamp((int)Math.Floor(unit.Position.X) - 1, 0, Width - 3);
        int ty = Math.Clamp((int)Math.Floor(unit.Position.Y) - 1, 0, Height - 2);
        var eval = EvaluatePlacement(unit.Team, BuildingType.ConstructionYard, tx, ty);
        if (eval.Status == PlacementStatus.Invalid)
        {
            return Fail("Coloca el MCV sobre una zona libre de roca 3×2.");
        }

        unit.Hp = 0;
        var yard = SpawnBuildingInternal(unit.Team, BuildingType.ConstructionYard, tx, ty, eval.Status == PlacementStatus.ValidConcrete);
        RecalculatePowerAndSilos(unit.Team);
        UpdateFogOfWar();
        EmitEvent(GameEventKind.BuildingPlaced, yard.Center, unit.Team, "Centro de Construcción desplegado");
        return Ok("MCV desplegado en Centro de Construcción.");
    }

    public CommandResult TriggerSelfDestruct(int unitId)
    {
        var unit = GetUnit(unitId);
        if (unit == null || !HouseCatalog.UnitsByType[unit.Type].CanSelfDestruct)
        {
            return Fail("Solo el Devastator Harkonnen puede autodestruirse.");
        }
        DetonateDevastator(unit);
        return Ok("¡Devastator autodestruido!");
    }

    public CommandResult ToggleRepairBuilding(int buildingId, TeamId team)
    {
        var b = GetBuilding(buildingId);
        if (b == null || b.Team != team)
        {
            return Fail("Edificio no válido.");
        }
        if (b.Hp >= b.MaxHp)
        {
            b.IsRepairing = false;
            return Ok("El edificio ya está al 100 %.");
        }
        b.IsRepairing = !b.IsRepairing;
        return Ok(b.IsRepairing ? "Reparación activada." : "Reparación pausada.");
    }

    public CommandResult SellBuilding(int buildingId, TeamId team)
    {
        var b = GetBuilding(buildingId);
        if (b == null || b.Team != team)
        {
            return Fail("Edificio no válido.");
        }

        var def = HouseCatalog.BuildingsByType[b.Type];
        int refund = def.Cost > 0 ? def.Cost / 2 : 300;
        GetFaction(team).Solaris += refund;
        ClearBuildingFootprint(b);
        b.Hp = 0;
        if (b.Type != BuildingType.ConcreteSlab)
        {
            SpawnUnit(team, UnitType.LightInfantry, b.Center);
        }
        RecalculatePowerAndSilos(team);
        EmitEvent(GameEventKind.Explosion, b.Center, team, "Edificio vendido");
        return Ok($"Edificio vendido (+{refund} Solaris).");
    }

    public CommandResult LaunchPalaceSuperweapon(TeamId team, SimVec2 targetPos)
    {
        var faction = GetFaction(team);
        if (!GetOwnedBuildingTypes(team).Contains(BuildingType.Palace))
        {
            return Fail("Construye un Palacio primero.");
        }
        if (!faction.PalaceReady)
        {
            return Fail($"Palacio cargando ({(int)((faction.PalaceCharge / faction.PalaceChargeTime) * 100)} %).");
        }

        faction.PalaceCharge = 0.0;
        var palace = _buildings.First(b => b.Team == team && b.IsAlive && b.Type == BuildingType.Palace);
        var clamped = targetPos.Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
        var weapon = HouseCatalog.HousesById[faction.House].PalaceWeapon;

        switch (weapon)
        {
            case SuperweaponType.FremenSquad:
                for (int i = 0; i < 3; i++)
                {
                    double ang = i * (Math.PI * 2.0 / 3.0);
                    var p = (clamped + new SimVec2(Math.Cos(ang) * 0.9, Math.Sin(ang) * 0.9)).Clamp(1, Width - 1, 1, Height - 1);
                    var fremen = SpawnUnit(team, UnitType.Fremen, p);
                    fremen.RevealTimer = 0.0;
                }
                AddEffect("fremen_drop", clamped, clamped, 2.2, 1.2, faction.House);
                EmitEvent(GameEventKind.SuperweaponLaunched, clamped, team, "¡Escuadra Fremen desplegada!");
                return Ok("¡Escuadra Fremen infiltrada!");

            case SuperweaponType.DeathHandMissile:
                // Authentic random ballistic scatter around aimed point
                double scatterAngle = _rng.NextDouble() * Math.PI * 2.0;
                double scatterRadius = 1.0 + (_rng.NextDouble() * 3.8);
                var impacted = (clamped + new SimVec2(Math.Cos(scatterAngle) * scatterRadius, Math.Sin(scatterAngle) * scatterRadius))
                    .Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
                _projectiles.Add(new Projectile
                {
                    Id = _nextId++,
                    Type = ProjectileType.DeathHand,
                    Team = team,
                    House = faction.House,
                    StartPos = palace.Center,
                    Position = palace.Center,
                    TargetPos = impacted,
                    Speed = 10.5,
                    Damage = 420.0,
                    SplashRadius = 3.8,
                    MaxAge = 9.0
                });
                EmitEvent(GameEventKind.SuperweaponLaunched, clamped, team, "¡Misil Death Hand lanzado!");
                return Ok("¡Misil Death Hand en vuelo balístico!");

            case SuperweaponType.SaboteurDrop:
                var sabPos = (palace.Center + new SimVec2(0, palace.Height * 0.7)).Clamp(1, Width - 1, 1, Height - 1);
                var sab = SpawnUnit(team, UnitType.Saboteur, sabPos);
                var enemyBldg = FindNearestEnemyBuilding(team, clamped);
                if (enemyBldg != null)
                {
                    sab.Order = UnitOrder.Sabotage;
                    sab.TargetBuildingId = enemyBldg.Id;
                    sab.TargetPos = enemyBldg.Center;
                }
                else
                {
                    sab.Order = UnitOrder.Move;
                    sab.TargetPos = clamped;
                }
                AddEffect("stealth_ping", sab.Position, sab.Position, 1.8, 0.9, faction.House);
                EmitEvent(GameEventKind.SuperweaponLaunched, sab.Position, team, "¡Saboteador Ordos infiltrado!");
                return Ok("¡Saboteador desplegado!");

            default:
                return LaunchOrnithopterAirstrike(team, clamped);
        }
    }

    public CommandResult LaunchOrnithopterAirstrike(TeamId team, SimVec2 targetPos)
    {
        var faction = GetFaction(team);
        if (faction.House != HouseId.Atreides)
        {
            return Fail("Solo Atreides dispone del ataque aéreo Ornitóptero.");
        }
        if (!GetOwnedBuildingTypes(team).Contains(BuildingType.HighTechFactory))
        {
            return Fail("Requiere Fábrica de Alta Tecnología.");
        }
        if (!faction.AirstrikeReady)
        {
            return Fail("Ataque aéreo aún recargando.");
        }

        faction.AirstrikeCharge = 0.0;
        var clamped = targetPos.Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
        for (int i = -1; i <= 1; i++)
        {
            var entry = new SimVec2(team == TeamId.Player ? 1.0 : Width - 1.0, Math.Clamp(clamped.Y + (i * 1.4), 1.0, Height - 1.0));
            var thopter = SpawnUnit(team, UnitType.Ornithopter, entry);
            thopter.DropTarget = (clamped + new SimVec2(0, i * 0.9)).Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
            thopter.BombDropsLeft = 2;
            thopter.Altitude = 1.0;
            thopter.AircraftLifeTimer = 14.0;
        }
        EmitEvent(GameEventKind.SuperweaponLaunched, clamped, team, "¡Escuadrón de Ornitópteros en camino!");
        return Ok("¡Ataque aéreo Ornitóptero lanzado!");
    }

    public void SelectUnitsInRect(SimVec2 min, SimVec2 max, bool additive)
    {
        foreach (var u in _units)
        {
            if (u.Team != TeamId.Player || !u.IsAlive || u.IsCarried) continue;
            bool inside = u.Position.X >= min.X && u.Position.X <= max.X &&
                          u.Position.Y >= min.Y && u.Position.Y <= max.Y;
            if (inside) u.IsSelected = true;
            else if (!additive) u.IsSelected = false;
        }
    }

    public void ClearSelection()
    {
        foreach (var u in _units) u.IsSelected = false;
    }

    public static bool IsProductionBuilding(BuildingType type) =>
        type is BuildingType.Barracks or BuildingType.LightFactory or BuildingType.HeavyFactory or BuildingType.HighTechFactory;

    public CommandResult SetBuildingRallyPoint(int buildingId, SimVec2 worldPos)
    {
        var b = GetBuilding(buildingId);
        if (b == null || b.Team != TeamId.Player || !IsProductionBuilding(b.Type))
        {
            return Fail("Selecciona una estructura de producción aliada.");
        }

        var clamped = worldPos.Clamp(0.8, Width - 0.8, 0.8, Height - 0.8);
        b.RallyPoint = clamped;
        return Ok($"Punto de reunión fijado para {HouseCatalog.BuildingsByType[b.Type].ShortName}.");
    }

    public void AssignControlGroup(int slot, IEnumerable<int> unitIds)
    {
        if (slot < 1 || slot > 9) return;
        var validIds = unitIds
            .Distinct()
            .Where(id =>
            {
                var u = GetUnit(id);
                return u != null && u.Team == TeamId.Player && !u.IsCarried;
            })
            .ToList();
        _controlGroups[slot] = validIds;
    }

    public IReadOnlyList<Unit> SelectControlGroup(int slot)
    {
        if (slot < 1 || slot > 9) return Array.Empty<Unit>();
        if (!_controlGroups.TryGetValue(slot, out var ids) || ids.Count == 0)
        {
            return Array.Empty<Unit>();
        }

        ids.RemoveAll(id =>
        {
            var u = GetUnit(id);
            return u == null || u.Team != TeamId.Player || u.IsCarried;
        });

        ClearSelection();
        var selected = new List<Unit>(ids.Count);
        foreach (int id in ids)
        {
            var u = GetUnit(id);
            if (u != null)
            {
                u.IsSelected = true;
                selected.Add(u);
            }
        }
        return selected;
    }

    public IReadOnlyList<int> GetControlGroupIds(int slot)
    {
        if (slot < 1 || slot > 9 || !_controlGroups.TryGetValue(slot, out var ids))
        {
            return Array.Empty<int>();
        }
        ids.RemoveAll(id =>
        {
            var u = GetUnit(id);
            return u == null || u.Team != TeamId.Player || u.IsCarried;
        });
        return ids.ToList();
    }

    public Unit? PickUnitAt(SimVec2 worldPos, double radius = 0.72) =>
        _units
            .Where(u => u.IsAlive && !u.IsCarried && IsUnitVisibleToTeam(u, TeamId.Player))
            .OrderBy(u => u.Position.DistanceTo(worldPos))
            .FirstOrDefault(u => u.Position.DistanceTo(worldPos) <= radius);

    public Building? PickBuildingAt(SimVec2 worldPos) =>
        _buildings.FirstOrDefault(b => b.IsAlive &&
                                       worldPos.X >= b.TileX && worldPos.X <= b.TileX + b.Width &&
                                       worldPos.Y >= b.TileY && worldPos.Y <= b.TileY + b.Height);

    public void IssueMoveOrder(IEnumerable<int> unitIds, SimVec2 destination, bool attackMove = false)
    {
        var list = unitIds.Select(GetUnit).Where(u => u != null).Cast<Unit>().ToList();
        if (list.Count == 0) return;

        int cols = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(list.Count)));
        for (int i = 0; i < list.Count; i++)
        {
            var u = list[i];
            int row = i / cols;
            int col = i % cols;
            var offset = new SimVec2((col - ((cols - 1) * 0.5)) * 0.9, (row - (((list.Count - 1) / cols) * 0.5)) * 0.9);
            u.Order = attackMove ? UnitOrder.AttackMove : UnitOrder.Move;
            u.TargetPos = (destination + offset).Clamp(0.6, Width - 0.6, 0.6, Height - 0.6);
            u.TargetUnitId = 0;
            u.TargetBuildingId = 0;
            u.ClearPath();
            if (u.Type == UnitType.Harvester)
            {
                u.HarvesterState = HarvesterState.Idle;
            }
        }
    }

    public void IssueStopOrder(IEnumerable<int> unitIds)
    {
        foreach (int id in unitIds)
        {
            var u = GetUnit(id);
            if (u == null) continue;
            u.Order = UnitOrder.Idle;
            u.TargetUnitId = 0;
            u.TargetBuildingId = 0;
            u.ClearPath();
        }
    }

    public void IssueAttackUnitOrder(int unitId, int targetUnitId)
    {
        var u = GetUnit(unitId);
        if (u == null) return;
        u.Order = UnitOrder.AttackTarget;
        u.TargetUnitId = targetUnitId;
        u.TargetBuildingId = 0;
        u.ClearPath();
    }

    public void IssueAttackBuildingOrder(int unitId, int targetBuildingId)
    {
        var u = GetUnit(unitId);
        if (u == null) return;
        u.Order = UnitOrder.AttackTarget;
        u.TargetBuildingId = targetBuildingId;
        u.TargetUnitId = 0;
        u.ClearPath();
    }

    public void IssueSmartRightClick(SimVec2 worldPos)
    {
        var selected = GetSelectedPlayerUnits();
        if (selected.Count == 0) return;

        var enemyUnit = PickUnitAt(worldPos, 0.78);
        if (enemyUnit != null && enemyUnit.Team != TeamId.Player)
        {
            foreach (var u in selected)
            {
                if (HouseCatalog.UnitsByType[u.Type].AttackDamage > 0)
                    IssueAttackUnitOrder(u.Id, enemyUnit.Id);
            }
            return;
        }

        var bldg = PickBuildingAt(worldPos);
        if (bldg != null)
        {
            if (bldg.Team != TeamId.Player)
            {
                foreach (var u in selected)
                {
                    var def = HouseCatalog.UnitsByType[u.Type];
                    if (def.CanCapture)
                    {
                        u.Order = UnitOrder.Capture;
                        u.TargetBuildingId = bldg.Id;
                        u.TargetPos = bldg.Center;
                        u.ClearPath();
                    }
                    else if (def.CanSabotage)
                    {
                        u.Order = UnitOrder.Sabotage;
                        u.TargetBuildingId = bldg.Id;
                        u.TargetPos = bldg.Center;
                        u.ClearPath();
                    }
                    else if (def.AttackDamage > 0)
                    {
                        IssueAttackBuildingOrder(u.Id, bldg.Id);
                    }
                }
                return;
            }
            else if (bldg.Type == BuildingType.Refinery)
            {
                foreach (var u in selected.Where(u => u.Type == UnitType.Harvester))
                {
                    u.AssignedRefineryId = bldg.Id;
                    u.HarvesterState = HarvesterState.ReturningToRefinery;
                    u.Order = UnitOrder.ReturnSpice;
                    u.TargetPos = bldg.Center;
                    u.ClearPath();
                }
                return;
            }
        }

        int tx = Math.Clamp((int)worldPos.X, 0, Width - 1);
        int ty = Math.Clamp((int)worldPos.Y, 0, Height - 1);
        if (Tiles[tx, ty].SpiceAmount > 0 && selected.Any(u => u.Type == UnitType.Harvester))
        {
            foreach (var h in selected.Where(u => u.Type == UnitType.Harvester))
            {
                h.Order = UnitOrder.Harvest;
                h.HarvesterState = HarvesterState.SeekingSpice;
                h.TargetPos = new SimVec2(tx + 0.5, ty + 0.5);
                h.LastSpicePos = h.TargetPos;
                h.ClearPath();
            }
        }

        IssueMoveOrder(selected.Where(u => u.Type != UnitType.Harvester || Tiles[tx, ty].SpiceAmount == 0).Select(u => u.Id), worldPos);
    }

    // ------------------------------------------------------------------
    // Internal simulation updates
    // ------------------------------------------------------------------

    private void UpdateFactionTimers(TeamId team, double dt)
    {
        var f = GetFaction(team);
        var owned = GetOwnedBuildingTypes(team);
        double rate = f.HasLowPower ? 0.5 : 1.0;

        if (f.StarportCooldown > 0.0) f.StarportCooldown = Math.Max(0.0, f.StarportCooldown - dt);
        if (f.LowPowerNoticeCooldown > 0.0) f.LowPowerNoticeCooldown = Math.Max(0.0, f.LowPowerNoticeCooldown - dt);

        if (owned.Contains(BuildingType.Palace))
        {
            bool wasReady = f.PalaceReady;
            f.PalaceCharge = Math.Min(f.PalaceChargeTime, f.PalaceCharge + (dt * rate));
            if (!wasReady && f.PalaceReady)
            {
                EmitEvent(GameEventKind.SuperweaponReady, SimVec2.Zero, team, "Superarma de Palacio lista");
            }
        }

        if (f.House == HouseId.Atreides && owned.Contains(BuildingType.HighTechFactory))
        {
            bool wasReady = f.AirstrikeReady;
            f.AirstrikeCharge = Math.Min(f.AirstrikeChargeTime, f.AirstrikeCharge + (dt * rate));
            if (!wasReady && f.AirstrikeReady)
            {
                EmitEvent(GameEventKind.SuperweaponReady, SimVec2.Zero, team, "Ornitópteros listos");
            }
        }
    }

    private static double GetPowerSpeedFactor(FactionState f)
    {
        if (!f.HasLowPower) return 1.0;
        if (f.PowerConsumed > 0 && f.PowerProduced < f.PowerConsumed * 0.5) return 0.33;
        return 0.5;
    }

    private void UpdateProduction(TeamId team, double dt)
    {
        var f = GetFaction(team);
        double powerFactor = GetPowerSpeedFactor(f);

        if (f.ActiveBuilding != null)
        {
            f.ActiveBuilding.Progress += dt * powerFactor;
            if (f.ActiveBuilding.Progress >= f.ActiveBuilding.TotalTime)
            {
                f.ReadyBuilding = f.ActiveBuilding.BuildingType;
                f.ActiveBuilding = null;
                EmitEvent(GameEventKind.SuperweaponReady, SimVec2.Zero, team, $"Edificio listo: {HouseCatalog.BuildingsByType[f.ReadyBuilding.Value].Name}");
            }
        }

        UpdateUnitQueue(f, f.InfantryQueue, BuildingType.Barracks, dt * powerFactor);
        UpdateUnitQueue(f, f.LightQueue, BuildingType.LightFactory, dt * powerFactor);
        UpdateUnitQueue(f, f.HeavyQueue, BuildingType.HeavyFactory, dt * powerFactor);
        UpdateUnitQueue(f, f.HighTechQueue, BuildingType.HighTechFactory, dt * powerFactor);
    }

    private void UpdateUnitQueue(FactionState faction, List<ProductionItem> queue, BuildingType producerType, double dt)
    {
        if (queue.Count == 0) return;

        int producerCount = _buildings.Count(b => b.Team == faction.Team && b.IsAlive && b.Type == producerType);
        if (producerCount == 0) return;

        var producer = _buildings.First(b => b.Team == faction.Team && b.IsAlive && b.Type == producerType);
        // Aceleración clásica de Dune 2000 por múltiples fábricas (2 -> 1.5x, 3+ -> 2.0x)
        double multiFactoryFactor = producerCount >= 3 ? 2.0 : (producerCount == 2 ? 1.5 : 1.0);

        var item = queue[0];
        item.Progress += dt * multiFactoryFactor;
        if (item.Progress >= item.TotalTime)
        {
            queue.RemoveAt(0);
            var spawnPos = FindFreeSpawnNearBuilding(producer);
            var unit = SpawnUnit(faction.Team, item.UnitType, spawnPos);
            faction.UnitsTrained++;
            if (producer.RallyPoint.HasValue)
            {
                IssueMoveOrder(new[] { unit.Id }, producer.RallyPoint.Value);
            }
            else if (item.UnitType == UnitType.Harvester)
            {
                unit.HarvesterState = HarvesterState.SeekingSpice;
            }
            EmitEvent(GameEventKind.UnitTrained, unit.Position, faction.Team, HouseCatalog.UnitsByType[item.UnitType].ShortName);
        }
    }

    private void UpdateBuildings(double dt)
    {
        foreach (var b in _buildings)
        {
            if (!b.IsAlive) continue;
            if (b.FlashTimer > 0.0) b.FlashTimer = Math.Max(0.0, b.FlashTimer - dt);

            var faction = GetFaction(b.Team);
            var def = HouseCatalog.BuildingsByType[b.Type];

            // Repair logic
            if (b.IsRepairing && b.Hp < b.MaxHp && faction.Solaris > 1.0)
            {
                double heal = Math.Min(b.MaxHp - b.Hp, 38.0 * dt);
                double repairCost = heal * 0.25;
                if (faction.Solaris >= repairCost)
                {
                    faction.Solaris -= repairCost;
                    b.Hp = Math.Min(b.MaxHp, b.Hp + heal);
                    if (b.Hp >= b.MaxHp)
                    {
                        b.IsRepairing = false;
                        // Fully repaired building on rock gets stabilized concrete status only if slabs were placed underneath
                        b.OnFullConcrete = CheckFootprintConcrete(b.TileX, b.TileY, b.Width, b.Height);
                    }
                }
            }
            else if (!b.OnFullConcrete && b.Type != BuildingType.ConcreteSlab)
            {
                // Authentic Dune 2000 Arrakis erosion on bare rock buildings
                if (CheckFootprintConcrete(b.TileX, b.TileY, b.Width, b.Height))
                {
                    b.OnFullConcrete = true;
                }
                else
                {
                    b.Hp = Math.Max(b.MaxHp * 0.25, b.Hp - (ErosionRatePerSecond * dt));
                }
            }

            // Repair Pad heals nearby friendly vehicles
            if (b.Type == BuildingType.RepairPad)
            {
                foreach (var v in _units.Where(u => u.Team == b.Team && u.IsAlive && !u.IsCarried &&
                                                    HouseCatalog.UnitsByType[u.Type].Category == UnitCategory.Vehicle &&
                                                    u.Hp < u.MaxHp &&
                                                    u.Position.DistanceTo(b.Center) <= 2.6))
                {
                    double heal = Math.Min(v.MaxHp - v.Hp, 32.0 * dt);
                    double cost = heal * 0.2;
                    if (faction.Solaris >= cost)
                    {
                        faction.Solaris -= cost;
                        v.Hp += heal;
                    }
                }
            }

            // Turrets fire automatically
            if (def.IsTurret)
            {
                double rateFactor = faction.HasLowPower ? 0.5 : 1.0;
                b.AttackTimer -= dt * rateFactor;
                if (b.AttackTimer <= 0.0)
                {
                    var target = FindNearestEnemyUnit(b.Team, b.Center, def.AttackRange, allowAir: b.Type == BuildingType.RocketTurret);
                    if (target != null)
                    {
                        b.FacingAngle = Math.Atan2(target.Position.Y - b.Center.Y, target.Position.X - b.Center.X);
                        FireProjectile(b.Team, b.House, 0, b.Center, target.Position, def.Projectile, def.AttackDamage, 0.35, target.Id, 0);
                        b.AttackTimer = def.AttackCooldown;
                    }
                }
            }
        }
    }

    private void UpdateUnits(double dt)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            var u = _units[i];
            if (!u.IsAlive) continue;

            if (u.FlashTimer > 0.0) u.FlashTimer = Math.Max(0.0, u.FlashTimer - dt);
            if (u.RevealTimer > 0.0) u.RevealTimer = Math.Max(0.0, u.RevealTimer - dt);
            if (u.AttackTimer > 0.0) u.AttackTimer = Math.Max(0.0, u.AttackTimer - dt);

            // Deviation timer reversion
            if (u.ConversionTimer > 0.0)
            {
                u.ConversionTimer -= dt;
                if (u.ConversionTimer <= 0.0)
                {
                    u.ConversionTimer = 0.0;
                    u.Team = u.OriginalTeam;
                    u.House = GetFaction(u.OriginalTeam).House;
                    u.Order = UnitOrder.Idle;
                    u.TargetUnitId = 0;
                    u.TargetBuildingId = 0;
                    u.IsSelected = false;
                }
            }

            if (u.IsCarried) continue;

            if (u.Type == UnitType.Carryall)
            {
                UpdateCarryall(u, dt);
                continue;
            }

            if (u.Type == UnitType.Ornithopter)
            {
                UpdateOrnithopter(u, dt);
                continue;
            }

            if (u.Type == UnitType.Harvester)
            {
                UpdateHarvester(u, dt);
                continue;
            }

            UpdateCombatOrUtilityUnit(u, dt);
        }

        ApplyUnitSeparation(dt);
    }

    private void UpdateHarvester(Unit h, double dt)
    {
        var def = HouseCatalog.UnitsByType[h.Type];

        // Check if Carryall rescue should trigger when worm approaches on sand
        if (h.HarvesterState is HarvesterState.Harvesting or HarvesterState.SeekingSpice &&
            IsWormActiveNear(h.Position, 6.2) &&
            IsSandTerrain(h.Position))
        {
            TryDispatchCarryallRescue(h);
        }

        var refinery = GetBuilding(h.AssignedRefineryId);
        if (refinery == null || refinery.Team != h.Team || refinery.Type != BuildingType.Refinery)
        {
            refinery = _buildings
                .Where(b => b.Team == h.Team && b.IsAlive && b.Type == BuildingType.Refinery)
                .OrderBy(b => b.Center.DistanceTo(h.Position))
                .FirstOrDefault();
            h.AssignedRefineryId = refinery?.Id ?? 0;
        }

        if (h.Order == UnitOrder.Move)
        {
            MoveUnitToward(h, h.TargetPos, def.Speed, dt);
            if (h.Position.DistanceTo(h.TargetPos) < 0.55)
            {
                h.Order = UnitOrder.Idle;
                h.HarvesterState = HarvesterState.SeekingSpice;
            }
            return;
        }

        switch (h.HarvesterState)
        {
            case HarvesterState.Idle:
            case HarvesterState.SeekingSpice:
                {
                    var spiceTile = FindNearestSpiceTile(h.LastSpicePos.Length > 0.5 ? h.LastSpicePos : h.Position);
                    if (!spiceTile.HasValue)
                    {
                        if (h.Cargo > 1.0 && refinery != null)
                        {
                            h.HarvesterState = HarvesterState.ReturningToRefinery;
                        }
                        return;
                    }

                    h.TargetPos = spiceTile.Value;
                    h.LastSpicePos = spiceTile.Value;
                    if (h.Position.DistanceTo(spiceTile.Value) > 0.6)
                    {
                        MoveUnitToward(h, spiceTile.Value, def.Speed, dt);
                    }
                    else
                    {
                        h.HarvesterState = HarvesterState.Harvesting;
                    }
                    break;
                }

            case HarvesterState.Harvesting:
                {
                    int tx = Math.Clamp((int)h.Position.X, 0, Width - 1);
                    int ty = Math.Clamp((int)h.Position.Y, 0, Height - 1);
                    var cell = Tiles[tx, ty];
                    if (cell.SpiceAmount <= 0)
                    {
                        var nextSpice = FindNearestSpiceTile(h.Position);
                        bool noNearbySpice = !nextSpice.HasValue || nextSpice.Value.DistanceTo(h.Position) > 6.0;
                        if (h.Cargo >= def.MaxCargo * 0.75 || (noNearbySpice && h.Cargo >= def.MaxCargo * 0.35))
                        {
                            h.HarvesterState = HarvesterState.ReturningToRefinery;
                        }
                        else
                        {
                            h.HarvesterState = HarvesterState.SeekingSpice;
                        }
                        return;
                    }

                    double taken = Math.Min(Math.Min(HarvesterHarvestRate * dt, cell.SpiceAmount), def.MaxCargo - h.Cargo);
                    int cargoFloorBefore = (int)Math.Floor(h.Cargo);
                    h.Cargo += taken;
                    int removed = (int)Math.Floor(h.Cargo) - cargoFloorBefore;
                    if (taken >= cell.SpiceAmount - 1e-6)
                    {
                        cell.SpiceAmount = 0;
                    }
                    else
                    {
                        cell.SpiceAmount -= removed;
                    }
                    if (cell.SpiceAmount <= 0)
                    {
                        cell.SpiceAmount = 0;
                        cell.Terrain = TerrainType.Sand;
                    }
                    else if (cell.SpiceAmount <= 90 && cell.Terrain == TerrainType.SpiceRich)
                    {
                        cell.Terrain = TerrainType.SpiceLight;
                    }

                    if (h.Cargo >= def.MaxCargo - 0.5)
                    {
                        h.HarvesterState = HarvesterState.ReturningToRefinery;
                    }
                    break;
                }

            case HarvesterState.ReturningToRefinery:
                {
                    if (refinery == null)
                    {
                        h.HarvesterState = HarvesterState.Idle;
                        return;
                    }

                    var dockPos = new SimVec2(refinery.Center.X, refinery.TileY + refinery.Height + 0.55);
                    if (h.Position.DistanceTo(dockPos) > 0.75)
                    {
                        MoveUnitToward(h, dockPos, def.Speed, dt);
                    }
                    else
                    {
                        h.HarvesterState = HarvesterState.Unloading;
                    }
                    break;
                }

            case HarvesterState.Unloading:
                {
                    if (refinery == null)
                    {
                        h.HarvesterState = HarvesterState.SeekingSpice;
                        return;
                    }

                    double amount = Math.Min(h.Cargo, HarvesterUnloadRate * dt);
                    h.Cargo -= amount;
                    AddHarvestedSolaris(h.Team, amount);

                    if (h.Cargo <= 0.5)
                    {
                        h.Cargo = 0;
                        EmitEvent(GameEventKind.HarvesterUnloaded, refinery.Center, h.Team, "Especia descargada");
                        h.HarvesterState = HarvesterState.SeekingSpice;
                    }
                    break;
                }
        }
    }

    private void UpdateCarryall(Unit c, double dt)
    {
        var def = HouseCatalog.UnitsByType[c.Type];
        c.Altitude = 1.0;

        if (c.IsStarportDelivery)
        {
            MoveUnitDirect(c, c.DropTarget, def.Speed, dt);
            if (c.Position.DistanceTo(c.DropTarget) < 0.7)
            {
                var starport = _buildings.FirstOrDefault(b => b.Team == c.Team && b.IsAlive && b.Type == BuildingType.Starport);
                foreach (var ut in c.DeliveryPayload)
                {
                    var pos = starport != null ? FindFreeSpawnNearBuilding(starport) : c.DropTarget;
                    SpawnUnit(c.Team, ut, pos);
                }
                c.DeliveryPayload.Clear();
                EmitEvent(GameEventKind.StarportDelivered, c.DropTarget, c.Team, "Refuerzos CHOAM entregados");
                c.Hp = 0;
            }
            return;
        }

        if (c.IsRescuing)
        {
            var harv = GetUnit(c.CarryingUnitId);
            if (harv == null)
            {
                c.IsRescuing = false;
                return;
            }

            if (!harv.IsCarried)
            {
                MoveUnitDirect(c, harv.Position, def.Speed, dt);
                if (c.Position.DistanceTo(harv.Position) < 0.65)
                {
                    harv.IsCarried = true;
                    harv.HarvesterState = HarvesterState.RescuedByCarryall;
                    var refB = _buildings
                        .Where(b => b.Team == c.Team && b.IsAlive && b.Type == BuildingType.Refinery)
                        .OrderBy(b => b.Center.DistanceTo(c.Position))
                        .FirstOrDefault();
                    c.DropTarget = refB != null ? new SimVec2(refB.Center.X, refB.TileY + refB.Height + 0.6) : c.Position;
                }
            }
            else
            {
                harv.Position = c.Position;
                MoveUnitDirect(c, c.DropTarget, def.Speed, dt);
                if (c.Position.DistanceTo(c.DropTarget) < 0.7)
                {
                    harv.IsCarried = false;
                    harv.Position = c.DropTarget;
                    harv.HarvesterState = harv.Cargo > 40 ? HarvesterState.ReturningToRefinery : HarvesterState.SeekingSpice;
                    c.CarryingUnitId = 0;
                    c.IsRescuing = false;
                    if (c.AircraftLifeTimer > 0.0) c.Hp = 0;
                }
            }
        }
        else if (c.AircraftLifeTimer > 0.0)
        {
            c.AircraftLifeTimer -= dt;
            if (c.AircraftLifeTimer <= 0.0) c.Hp = 0;
        }
    }

    private void UpdateOrnithopter(Unit t, double dt)
    {
        var def = HouseCatalog.UnitsByType[t.Type];
        t.AircraftLifeTimer -= dt;
        t.BombDropTimer -= dt;

        var exitPos = new SimVec2(t.Team == TeamId.Player ? Width - 1.0 : 1.0, t.DropTarget.Y);
        var destination = t.BombDropsLeft > 0 ? t.DropTarget : exitPos;
        MoveUnitDirect(t, destination, def.Speed, dt);

        if (t.BombDropsLeft > 0 && t.Position.DistanceTo(t.DropTarget) < 2.2 && t.BombDropTimer <= 0.0)
        {
            t.BombDropsLeft--;
            t.BombDropTimer = 0.55;
            var impact = t.DropTarget + new SimVec2((_rng.NextDouble() - 0.5) * 1.8, (_rng.NextDouble() - 0.5) * 1.8);
            ApplySplashDamage(impact, def.SplashRadius, def.AttackDamage, t.Team, friendlyFire: false);
            AddEffect("explosion", impact, impact, 1.8, 0.55, t.House);
            EmitEvent(GameEventKind.Explosion, impact, t.Team, "Bombardeo Ornitóptero");
        }

        if (t.AircraftLifeTimer <= 0.0 || (t.BombDropsLeft <= 0 && t.Position.DistanceTo(exitPos) < 1.2))
        {
            t.Hp = 0;
        }
    }

    private void UpdateCombatOrUtilityUnit(Unit u, double dt)
    {
        var def = HouseCatalog.UnitsByType[u.Type];

        // Capture order (Engineer)
        if (u.Order == UnitOrder.Capture && def.CanCapture)
        {
            var b = GetBuilding(u.TargetBuildingId);
            if (b == null || b.Team == u.Team)
            {
                u.Order = UnitOrder.Idle;
                return;
            }
            if (u.Position.DistanceTo(b.Center) <= Math.Max(b.Width, b.Height) * 0.65 + 0.6)
            {
                CaptureBuilding(u, b);
                return;
            }
            MoveUnitToward(u, b.Center, def.Speed, dt);
            return;
        }

        // Sabotage order (Ordos Saboteur)
        if (u.Order == UnitOrder.Sabotage && def.CanSabotage)
        {
            var b = GetBuilding(u.TargetBuildingId);
            if (b == null || b.Team == u.Team)
            {
                u.Order = UnitOrder.Idle;
                return;
            }
            if (u.Position.DistanceTo(b.Center) <= Math.Max(b.Width, b.Height) * 0.65 + 0.6)
            {
                SabotageBuilding(u, b);
                return;
            }
            MoveUnitToward(u, b.Center, def.Speed, dt);
            return;
        }

        // Move order
        if (u.Order == UnitOrder.Move)
        {
            MoveUnitToward(u, u.TargetPos, def.Speed, dt);
            if (u.Position.DistanceTo(u.TargetPos) < 0.45)
            {
                u.Order = UnitOrder.Idle;
            }
            return;
        }

        // Explicit target attack
        if (u.Order == UnitOrder.AttackTarget && def.AttackDamage > 0)
        {
            if (u.TargetUnitId != 0)
            {
                var target = GetUnit(u.TargetUnitId);
                if (target == null || target.Team == u.Team)
                {
                    u.Order = UnitOrder.Idle;
                    u.TargetUnitId = 0;
                    return;
                }
                double dist = u.Position.DistanceTo(target.Position);
                if (dist <= def.AttackRange)
                {
                    TryFireUnitWeapon(u, def, target.Position, target.Id, 0);
                }
                else
                {
                    MoveUnitToward(u, target.Position, def.Speed, dt);
                }
                return;
            }
            if (u.TargetBuildingId != 0)
            {
                var tb = GetBuilding(u.TargetBuildingId);
                if (tb == null || tb.Team == u.Team)
                {
                    u.Order = UnitOrder.Idle;
                    u.TargetBuildingId = 0;
                    return;
                }
                double dist = u.Position.DistanceTo(tb.Center) - (Math.Max(tb.Width, tb.Height) * 0.35);
                if (dist <= def.AttackRange)
                {
                    TryFireUnitWeapon(u, def, tb.Center, 0, tb.Id);
                }
                else
                {
                    MoveUnitToward(u, tb.Center, def.Speed, dt);
                }
                return;
            }
        }

        // Idle / AttackMove: auto-acquire nearest visible enemy
        if (def.AttackDamage > 0)
        {
            var autoTarget = FindNearestEnemyUnit(u.Team, u.Position, def.AttackRange + (u.Order == UnitOrder.AttackMove ? 1.5 : 0.6), allowAir: def.Projectile == ProjectileType.Rocket);
            if (autoTarget != null && u.Position.DistanceTo(autoTarget.Position) <= def.AttackRange)
            {
                TryFireUnitWeapon(u, def, autoTarget.Position, autoTarget.Id, 0);
                return;
            }

            var autoBldg = FindNearestEnemyBuilding(u.Team, u.Position, def.AttackRange + 0.4);
            if (autoBldg != null)
            {
                TryFireUnitWeapon(u, def, autoBldg.Center, 0, autoBldg.Id);
                return;
            }
        }

        if (u.Order == UnitOrder.AttackMove)
        {
            MoveUnitToward(u, u.TargetPos, def.Speed, dt);
            if (u.Position.DistanceTo(u.TargetPos) < 0.6)
            {
                u.Order = UnitOrder.Idle;
            }
        }
    }

    private void TryFireUnitWeapon(Unit u, UnitDef def, SimVec2 targetPos, int targetUnitId, int targetBuildingId)
    {
        u.TurretAngle = Math.Atan2(targetPos.Y - u.Position.Y, targetPos.X - u.Position.X);
        if (u.AttackTimer > 0.0) return;

        u.AttackTimer = def.AttackCooldown;
        if (def.IsStealth)
        {
            u.RevealTimer = 2.0;
        }

        if (def.Projectile == ProjectileType.SonicBeam)
        {
            FireSonicBeam(u, def, targetPos);
            return;
        }

        FireProjectile(u.Team, u.House, u.Id, u.Position, targetPos, def.Projectile, def.AttackDamage, def.SplashRadius, targetUnitId, targetBuildingId);
    }

    private void FireSonicBeam(Unit shooter, UnitDef def, SimVec2 targetPos)
    {
        var dir = (targetPos - shooter.Position).Normalized();
        if (dir.LengthSquared <= 1e-6) dir = new SimVec2(1, 0);

        var end = (shooter.Position + (dir * def.AttackRange)).Clamp(0.2, Width - 0.2, 0.2, Height - 0.2);
        AddEffect("sonic_beam", shooter.Position, end, 0.65, 0.42, shooter.House);
        EmitEvent(GameEventKind.SonicBeam, shooter.Position, shooter.Team, "Haz sónico");

        // Pierces EVERY unit along the line — REAL FRIENDLY FIRE!
        foreach (var unit in _units)
        {
            if (!unit.IsAlive || unit.IsCarried || unit.Id == shooter.Id) continue;
            if (HouseCatalog.UnitsByType[unit.Type].IsAircraft) continue;
            double dist = DistancePointToSegment(unit.Position, shooter.Position, end);
            if (dist <= 0.68)
            {
                ApplyDamageToUnit(unit, def.AttackDamage);
            }
        }

        // Also damages buildings intersected by beam
        foreach (var b in _buildings)
        {
            if (!b.IsAlive || b.Type == BuildingType.ConcreteSlab) continue;
            double dist = DistancePointToSegment(b.Center, shooter.Position, end);
            if (dist <= Math.Max(b.Width, b.Height) * 0.45)
            {
                ApplyDamageToBuilding(b, def.AttackDamage * 0.75);
            }
        }
    }

    private void FireProjectile(
        TeamId team,
        HouseId house,
        int sourceUnitId,
        SimVec2 start,
        SimVec2 target,
        ProjectileType type,
        double damage,
        double splash,
        int targetUnitId,
        int targetBuildingId)
    {
        double speed = type switch
        {
            ProjectileType.Bullet => 18.0,
            ProjectileType.CannonShell => 13.5,
            ProjectileType.Rocket => 11.0,
            ProjectileType.Plasma => 12.5,
            ProjectileType.DeviatorGas => 10.5,
            ProjectileType.DeathHand => 10.0,
            _ => 14.0
        };

        _projectiles.Add(new Projectile
        {
            Id = _nextId++,
            Type = type,
            Team = team,
            House = house,
            SourceUnitId = sourceUnitId,
            StartPos = start,
            Position = start,
            TargetPos = target,
            Speed = speed,
            Damage = damage,
            SplashRadius = splash,
            MaxAge = 4.5,
            TargetUnitId = targetUnitId,
            TargetBuildingId = targetBuildingId
        });

        EmitEvent(GameEventKind.WeaponFire, start, team);
    }

    private void UpdateProjectiles(double dt)
    {
        for (int i = 0; i < _projectiles.Count; i++)
        {
            var p = _projectiles[i];
            if (p.Done) continue;
            p.Age += dt;

            var delta = p.TargetPos - p.Position;
            double dist = delta.Length;
            double step = p.Speed * dt;

            if (dist <= step || p.Age >= p.MaxAge)
            {
                p.Position = p.TargetPos;
                p.Done = true;
                ResolveProjectileImpact(p);
            }
            else
            {
                p.Position += delta.Normalized() * step;
            }
        }

        _projectiles.RemoveAll(p => p.Done);
    }

    private void ResolveProjectileImpact(Projectile p)
    {
        if (p.Type == ProjectileType.DeathHand)
        {
            ApplySplashDamage(p.TargetPos, p.SplashRadius, p.Damage, p.Team, friendlyFire: true);
            AddEffect("death_hand", p.TargetPos, p.TargetPos, p.SplashRadius * 1.15, 1.35, p.House);
            EmitEvent(GameEventKind.BigExplosion, p.TargetPos, p.Team, "¡Impacto de Death Hand!", 2.0);
            return;
        }

        if (p.Type == ProjectileType.DeviatorGas)
        {
            AddEffect("deviator_gas", p.TargetPos, p.TargetPos, 1.4, 1.2, p.House);
            var hit = GetUnit(p.TargetUnitId) ??
                      _units.Where(u => u.IsAlive && u.Team != p.Team && !u.IsCarried &&
                                        HouseCatalog.UnitsByType[u.Type].Category == UnitCategory.Vehicle)
                          .OrderBy(u => u.Position.DistanceTo(p.TargetPos))
                          .FirstOrDefault(u => u.Position.DistanceTo(p.TargetPos) <= 1.3);

            if (hit != null && hit.Team != p.Team && HouseCatalog.UnitsByType[hit.Type].Category == UnitCategory.Vehicle)
            {
                hit.Team = p.Team;
                hit.House = p.House;
                hit.ConversionTimer = DeviationDurationSeconds;
                hit.Order = UnitOrder.Idle;
                hit.TargetUnitId = 0;
                hit.TargetBuildingId = 0;
                hit.IsSelected = false;
                EmitEvent(GameEventKind.UnitConverted, hit.Position, p.Team, "¡Vehículo convertido por gas Deviator!");
            }
            else if (hit != null)
            {
                ApplyDamageToUnit(hit, p.Damage);
            }
            return;
        }

        if (p.SplashRadius > 0.4)
        {
            ApplySplashDamage(p.TargetPos, p.SplashRadius, p.Damage, p.Team, friendlyFire: false);
            AddEffect("explosion", p.TargetPos, p.TargetPos, Math.Max(0.7, p.SplashRadius), 0.45, p.House);
            EmitEvent(GameEventKind.Explosion, p.TargetPos, p.Team);
        }
        else
        {
            var hitUnit = GetUnit(p.TargetUnitId);
            if (hitUnit != null && hitUnit.Position.DistanceTo(p.TargetPos) <= 1.1)
            {
                ApplyDamageToUnit(hitUnit, p.Damage);
            }
            else
            {
                var hitBldg = GetBuilding(p.TargetBuildingId);
                if (hitBldg != null)
                {
                    ApplyDamageToBuilding(hitBldg, p.Damage);
                }
                else
                {
                    ApplySplashDamage(p.TargetPos, 0.75, p.Damage, p.Team, friendlyFire: false);
                }
            }

            if (p.Type is ProjectileType.CannonShell or ProjectileType.Rocket or ProjectileType.Plasma)
            {
                AddEffect("explosion", p.TargetPos, p.TargetPos, 0.7, 0.35, p.House);
            }
        }
    }

    private void ApplySplashDamage(SimVec2 center, double radius, double damage, TeamId sourceTeam, bool friendlyFire)
    {
        foreach (var u in _units)
        {
            if (!u.IsAlive || u.IsCarried) continue;
            if (!friendlyFire && u.Team == sourceTeam) continue;
            double d = u.Position.DistanceTo(center);
            if (d <= radius)
            {
                double falloff = 1.0 - (0.55 * (d / Math.Max(0.1, radius)));
                ApplyDamageToUnit(u, damage * falloff);
            }
        }

        foreach (var b in _buildings)
        {
            if (!b.IsAlive || b.Type == BuildingType.ConcreteSlab) continue;
            if (!friendlyFire && b.Team == sourceTeam) continue;
            double d = b.Center.DistanceTo(center) - (Math.Max(b.Width, b.Height) * 0.35);
            if (d <= radius)
            {
                double falloff = Math.Clamp(1.0 - (0.45 * (Math.Max(0, d) / Math.Max(0.1, radius))), 0.3, 1.0);
                ApplyDamageToBuilding(b, damage * falloff);
            }
        }
    }

    private void ApplyDamageToUnit(Unit unit, double amount)
    {
        if (!unit.IsAlive || amount <= 0) return;
        unit.Hp -= amount;
        unit.FlashTimer = 0.16;

        // Devastator automatic critical self-destruct at <= 15% HP
        if (unit.Type == UnitType.Devastator && !unit.HasSelfDestructed && unit.Hp > 0 && unit.Hp <= unit.MaxHp * 0.15)
        {
            DetonateDevastator(unit);
            return;
        }

        if (unit.Hp <= 0)
        {
            unit.Hp = 0;
            GetFaction(unit.OriginalTeam).UnitsLost++;
            AddEffect("explosion", unit.Position, unit.Position, 0.9, 0.5, unit.House);
            EmitEvent(GameEventKind.Explosion, unit.Position, unit.Team);
        }
    }

    private void DetonateDevastator(Unit unit)
    {
        if (unit.HasSelfDestructed) return;
        unit.HasSelfDestructed = true;
        unit.Hp = 0;
        GetFaction(unit.OriginalTeam).UnitsLost++;
        ApplySplashDamage(unit.Position, 3.2, 260.0, unit.Team, friendlyFire: true);
        AddEffect("death_hand", unit.Position, unit.Position, 3.2, 0.9, unit.House);
        EmitEvent(GameEventKind.BigExplosion, unit.Position, unit.Team, "¡Autodestrucción de Devastator!", 1.5);
    }

    private void ApplyDamageToBuilding(Building b, double amount)
    {
        if (!b.IsAlive || amount <= 0) return;
        b.Hp -= amount;
        b.FlashTimer = 0.14;
        if (b.Hp <= 0)
        {
            b.Hp = 0;
            ClearBuildingFootprint(b);
            GetFaction(b.Team).BuildingsLost++;
            AddEffect("big_explosion", b.Center, b.Center, Math.Max(b.Width, b.Height) * 0.9, 0.85, b.House);
            EmitEvent(GameEventKind.BuildingDestroyed, b.Center, b.Team, HouseCatalog.BuildingsByType[b.Type].Name);
        }
    }

    private void CaptureBuilding(Unit engineer, Building building)
    {
        var oldTeam = building.Team;
        building.Team = engineer.Team;
        building.House = engineer.House;
        building.Hp = Math.Max(building.Hp, building.MaxHp * 0.55);
        building.IsRepairing = false;
        engineer.Hp = 0;

        RecalculatePowerAndSilos(oldTeam);
        RecalculatePowerAndSilos(building.Team);
        UpdateFogOfWar();
        AddEffect("capture", building.Center, building.Center, 2.0, 0.9, building.House);
        EmitEvent(GameEventKind.BuildingCaptured, building.Center, building.Team, $"¡{HouseCatalog.BuildingsByType[building.Type].Name} capturado!");
    }

    private void SabotageBuilding(Unit saboteur, Building building)
    {
        saboteur.Hp = 0;
        building.Hp = 0;
        ClearBuildingFootprint(building);
        GetFaction(building.Team).BuildingsLost++;
        AddEffect("big_explosion", building.Center, building.Center, 2.8, 0.95, saboteur.House);
        EmitEvent(GameEventKind.BigExplosion, building.Center, building.Team, $"¡Saboteador destruyó {HouseCatalog.BuildingsByType[building.Type].Name}!");
    }

    private void UpdateSandworms(double dt)
    {
        foreach (var w in _worms)
        {
            if (w.AlertCooldown > 0.0) w.AlertCooldown = Math.Max(0.0, w.AlertCooldown - dt);
            w.SeismicPulse += dt * 4.5;

            switch (w.State)
            {
                case WormState.Patrolling:
                    {
                        var vibrationTarget = FindLoudestVibrationTarget(w.Position);
                        if (vibrationTarget != null && w.AlertCooldown <= 0.0)
                        {
                            w.State = WormState.Alerted;
                            w.TargetUnitId = vibrationTarget.Id;
                            w.TargetPos = vibrationTarget.Position;
                            EmitEvent(GameEventKind.WormWarning, vibrationTarget.Position, vibrationTarget.Team, "¡Vibraciones detectadas! Gusano de arena aproximándose.");
                            break;
                        }

                        MoveWorm(w, w.TargetPos, 2.1, dt);
                        if (w.Position.DistanceTo(w.TargetPos) < 1.2 && _wormPatrolPoints.Count > 0)
                        {
                            w.PatrolIndex = (w.PatrolIndex + 1) % _wormPatrolPoints.Count;
                            w.TargetPos = _wormPatrolPoints[w.PatrolIndex];
                        }
                        break;
                    }

                case WormState.Alerted:
                    {
                        var prey = GetUnit(w.TargetUnitId);
                        if (prey == null || prey.IsCarried || !IsSandTerrain(prey.Position))
                        {
                            w.State = WormState.Patrolling;
                            w.TargetUnitId = 0;
                            break;
                        }

                        w.TargetPos = prey.Position;
                        MoveWorm(w, w.TargetPos, 3.35, dt);
                        if (w.Position.DistanceTo(prey.Position) < 1.25 && IsSandTerrain(prey.Position))
                        {
                            w.State = WormState.Surfacing;
                            w.StateTimer = 0.72;
                            w.EmergeProgress = 0.0;
                            EmitEvent(GameEventKind.WormWarning, w.Position, prey.Team, "¡Shai-Hulud emerge!");
                        }
                        break;
                    }

                case WormState.Surfacing:
                    {
                        var prey = GetUnit(w.TargetUnitId);
                        if (prey != null && !prey.IsCarried && IsSandTerrain(prey.Position) && w.Position.DistanceTo(prey.Position) < 2.2)
                        {
                            MoveWorm(w, prey.Position, 2.2, dt);
                        }
                        w.StateTimer -= dt;
                        w.EmergeProgress = Math.Clamp(1.0 - (w.StateTimer / 0.72), 0.0, 1.0);
                        if (w.StateTimer <= 0.0)
                        {
                            w.State = WormState.Engulfing;
                            w.StateTimer = 0.75;
                            // Engulf any ground units on sand within jaws
                            foreach (var victim in _units.Where(u => u.IsAlive && !u.IsCarried &&
                                                                     !HouseCatalog.UnitsByType[u.Type].IsAircraft &&
                                                                     IsSandTerrain(u.Position) &&
                                                                     u.Position.DistanceTo(w.Position) <= 2.05))
                            {
                                victim.Hp = 0;
                                w.UnitsEaten++;
                                GetFaction(victim.OriginalTeam).UnitsLost++;
                                EmitEvent(GameEventKind.WormAttack, w.Position, victim.Team, "¡Unidad devorada por el gusano de arena!", 1.4);
                            }
                            AddEffect("worm_burst", w.Position, w.Position, 2.3, 1.1, HouseId.Harkonnen);
                        }
                        break;
                    }

                case WormState.Engulfing:
                    {
                        w.StateTimer -= dt;
                        if (w.StateTimer <= 0.0)
                        {
                            w.State = WormState.Submerging;
                            w.StateTimer = 0.9;
                        }
                        break;
                    }

                case WormState.Submerging:
                    {
                        w.StateTimer -= dt;
                        w.EmergeProgress = Math.Clamp(w.StateTimer / 0.9, 0.0, 1.0);
                        if (w.StateTimer <= 0.0)
                        {
                            w.State = WormState.Patrolling;
                            w.AlertCooldown = 14.0;
                            w.TargetUnitId = 0;
                            if (_wormPatrolPoints.Count > 0)
                            {
                                w.PatrolIndex = (w.PatrolIndex + 1) % _wormPatrolPoints.Count;
                                w.TargetPos = _wormPatrolPoints[w.PatrolIndex];
                            }
                        }
                        break;
                    }
            }
        }
    }

    private void MoveWorm(Sandworm w, SimVec2 dest, double speed, double dt)
    {
        var delta = dest - w.Position;
        if (delta.LengthSquared < 1e-6) return;

        var dir = delta.Normalized();
        w.Heading = Math.Atan2(dir.Y, dir.X);
        var next = (w.Position + (dir * speed * dt)).Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);

        if (IsSandTerrain(next))
        {
            w.Position = next;
        }
        else
        {
            // Slide perpendicular to avoid Rock / Concrete / Cliff strictly
            var perpA = (w.Position + (new SimVec2(-dir.Y, dir.X) * speed * dt)).Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
            var perpB = (w.Position + (new SimVec2(dir.Y, -dir.X) * speed * dt)).Clamp(1.0, Width - 1.0, 1.0, Height - 1.0);
            if (IsSandTerrain(perpA)) w.Position = perpA;
            else if (IsSandTerrain(perpB)) w.Position = perpB;
        }
    }

    private Unit? FindLoudestVibrationTarget(SimVec2 wormPos)
    {
        return _units
            .Where(u => u.IsAlive && !u.IsCarried &&
                        !HouseCatalog.UnitsByType[u.Type].IsAircraft &&
                        IsSandTerrain(u.Position) &&
                        u.Position.DistanceTo(wormPos) <= 13.0 &&
                        (u.Type == UnitType.Harvester || u.Order != UnitOrder.Idle))
            .OrderByDescending(u => (u.Type == UnitType.Harvester ? 6.0 : 2.0) - (u.Position.DistanceTo(wormPos) * 0.35))
            .FirstOrDefault();
    }

    private void TryDispatchCarryallRescue(Unit harvester)
    {
        // Already assigned?
        if (_units.Any(u => u.IsAlive && u.Team == harvester.Team && u.Type == UnitType.Carryall && u.CarryingUnitId == harvester.Id))
        {
            return;
        }

        var carryall = _units.FirstOrDefault(u => u.IsAlive && u.Team == harvester.Team && u.Type == UnitType.Carryall && !u.IsRescuing && !u.IsStarportDelivery);
        if (carryall == null && GetOwnedBuildingTypes(harvester.Team).Contains(BuildingType.HighTechFactory))
        {
            // Auto emergency Carryall dispatch when player has HighTechFactory
            var spawn = new SimVec2(Math.Clamp(harvester.Position.X - 6, 1, Width - 1), Math.Clamp(harvester.Position.Y - 4, 1, Height - 1));
            carryall = SpawnUnit(harvester.Team, UnitType.Carryall, spawn);
            carryall.AircraftLifeTimer = 25.0;
        }

        if (carryall != null)
        {
            carryall.IsRescuing = true;
            carryall.CarryingUnitId = harvester.Id;
        }
    }

    private void TriggerNextSpiceBloom()
    {
        if (_bloomPoints.Count == 0) return;
        var pt = _bloomPoints[_rng.Next(_bloomPoints.Count)];
        int cx = Math.Clamp((int)pt.X, 2, Width - 3);
        int cy = Math.Clamp((int)pt.Y, 2, Height - 3);
        for (int dy = -2; dy <= 2; dy++)
        {
            for (int dx = -2; dx <= 2; dx++)
            {
                var cell = Tiles[cx + dx, cy + dy];
                if (cell.Terrain is TerrainType.Rock or TerrainType.Concrete or TerrainType.Cliff) continue;
                double d = Math.Sqrt((dx * dx) + (dy * dy));
                if (d <= 2.3)
                {
                    cell.Terrain = d <= 1.2 ? TerrainType.SpiceRich : TerrainType.SpiceLight;
                    cell.SpiceAmount = Math.Max(cell.SpiceAmount, d <= 1.2 ? 220 : 120);
                }
            }
        }
        AddEffect("spice_bloom", new SimVec2(cx + 0.5, cy + 0.5), new SimVec2(cx + 0.5, cy + 0.5), 2.5, 1.5, HouseId.Atreides);
        EmitEvent(GameEventKind.SpiceBloom, new SimVec2(cx + 0.5, cy + 0.5), null, "¡Floración de especia detectada!");
    }

    private void MoveUnitToward(Unit u, SimVec2 dest, double baseSpeed, double dt)
    {
        var toGoal = dest - u.Position;
        double goalDist = toGoal.Length;
        if (goalDist < 1e-4) return;

        u.PathRecalcCooldown = Math.Max(0.0, u.PathRecalcCooldown - dt);

        bool directClear = goalDist <= 16.0 && GridPathfinder.HasClearLineOfSight(
            Width, Height, u.Position, dest, (tx, ty) => IsTilePassableForUnit(tx, ty, u));

        SimVec2 stepTarget;
        if (directClear)
        {
            if (u.PathWaypoints.Count > 0) u.ClearPath();
            stepTarget = dest;
        }
        else
        {
            bool needPlan =
                u.PathWaypoints.Count == 0 ||
                u.PathIndex >= u.PathWaypoints.Count ||
                u.PathObstacleVersion != _obstacleGridVersion ||
                (u.PathDest.DistanceTo(dest) > 1.5 && u.PathRecalcCooldown <= 0.0);

            if (needPlan)
            {
                var found = GridPathfinder.FindPath(
                    Width, Height, u.Position, dest,
                    (tx, ty) => IsTilePassableForUnit(tx, ty, u),
                    GetTileMoveCost);
                u.PathWaypoints.Clear();
                u.PathWaypoints.AddRange(found);
                u.PathIndex = 0;
                u.PathDest = dest;
                u.PathObstacleVersion = _obstacleGridVersion;
                u.PathRecalcCooldown = 0.45;
            }

            while (u.PathIndex < u.PathWaypoints.Count && u.Position.DistanceTo(u.PathWaypoints[u.PathIndex]) < 0.42)
            {
                u.PathIndex++;
            }

            stepTarget = u.PathIndex < u.PathWaypoints.Count ? u.PathWaypoints[u.PathIndex] : dest;
        }

        var delta = stepTarget - u.Position;
        double dist = delta.Length;
        if (dist < 1e-4) return;

        int curX = Math.Clamp((int)u.Position.X, 0, Width - 1);
        int curY = Math.Clamp((int)u.Position.Y, 0, Height - 1);
        double terrainFactor = Tiles[curX, curY].Terrain == TerrainType.Dunes ? 0.78 : 1.0;

        var dir = delta / dist;
        double step = Math.Min(dist, baseSpeed * terrainFactor * dt);
        var next = (u.Position + (dir * step)).Clamp(0.5, Width - 0.5, 0.5, Height - 0.5);

        bool moved = false;
        if (IsPassableForGround(next, u.Id))
        {
            u.Position = next;
            u.FacingAngle = Math.Atan2(dir.Y, dir.X);
            moved = true;
        }
        else
        {
            // Deslizamiento suave con ángulos progresivos si roza la esquina de un obstáculo
            ReadOnlySpan<double> slideAngles = stackalloc double[]
            {
                0.610865, -0.610865,   // ±35°
                1.221730, -1.221730,   // ±70°
                1.570796, -1.570796    // ±90°
            };
            double baseAngle = Math.Atan2(dir.Y, dir.X);
            for (int i = 0; i < slideAngles.Length; i++)
            {
                double ang = baseAngle + slideAngles[i];
                var sDir = new SimVec2(Math.Cos(ang), Math.Sin(ang));
                var cand = (u.Position + (sDir * step)).Clamp(0.5, Width - 0.5, 0.5, Height - 0.5);
                if (IsPassableForGround(cand, u.Id))
                {
                    u.Position = cand;
                    u.FacingAngle = ang;
                    moved = true;
                    break;
                }
            }
        }

        // Detector de atasco: si casi no avanza durante 0.55 s, fuerza recálculo inmediato de A*
        if (u.Position.DistanceTo(u.LastProgressPos) >= 0.12)
        {
            u.LastProgressPos = u.Position;
            u.StuckTimer = 0.0;
        }
        else
        {
            u.StuckTimer += dt;
            if (!moved || u.StuckTimer >= 0.55)
            {
                u.StuckTimer = 0.0;
                u.PathRecalcCooldown = 0.0;
                u.ClearPath();
            }
        }
    }

    private void MoveUnitDirect(Unit u, SimVec2 dest, double speed, double dt)
    {
        var delta = dest - u.Position;
        double dist = delta.Length;
        if (dist < 1e-4) return;
        var dir = delta / dist;
        u.FacingAngle = Math.Atan2(dir.Y, dir.X);
        u.Position += dir * Math.Min(dist, speed * dt);
    }

    private void ApplyUnitSeparation(double dt)
    {
        for (int i = 0; i < _units.Count; i++)
        {
            var a = _units[i];
            if (!a.IsAlive || a.IsCarried || HouseCatalog.UnitsByType[a.Type].IsAircraft) continue;

            for (int j = i + 1; j < _units.Count; j++)
            {
                var b = _units[j];
                if (!b.IsAlive || b.IsCarried || HouseCatalog.UnitsByType[b.Type].IsAircraft) continue;

                var diff = b.Position - a.Position;
                double dSq = diff.LengthSquared;
                if (dSq > 0.0001 && dSq < 0.42)
                {
                    double d = Math.Sqrt(dSq);
                    var push = (diff / d) * ((0.65 - d) * 1.9 * dt);
                    var na = (a.Position - push).Clamp(0.5, Width - 0.5, 0.5, Height - 0.5);
                    var nb = (b.Position + push).Clamp(0.5, Width - 0.5, 0.5, Height - 0.5);
                    if (IsPassableForGround(na, a.Id)) a.Position = na;
                    if (IsPassableForGround(nb, b.Id)) b.Position = nb;
                }
            }
        }
    }

    private void UpdateEffects(double dt)
    {
        for (int i = 0; i < _effects.Count; i++)
        {
            _effects[i].Age += dt;
        }
        _effects.RemoveAll(e => e.Age >= e.Duration);
    }

    private void UpdateFogOfWar()
    {
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (Tiles[x, y].Fog == FogState.Visible)
                {
                    Tiles[x, y].Fog = FogState.Explored;
                }
            }
        }

        foreach (var b in _buildings.Where(b => b.Team == TeamId.Player && b.IsAlive))
        {
            RevealCircle(b.Center, HouseCatalog.BuildingsByType[b.Type].SightRange);
        }

        foreach (var u in _units.Where(u => u.Team == TeamId.Player && u.IsAlive && !u.IsCarried))
        {
            RevealCircle(u.Position, HouseCatalog.UnitsByType[u.Type].SightRange);
        }
    }

    private void RevealCircle(SimVec2 center, double radius)
    {
        int r = (int)Math.Ceiling(radius);
        int cx = (int)center.X;
        int cy = (int)center.Y;
        double rSq = radius * radius;

        for (int y = cy - r; y <= cy + r; y++)
        {
            for (int x = cx - r; x <= cx + r; x++)
            {
                if (!InBounds(x, y)) continue;
                double dx = (x + 0.5) - center.X;
                double dy = (y + 0.5) - center.Y;
                if ((dx * dx) + (dy * dy) <= rSq)
                {
                    Tiles[x, y].Fog = FogState.Visible;
                }
            }
        }
    }

    private void RecalculatePowerAndSilos(TeamId team)
    {
        var f = GetFaction(team);
        int produced = 0;
        int consumed = 0;
        int silos = 0;
        bool hasOutpost = false;

        foreach (var b in _buildings.Where(b => b.Team == team && b.IsAlive))
        {
            var def = HouseCatalog.BuildingsByType[b.Type];
            if (def.PowerDelta > 0)
            {
                double hpRatio = Math.Clamp(b.Hp / b.MaxHp, 0.4, 1.0);
                produced += (int)Math.Round(def.PowerDelta * hpRatio);
            }
            else if (def.PowerDelta < 0)
            {
                consumed += -def.PowerDelta;
            }

            silos += def.SpiceStorage;
            if (b.Type == BuildingType.Outpost) hasOutpost = true;
        }

        bool wasLow = f.HasLowPower;
        f.PowerProduced = produced;
        f.PowerConsumed = consumed;
        f.SiloCapacity = Math.Max(500, silos);
        f.HasOutpost = hasOutpost;
        f.HasLowPower = consumed > produced;
        f.RadarOnline = hasOutpost && !f.HasLowPower;

        if (!wasLow && f.HasLowPower && f.LowPowerNoticeCooldown <= 0.0)
        {
            f.LowPowerNoticeCooldown = 12.0;
            EmitEvent(GameEventKind.LowPower, SimVec2.Zero, team, "¡Déficit de energía! Radar desactivado.");
        }
    }

    private void AddHarvestedSolaris(TeamId team, double amount)
    {
        var f = GetFaction(team);
        f.SpiceHarvested += amount;
        if (f.Solaris >= f.SiloCapacity)
        {
            f.SpiceOverflowLost += (int)Math.Ceiling(amount);
            return;
        }
        double room = f.SiloCapacity - f.Solaris;
        if (amount <= room)
        {
            f.Solaris += amount;
        }
        else
        {
            f.Solaris = f.SiloCapacity;
            f.SpiceOverflowLost += (int)Math.Ceiling(amount - room);
        }
    }

    private void CleanupDeadEntities()
    {
        _buildings.RemoveAll(b => !b.IsAlive);
        _units.RemoveAll(u => !u.IsAlive);
    }

    private void CheckOutcome()
    {
        bool playerHasBuildings = _buildings.Any(b => b.Team == TeamId.Player && b.IsAlive && b.Type != BuildingType.ConcreteSlab);
        bool playerHasMcv = _units.Any(u => u.Team == TeamId.Player && u.IsAlive && u.Type == UnitType.Mcv);
        bool enemyHasBuildings = _buildings.Any(b => b.Team != TeamId.Player && b.IsAlive && b.Type != BuildingType.ConcreteSlab);
        bool enemyHasMcv = _units.Any(u => u.Team != TeamId.Player && u.IsAlive && u.Type == UnitType.Mcv);

        if (!enemyHasBuildings && !enemyHasMcv)
        {
            Outcome = GameOutcome.Victory;
            OutcomeReason = ThreeHouseSkirmish
                ? "Todas las Grandes Casas rivales han sido derrotadas."
                : "Todas las instalaciones de la Casa enemiga han sido destruidas.";
            return;
        }

        if (CurrentMission != null && CurrentMission.TargetSpiceGoal > 0 &&
            PlayerFaction.SpiceHarvested >= CurrentMission.TargetSpiceGoal)
        {
            Outcome = GameOutcome.Victory;
            OutcomeReason = $"Cuota de especia cumplida ({CurrentMission.TargetSpiceGoal} Solaris cosechados).";
            return;
        }

        if (!playerHasBuildings && !playerHasMcv)
        {
            Outcome = GameOutcome.Defeat;
            OutcomeReason = "Tu base ha sido aniquilada. La especia se ha perdido.";
        }
    }

    // ------------------------------------------------------------------
    // Spawning & Spatial helpers
    // ------------------------------------------------------------------

    internal Building SpawnBuildingInternal(TeamId team, BuildingType type, int tx, int ty, bool onFullConcrete)
    {
        var def = HouseCatalog.BuildingsByType[type];
        double maxHp = def.MaxHp;
        double startHp = onFullConcrete ? maxHp : maxHp * 0.5;
        var b = new Building
        {
            Id = _nextId++,
            Type = type,
            Team = team,
            House = GetFaction(team).House,
            TileX = tx,
            TileY = ty,
            Width = def.Width,
            Height = def.Height,
            MaxHp = maxHp,
            Hp = startHp,
            OnFullConcrete = onFullConcrete
        };

        for (int dy = 0; dy < def.Height; dy++)
        {
            for (int dx = 0; dx < def.Width; dx++)
            {
                if (InBounds(tx + dx, ty + dy))
                {
                    Tiles[tx + dx, ty + dy].BuildingId = b.Id;
                }
            }
        }

        _buildings.Add(b);
        _obstacleGridVersion++;
        return b;
    }

    internal Unit SpawnUnit(TeamId team, UnitType type, SimVec2 pos)
    {
        var faction = GetFaction(team);
        int maxHp = HouseCatalog.GetAdjustedMaxHp(type, faction.House);
        var u = new Unit
        {
            Id = _nextId++,
            Type = type,
            Team = team,
            OriginalTeam = team,
            House = faction.House,
            Position = pos.Clamp(0.6, Width - 0.6, 0.6, Height - 0.6),
            MaxHp = maxHp,
            Hp = maxHp,
            Altitude = HouseCatalog.UnitsByType[type].IsAircraft ? 1.0 : 0.0
        };
        _units.Add(u);
        return u;
    }

    private void SpawnHarvesterForRefinery(Building refinery)
    {
        var spawn = new SimVec2(refinery.Center.X, Math.Min(Height - 1.0, refinery.TileY + refinery.Height + 0.8));
        var h = SpawnUnit(refinery.Team, UnitType.Harvester, spawn);
        h.AssignedRefineryId = refinery.Id;
        h.HarvesterState = HarvesterState.SeekingSpice;
    }

    private void ClearBuildingFootprint(Building b)
    {
        for (int dy = 0; dy < b.Height; dy++)
        {
            for (int dx = 0; dx < b.Width; dx++)
            {
                if (InBounds(b.TileX + dx, b.TileY + dy) && Tiles[b.TileX + dx, b.TileY + dy].BuildingId == b.Id)
                {
                    Tiles[b.TileX + dx, b.TileY + dy].BuildingId = 0;
                }
            }
        }
        _obstacleGridVersion++;
    }

    private bool CheckFootprintConcrete(int tx, int ty, int w, int h)
    {
        for (int dy = 0; dy < h; dy++)
        {
            for (int dx = 0; dx < w; dx++)
            {
                if (!InBounds(tx + dx, ty + dy)) return false;
                var cell = Tiles[tx + dx, ty + dy];
                if (!cell.HasConcrete && cell.Terrain != TerrainType.Concrete) return false;
            }
        }
        return true;
    }

    private bool IsNearFriendlyBuilding(TeamId team, int tx, int ty, int w, int h, int range)
    {
        int minX = tx - range;
        int minY = ty - range;
        int maxX = tx + w - 1 + range;
        int maxY = ty + h - 1 + range;

        return _buildings.Any(b => b.Team == team && b.IsAlive &&
                                   b.TileX <= maxX && (b.TileX + b.Width - 1) >= minX &&
                                   b.TileY <= maxY && (b.TileY + b.Height - 1) >= minY);
    }

    private bool IsTilePassableForUnit(int tx, int ty, Unit moving)
    {
        if (!InBounds(tx, ty)) return false;
        var cell = Tiles[tx, ty];
        if (cell.Terrain == TerrainType.Cliff) return false;
        if (cell.BuildingId != 0)
        {
            var b = GetBuilding(cell.BuildingId);
            if (b != null && b.Type != BuildingType.ConcreteSlab && b.Type != BuildingType.RepairPad)
            {
                if (moving.Type == UnitType.Harvester && b.Type == BuildingType.Refinery && b.Team == moving.Team)
                    return true;
                return false;
            }
        }
        return true;
    }

    private double GetTileMoveCost(int tx, int ty)
    {
        if (!InBounds(tx, ty)) return 10.0;
        return Tiles[tx, ty].Terrain == TerrainType.Dunes ? 1.28 : 1.0;
    }

    private bool IsPassableForGround(SimVec2 pos, int movingUnitId)
    {
        int tx = Math.Clamp((int)pos.X, 0, Width - 1);
        int ty = Math.Clamp((int)pos.Y, 0, Height - 1);
        var cell = Tiles[tx, ty];
        if (cell.Terrain == TerrainType.Cliff) return false;

        if (cell.BuildingId != 0)
        {
            var b = GetBuilding(cell.BuildingId);
            if (b != null && b.Type != BuildingType.ConcreteSlab && b.Type != BuildingType.RepairPad)
            {
                // Allow harvester docking edge
                var moving = GetUnit(movingUnitId);
                if (moving != null && moving.Type == UnitType.Harvester && b.Type == BuildingType.Refinery && b.Team == moving.Team)
                    return true;
                return false;
            }
        }
        return true;
    }

    public bool IsSandTerrain(SimVec2 pos)
    {
        int tx = Math.Clamp((int)pos.X, 0, Width - 1);
        int ty = Math.Clamp((int)pos.Y, 0, Height - 1);
        return Tiles[tx, ty].Terrain is TerrainType.Sand or TerrainType.Dunes or TerrainType.SpiceLight or TerrainType.SpiceRich;
    }

    private SimVec2 FindNearestSandTile(SimVec2 origin)
    {
        if (IsSandTerrain(origin)) return origin;
        for (int r = 1; r <= 12; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int x = Math.Clamp((int)origin.X + dx, 1, Width - 2);
                    int y = Math.Clamp((int)origin.Y + dy, 1, Height - 2);
                    var p = new SimVec2(x + 0.5, y + 0.5);
                    if (IsSandTerrain(p)) return p;
                }
            }
        }
        return new SimVec2(Width * 0.5, Height * 0.5);
    }

    private SimVec2? FindNearestSpiceTile(SimVec2 origin)
    {
        double bestDist = double.MaxValue;
        SimVec2? best = null;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (Tiles[x, y].SpiceAmount <= 0) continue;
                var pos = new SimVec2(x + 0.5, y + 0.5);
                double d = pos.DistanceTo(origin) - (Tiles[x, y].Terrain == TerrainType.SpiceRich ? 2.0 : 0.0);
                if (d < bestDist)
                {
                    bestDist = d;
                    best = pos;
                }
            }
        }
        return best;
    }

    private SimVec2 FindFreeSpawnNearBuilding(Building b)
    {
        double[] offsets = { 0.8, 1.5, 2.2 };
        foreach (double off in offsets)
        {
            var candidates = new[]
            {
                new SimVec2(b.Center.X, b.TileY + b.Height + off),
                new SimVec2(b.TileX + b.Width + off, b.Center.Y),
                new SimVec2(b.TileX - off, b.Center.Y),
                new SimVec2(b.Center.X, b.TileY - off)
            };
            foreach (var c in candidates)
            {
                var clamped = c.Clamp(0.8, Width - 0.8, 0.8, Height - 0.8);
                if (IsPassableForGround(clamped, 0)) return clamped;
            }
        }
        return b.Center;
    }

    private Unit? FindNearestEnemyUnit(TeamId myTeam, SimVec2 origin, double maxRange, bool allowAir) =>
        _units
            .Where(u => u.IsAlive && u.Team != myTeam && !u.IsCarried &&
                        (allowAir || !HouseCatalog.UnitsByType[u.Type].IsAircraft) &&
                        IsUnitVisibleToTeam(u, myTeam) &&
                        u.Position.DistanceTo(origin) <= maxRange)
            .OrderBy(u => u.Position.DistanceTo(origin))
            .FirstOrDefault();

    private Building? FindNearestEnemyBuilding(TeamId myTeam, SimVec2 origin, double maxRange = double.MaxValue) =>
        _buildings
            .Where(b => b.IsAlive && b.Team != myTeam && b.Type != BuildingType.ConcreteSlab &&
                        b.Center.DistanceTo(origin) - (Math.Max(b.Width, b.Height) * 0.35) <= maxRange)
            .OrderBy(b => b.Center.DistanceTo(origin))
            .FirstOrDefault();

    private static List<ProductionItem> GetQueueForProducer(FactionState f, BuildingType producer) =>
        producer switch
        {
            BuildingType.Barracks => f.InfantryQueue,
            BuildingType.LightFactory => f.LightQueue,
            BuildingType.HeavyFactory => f.HeavyQueue,
            BuildingType.HighTechFactory => f.HighTechQueue,
            _ => f.HeavyQueue
        };

    private static double DistancePointToSegment(SimVec2 p, SimVec2 a, SimVec2 b)
    {
        var ab = b - a;
        double lenSq = ab.LengthSquared;
        if (lenSq <= 1e-8) return p.DistanceTo(a);
        double t = Math.Clamp((((p.X - a.X) * ab.X) + ((p.Y - a.Y) * ab.Y)) / lenSq, 0.0, 1.0);
        var proj = a + (ab * t);
        return p.DistanceTo(proj);
    }

    private void AddEffect(string kind, SimVec2 pos, SimVec2 endPos, double radius, double duration, HouseId house)
    {
        _effects.Add(new VisualEffect
        {
            Id = _nextId++,
            Kind = kind,
            Position = pos,
            EndPosition = endPos,
            Radius = radius,
            Duration = duration,
            House = house
        });
    }

    private void EmitEvent(GameEventKind kind, SimVec2 pos, TeamId? team, string msg = "", double magnitude = 1.0)
    {
        if (!string.IsNullOrEmpty(msg) && team == TeamId.Player)
        {
            LastStatusMessage = msg;
        }
        _pendingEvents.Add(new GameEvent(kind, pos, team, msg, magnitude));
    }

    private CommandResult Ok(string message)
    {
        LastStatusMessage = message;
        return new CommandResult(true, message);
    }

    private CommandResult Fail(string message)
    {
        LastStatusMessage = message;
        EmitEvent(GameEventKind.ErrorAlert, SimVec2.Zero, TeamId.Player, message);
        return new CommandResult(false, message);
    }
}
