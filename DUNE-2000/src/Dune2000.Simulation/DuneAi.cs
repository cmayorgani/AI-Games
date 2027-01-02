using System;
using System.Collections.Generic;
using System.Linq;

namespace Dune2000.Simulation;

internal sealed class DuneAi
{
    private readonly TeamId _team;
    private readonly Difficulty _difficulty;
    private double _thinkTimer;
    private double _trainCooldown;
    private double _attackTimer;
    private int _waveNumber;

    public DuneAi(TeamId team, Difficulty difficulty, bool extraPrepGrace = false)
    {
        _team = team;
        _difficulty = difficulty;
        // Retraso humano inicial de orientación
        _thinkTimer = difficulty switch
        {
            Difficulty.Iniciado => 8.0,
            Difficulty.Comandante => 4.5,
            _ => 2.0
        };
        _trainCooldown = difficulty switch
        {
            Difficulty.Iniciado => 24.0,
            Difficulty.Comandante => 14.0,
            _ => 8.0
        };
        // Periodo de gracia inicial fiel a Dune 2000 original antes de la 1ª oleada
        _attackTimer = difficulty switch
        {
            Difficulty.Iniciado => 210.0,
            Difficulty.Comandante => 155.0,
            _ => 110.0
        };
        if (extraPrepGrace)
        {
            _attackTimer += 75.0;
        }
    }

    public void Update(DuneSession session, double dt)
    {
        if (session.Outcome != GameOutcome.Playing)
        {
            return;
        }

        _thinkTimer -= dt;
        _trainCooldown = Math.Max(0.0, _trainCooldown - dt);
        _attackTimer -= dt;

        // Sin ingreso pasivo gratuito en Iniciado/Comandante; asistencia leve solo en Emperador
        var faction = session.GetFaction(_team);
        double passiveIncome = _difficulty switch
        {
            Difficulty.Iniciado => 0.0,
            Difficulty.Comandante => 0.0,
            _ => 2.5
        };
        if (passiveIncome > 0.0)
        {
            faction.Solaris = Math.Min(faction.SiloCapacity + 500, faction.Solaris + (passiveIncome * dt));
        }

        if (_thinkTimer <= 0.0)
        {
            _thinkTimer = _difficulty switch
            {
                Difficulty.Iniciado => 5.5,
                Difficulty.Comandante => 3.2,
                _ => 2.0
            };
            ExecuteDecisionCycle(session, faction);
        }

        if (_attackTimer <= 0.0)
        {
            _attackTimer = _difficulty switch
            {
                Difficulty.Iniciado => 150.0,
                Difficulty.Comandante => 110.0,
                _ => 80.0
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
        double elapsed = session.ElapsedSeconds;

        double phase2Start = _difficulty switch
        {
            Difficulty.Iniciado => 110.0,
            Difficulty.Comandante => 70.0,
            _ => 45.0
        };
        double phase3Start = _difficulty switch
        {
            Difficulty.Iniciado => 220.0,
            Difficulty.Comandante => 150.0,
            _ => 105.0
        };
        double phase4Start = _difficulty switch
        {
            Difficulty.Comandante => 250.0,
            Difficulty.Emperador => 180.0,
            _ => double.MaxValue
        };
        double palaceStart = _difficulty switch
        {
            Difficulty.Comandante => 360.0,
            Difficulty.Emperador => 300.0,
            _ => double.MaxValue
        };

        // Fase 1: economía base, energía y cuartel
        if (faction.PowerProduced - faction.PowerConsumed < 25 || CountOf(BuildingType.WindTrap) == 0)
        {
            if (CanAffordAndBuild(faction, BuildingType.WindTrap, ownedTypes)) return BuildingType.WindTrap;
        }

        if (CountOf(BuildingType.Refinery) < 1 && CanAffordAndBuild(faction, BuildingType.Refinery, ownedTypes))
            return BuildingType.Refinery;

        if (CountOf(BuildingType.Barracks) < 1 && CanAffordAndBuild(faction, BuildingType.Barracks, ownedTypes))
            return BuildingType.Barracks;

        if (faction.Solaris > faction.SiloCapacity * 0.85 && CanAffordAndBuild(faction, BuildingType.SpiceSilo, ownedTypes))
            return BuildingType.SpiceSilo;

        if (CountOf(BuildingType.GunTurret) < 1 && CanAffordAndBuild(faction, BuildingType.GunTurret, ownedTypes))
            return BuildingType.GunTurret;

        // Fase 2: vehículos ligeros y radar
        if (elapsed >= phase2Start)
        {
            if (CountOf(BuildingType.LightFactory) < 1 && CanAffordAndBuild(faction, BuildingType.LightFactory, ownedTypes))
                return BuildingType.LightFactory;

            if (CountOf(BuildingType.Outpost) < 1 && CanAffordAndBuild(faction, BuildingType.Outpost, ownedTypes))
                return BuildingType.Outpost;
        }

        // Fase 3: industria pesada, expansión económica y defensa antitanque
        if (elapsed >= phase3Start)
        {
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
        }

        // Fase 4: tecnología Ix y alta tecnología
        if (elapsed >= phase4Start)
        {
            if (CountOf(BuildingType.IxResearchCenter) < 1 && CanAffordAndBuild(faction, BuildingType.IxResearchCenter, ownedTypes))
                return BuildingType.IxResearchCenter;
            if (CountOf(BuildingType.HighTechFactory) < 1 && CanAffordAndBuild(faction, BuildingType.HighTechFactory, ownedTypes))
                return BuildingType.HighTechFactory;
        }

        // Fase 5: Palacio
        if (elapsed >= palaceStart && CountOf(BuildingType.Palace) < 1 &&
            CanAffordAndBuild(faction, BuildingType.Palace, ownedTypes))
        {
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
            // Colocar losas pagando su coste real (sin hormigón gratis para la IA)
            var eval = session.EvaluatePlacement(_team, type, bestX, bestY);
            var def = HouseCatalog.BuildingsByType[type];
            var faction = session.GetFaction(_team);
            int slabCount = (int)Math.Ceiling((def.Width * def.Height) / 4.0);
            int slabCost = slabCount * HouseCatalog.BuildingsByType[BuildingType.ConcreteSlab].Cost;
            if (eval.Status == PlacementStatus.ValidBareRock && faction.Solaris >= slabCost + 350)
            {
                faction.Solaris -= slabCost;
                session.PlaceConcreteImmediate(_team, bestX, bestY, def.Width, def.Height);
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
            _ => 20
        };
        int combatCount = myUnits.Count(u => u.Type != UnitType.Harvester && u.Type != UnitType.Carryall && u.Type != UnitType.Mcv);

        // Priorizar cosechadoras sobre tropas de combate
        int desiredHarvesters = owned.Contains(BuildingType.Refinery) ? (_difficulty == Difficulty.Iniciado ? 1 : 2) : 0;
        if (harvesters < desiredHarvesters &&
            owned.Contains(BuildingType.HeavyFactory) &&
            faction.HeavyQueue.Count == 0 &&
            HouseCatalog.CanBuildUnit(UnitType.Harvester, faction.House, owned))
        {
            session.QueueUnit(_team, UnitType.Harvester);
        }

        if (combatCount >= combatCap || _trainCooldown > 0.0)
        {
            return;
        }

        double minCash = _difficulty switch
        {
            Difficulty.Iniciado => 650.0,
            Difficulty.Comandante => 450.0,
            _ => 250.0
        };
        if (faction.Solaris < minCash)
        {
            return;
        }

        // Máximo 1 unidad de combate por ciclo (o 2 en Emperador tras 4 min)
        int maxToQueue = (_difficulty == Difficulty.Emperador && session.ElapsedSeconds >= 240.0) ? 2 : 1;
        int queued = 0;

        // Pesados primero si están disponibles y hay economía
        if (queued < maxToQueue && owned.Contains(BuildingType.HeavyFactory) && faction.HeavyQueue.Count < 1 &&
            (myUnits.Count % 2 == 0 || !owned.Contains(BuildingType.Barracks)))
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

            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned) && session.QueueUnit(_team, pick).Success)
            {
                queued++;
            }
        }

        // Vehículos ligeros
        if (queued < maxToQueue && owned.Contains(BuildingType.LightFactory) && faction.LightQueue.Count < 1 &&
            myUnits.Count % 3 != 1)
        {
            UnitType scout = faction.House == HouseId.Ordos ? UnitType.StealthRaider : UnitType.Trike;
            UnitType pick = myUnits.Count % 3 == 0 ? UnitType.Quad : scout;
            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned) && session.QueueUnit(_team, pick).Success)
            {
                queued++;
            }
        }

        // Infantería
        if (queued < maxToQueue && owned.Contains(BuildingType.Barracks) && faction.InfantryQueue.Count < 1)
        {
            UnitType pick = faction.House == HouseId.Atreides && owned.Contains(BuildingType.Outpost) && myUnits.Count(u => u.Type == UnitType.Fremen) < 2
                ? UnitType.Fremen
                : (myUnits.Count % 2 == 0 ? UnitType.Trooper : UnitType.LightInfantry);
            if (HouseCatalog.CanBuildUnit(pick, faction.House, owned) && session.QueueUnit(_team, pick).Success)
            {
                queued++;
            }
        }

        if (queued > 0)
        {
            _trainCooldown = _difficulty switch
            {
                Difficulty.Iniciado => 16.0,
                Difficulty.Comandante => 10.5,
                _ => 6.5
            };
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

        int baseSend = _difficulty switch
        {
            Difficulty.Iniciado => 3,
            Difficulty.Comandante => 4,
            _ => 5
        };
        int maxAllowed = Math.Max(baseSend - 1, (int)Math.Ceiling(attackers.Count * 0.60));
        int sendCount = _waveNumber == 0
            ? Math.Min(baseSend, maxAllowed)
            : Math.Min(baseSend + _waveNumber, maxAllowed);
        _waveNumber++;
        foreach (var unit in attackers.Take(sendCount))
        {
            unit.Order = UnitOrder.AttackMove;
            unit.TargetPos = targetPos.Value;
            unit.TargetUnitId = 0;
            unit.TargetBuildingId = 0;
        }
    }
}
