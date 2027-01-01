using System;
using System.Collections.Generic;
using System.Linq;

namespace Dune2000.Simulation;

internal sealed class DuneAi
{
    private readonly TeamId _team;
    private readonly Difficulty _difficulty;
    private double _thinkTimer;
    private double _attackTimer;
    private int _waveNumber;

    public DuneAi(TeamId team, Difficulty difficulty)
    {
        _team = team;
        _difficulty = difficulty;
        _thinkTimer = 0.8;
        _attackTimer = difficulty switch
        {
            Difficulty.Iniciado => 58.0,
            Difficulty.Comandante => 40.0,
            _ => 26.0
        };
    }

    public void Update(DuneSession session, double dt)
    {
        if (session.Outcome != GameOutcome.Playing)
        {
            return;
        }

        _thinkTimer -= dt;
        _attackTimer -= dt;

        // AI receives mild economy assistance on higher difficulties
        var faction = session.GetFaction(_team);
        double passiveIncome = _difficulty switch
        {
            Difficulty.Iniciado => 2.5,
            Difficulty.Comandante => 6.0,
            _ => 11.5
        };
        faction.Solaris = Math.Min(faction.SiloCapacity + 500, faction.Solaris + (passiveIncome * dt));

        if (_thinkTimer <= 0.0)
        {
            _thinkTimer = _difficulty switch
            {
                Difficulty.Iniciado => 2.6,
                Difficulty.Comandante => 1.7,
                _ => 1.15
            };
            ExecuteDecisionCycle(session, faction);
        }

        if (_attackTimer <= 0.0)
        {
            _attackTimer = _difficulty switch
            {
                Difficulty.Iniciado => 52.0,
                Difficulty.Comandante => 34.0,
                _ => 23.0
            };
            LaunchAttackWave(session);
        }
    }

    private void ExecuteDecisionCycle(DuneSession session, FactionState faction)
    {
        // Deploy MCV if AI has no Construction Yard
        bool hasYard = session.Buildings.Any(b => b.Team == _team && b.IsAlive && b.Type == BuildingType.ConstructionYard);
        if (!hasYard)
        {
            var mcv = session.Units.FirstOrDefault(u => u.Team == _team && u.IsAlive && u.Type == UnitType.Mcv);
            if (mcv != null)
            {
                session.DeployMcv(mcv.Id, _team);
            }
            return;
        }

        // Place ready building automatically
        if (faction.ReadyBuilding.HasValue)
        {
            TryPlaceAiBuilding(session, faction.ReadyBuilding.Value);
        }
        else if (faction.ActiveBuilding == null)
        {
            BuildingType? nextBuilding = ChooseNextBuilding(session, faction);
            if (nextBuilding.HasValue)
            {
                session.StartBuildingConstruction(_team, nextBuilding.Value);
            }
        }

        // Train units
        TrainUnits(session, faction);

        // Repair damaged buildings if Solaris available
        if (faction.Solaris > 300)
        {
            foreach (var b in session.Buildings.Where(b => b.Team == _team && b.IsAlive && b.Hp < b.MaxHp * 0.72))
            {
                b.IsRepairing = true;
            }
        }

        // Defend base against nearby enemies
        DefendBase(session);

        // Fire Palace superweapon on Comandante / Emperador
        if (_difficulty != Difficulty.Iniciado && faction.PalaceReady)
        {
            var playerTarget = session.Buildings.FirstOrDefault(b => b.Team != _team && b.IsAlive && b.Type != BuildingType.ConcreteSlab);
            if (playerTarget != null)
            {
                session.LaunchPalaceSuperweapon(_team, playerTarget.Center);
            }
        }
        else if (_difficulty == Difficulty.Emperador && faction.House == HouseId.Atreides && faction.AirstrikeReady)
        {
            var playerTarget = session.Buildings.FirstOrDefault(b => b.Team != _team && b.IsAlive);
            if (playerTarget != null)
            {
                session.LaunchOrnithopterAirstrike(_team, playerTarget.Center);
            }
        }
    }

    private BuildingType? ChooseNextBuilding(DuneSession session, FactionState faction)
    {
        var ownedTypes = session.GetOwnedBuildingTypes(_team);
        int CountOf(BuildingType t) => session.Buildings.Count(b => b.Team == _team && b.IsAlive && b.Type == t);

        if (faction.PowerProduced - faction.PowerConsumed < 25 || CountOf(BuildingType.WindTrap) == 0)
        {
            if (CanAffordAndBuild(faction, BuildingType.WindTrap, ownedTypes)) return BuildingType.WindTrap;
        }

        if (CountOf(BuildingType.Refinery) < 1 && CanAffordAndBuild(faction, BuildingType.Refinery, ownedTypes))
            return BuildingType.Refinery;

        if (CountOf(BuildingType.Barracks) < 1 && CanAffordAndBuild(faction, BuildingType.Barracks, ownedTypes))
            return BuildingType.Barracks;

        if (CountOf(BuildingType.LightFactory) < 1 && CanAffordAndBuild(faction, BuildingType.LightFactory, ownedTypes))
            return BuildingType.LightFactory;

        if (CountOf(BuildingType.Outpost) < 1 && CanAffordAndBuild(faction, BuildingType.Outpost, ownedTypes))
            return BuildingType.Outpost;

        if (CountOf(BuildingType.HeavyFactory) < 1 && CanAffordAndBuild(faction, BuildingType.HeavyFactory, ownedTypes))
            return BuildingType.HeavyFactory;

        if (CountOf(BuildingType.Refinery) < 2 && _difficulty != Difficulty.Iniciado &&
            CanAffordAndBuild(faction, BuildingType.Refinery, ownedTypes))
            return BuildingType.Refinery;

        if (CountOf(BuildingType.GunTurret) < 2 && CanAffordAndBuild(faction, BuildingType.GunTurret, ownedTypes))
            return BuildingType.GunTurret;

        if (CountOf(BuildingType.RocketTurret) < (_difficulty == Difficulty.Emperador ? 3 : 1) &&
            CanAffordAndBuild(faction, BuildingType.RocketTurret, ownedTypes))
            return BuildingType.RocketTurret;

        if (faction.Solaris > faction.SiloCapacity * 0.85 && CanAffordAndBuild(faction, BuildingType.SpiceSilo, ownedTypes))
            return BuildingType.SpiceSilo;

        if (_difficulty != Difficulty.Iniciado)
        {
            if (CountOf(BuildingType.IxResearchCenter) < 1 && CanAffordAndBuild(faction, BuildingType.IxResearchCenter, ownedTypes))
                return BuildingType.IxResearchCenter;
            if (CountOf(BuildingType.HighTechFactory) < 1 && CanAffordAndBuild(faction, BuildingType.HighTechFactory, ownedTypes))
                return BuildingType.HighTechFactory;
            if (_difficulty == Difficulty.Emperador && CountOf(BuildingType.Palace) < 1 && CanAffordAndBuild(faction, BuildingType.Palace, ownedTypes))
                return BuildingType.Palace;
        }

        return null;
    }

    private static bool CanAffordAndBuild(FactionState faction, BuildingType type, HashSet<BuildingType> owned) =>
        HouseCatalog.CanBuildBuilding(type, owned) && faction.Solaris >= HouseCatalog.BuildingsByType[type].Cost;

    private void TryPlaceAiBuilding(DuneSession session, BuildingType type)
    {
        var anchor = session.Buildings.FirstOrDefault(b => b.Team == _team && b.IsAlive && b.Type == BuildingType.ConstructionYard)
                     ?? session.Buildings.FirstOrDefault(b => b.Team == _team && b.IsAlive);
        if (anchor == null) return;

        int bestX = -1;
        int bestY = -1;
        double bestScore = double.MaxValue;

        for (int r = 1; r <= 9; r++)
        {
            for (int dy = -r; dy <= r; dy++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    int tx = anchor.TileX + dx;
                    int ty = anchor.TileY + dy;
                    var eval = session.EvaluatePlacement(_team, type, tx, ty);
                    if (eval.Status == PlacementStatus.Invalid) continue;

                    double score = (dx * dx) + (dy * dy);
                    if (eval.Status == PlacementStatus.ValidConcrete) score -= 4.0;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        bestX = tx;
                        bestY = ty;
                    }
                }
            }
        }

        if (bestX >= 0)
        {
            // Lay concrete first if bare rock and affordable
            var eval = session.EvaluatePlacement(_team, type, bestX, bestY);
            if (eval.Status == PlacementStatus.ValidBareRock && session.GetFaction(_team).Solaris > 400)
            {
                session.PlaceConcreteImmediate(_team, bestX, bestY, HouseCatalog.BuildingsByType[type].Width, HouseCatalog.BuildingsByType[type].Height);
            }

            session.PlaceBuilding(_team, type, bestX, bestY);
        }
    }

    private void TrainUnits(DuneSession session, FactionState faction)
    {
        var owned = session.GetOwnedBuildingTypes(_team);
        var myUnits = session.Units.Where(u => u.Team == _team && u.IsAlive).ToList();
        int harvesters = myUnits.Count(u => u.Type == UnitType.Harvester);
        int combatCap = _difficulty switch
        {
            Difficulty.Iniciado => 8,
            Difficulty.Comandante => 14,
            _ => 22
        };
        int combatCount = myUnits.Count(u => u.Type != UnitType.Harvester && u.Type != UnitType.Carryall && u.Type != UnitType.Mcv);

        // Keep at least 1-2 harvesters running
        if (harvesters < (owned.Contains(BuildingType.Refinery) ? (_difficulty == Difficulty.Iniciado ? 1 : 2) : 0) &&
            faction.HeavyQueue.Count == 0 &&
            HouseCatalog.CanBuildUnit(UnitType.Harvester, faction.House, owned))
        {
            session.QueueUnit(_team, UnitType.Harvester);
        }

        if (combatCount >= combatCap)
        {
            return;
        }

        // Infantry
        if (owned.Contains(BuildingType.Barracks) && faction.InfantryQueue.Count < 2)
        {
            UnitType pick = faction.House == HouseId.Atreides && owned.Contains(BuildingType.Outpost) && myUnits.Count(u => u.Type == UnitType.Fremen) < 2
                ? UnitType.Fremen
                : (myUnits.Count % 2 == 0 ? UnitType.Trooper : UnitType.LightInfantry);
            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned))
            {
                session.QueueUnit(_team, pick);
            }
        }

        // Light vehicles
        if (owned.Contains(BuildingType.LightFactory) && faction.LightQueue.Count < 1)
        {
            UnitType scout = faction.House == HouseId.Ordos ? UnitType.StealthRaider : UnitType.Trike;
            UnitType pick = myUnits.Count % 3 == 0 ? UnitType.Quad : scout;
            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned))
            {
                session.QueueUnit(_team, pick);
            }
        }

        // Heavy vehicles
        if (owned.Contains(BuildingType.HeavyFactory) && faction.HeavyQueue.Count < 1)
        {
            var houseSpecial = HouseCatalog.HousesById[faction.House].SpecialTank;
            UnitType pick = UnitType.CombatTank;
            if (owned.Contains(BuildingType.IxResearchCenter) && HouseCatalog.CanBuildUnit(houseSpecial, faction.House, owned) &&
                myUnits.Count(u => u.Type == houseSpecial) < 2)
            {
                pick = houseSpecial;
            }
            else if (owned.Contains(BuildingType.Outpost) && myUnits.Count % 4 == 0)
            {
                pick = UnitType.SiegeTank;
            }
            else if (owned.Contains(BuildingType.Outpost) && myUnits.Count % 5 == 0)
            {
                pick = UnitType.MissileTank;
            }

            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned))
            {
                session.QueueUnit(_team, pick);
            }
        }
    }

    private void DefendBase(DuneSession session)
    {
        var myBase = session.Buildings.FirstOrDefault(b => b.Team == _team && b.IsAlive);
        if (myBase == null) return;

        var threat = session.Units.FirstOrDefault(u => u.Team != _team && u.IsAlive && !u.IsCarried &&
                                                       u.Position.DistanceTo(myBase.Center) <= 13.0);
        if (threat == null) return;

        foreach (var defender in session.Units.Where(u => u.Team == _team && u.IsAlive &&
                                                          u.Order == UnitOrder.Idle &&
                                                          u.Type != UnitType.Harvester &&
                                                          u.Type != UnitType.Mcv &&
                                                          u.Type != UnitType.Carryall))
        {
            session.IssueAttackUnitOrder(defender.Id, threat.Id);
        }
    }

    private void LaunchAttackWave(DuneSession session)
    {
        var attackers = session.Units
            .Where(u => u.Team == _team && u.IsAlive &&
                        !u.IsCarried &&
                        u.Type != UnitType.Harvester &&
                        u.Type != UnitType.Mcv &&
                        u.Type != UnitType.Carryall &&
                        u.Type != UnitType.Ornithopter &&
                        u.Type != UnitType.Engineer)
            .ToList();

        int minWave = _difficulty switch
        {
            Difficulty.Iniciado => 3,
            Difficulty.Comandante => 4,
            _ => 5
        };
        if (attackers.Count < minWave)
        {
            return;
        }

        var targetBuilding = session.Buildings
            .Where(b => b.Team != _team && b.IsAlive && b.Type != BuildingType.ConcreteSlab)
            .OrderBy(_ => _waveNumber % 2 == 0 ? 0 : 1)
            .FirstOrDefault();

        var targetPos = targetBuilding?.Center
                        ?? session.Units.FirstOrDefault(u => u.Team != _team && u.IsAlive)?.Position;
        if (!targetPos.HasValue) return;

        _waveNumber++;
        int sendCount = Math.Max(minWave - 1, (int)Math.Ceiling(attackers.Count * 0.65));
        foreach (var unit in attackers.Take(sendCount))
        {
            unit.Order = UnitOrder.AttackMove;
            unit.TargetPos = targetPos.Value;
            unit.TargetUnitId = 0;
            unit.TargetBuildingId = 0;
        }
    }
}
