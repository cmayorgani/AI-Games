using System;
using System.Collections.Generic;
using System.Linq;

namespace Dune2000.Simulation;

public static class HouseCatalog
{
    public static readonly IReadOnlyList<HouseDef> Houses = new List<HouseDef>
    {
        new(
            HouseId.Atreides,
            "Casa Atreides",
            "Atreides",
            "No hay miedo: el honor guía la especia.",
            "Estrategas nobles de Caladan. Dominan la precisión, el sigilo Fremen y el devastador haz sónico.",
            "#2563EB",
            "#38BDF8",
            "Sonic Tank (haz penetrante con fuego amigo real)",
            "Fremen Squad + Ornithopter Airstrike",
            "Fremen en Cuartel, ataque aéreo Ornitóptero y Sonic Tank en Ix.",
            UnitType.SonicTank,
            UnitType.Trike,
            SuperweaponType.FremenSquad,
            HasOrnithopterAirstrike: true,
            HasFremenBarracksUnit: true),
        new(
            HouseId.Harkonnen,
            "Casa Harkonnen",
            "Harkonnen",
            "La brutalidad es la única ley de Arrakis.",
            "Señores industriales de Giedi Prime. Confían en blindaje extremo, plasma pesado y misiles balísticos.",
            "#DC2626",
            "#F97316",
            "Devastator Tank (doble plasma + autodestrucción)",
            "Death Hand Missile (dispersión balística real)",
            "Blindaje superior (+10 % HP en tanques), Devastator y Death Hand.",
            UnitType.Devastator,
            UnitType.Trike,
            SuperweaponType.DeathHandMissile,
            HasOrnithopterAirstrike: false,
            HasFremenBarracksUnit: false),
        new(
            HouseId.Ordos,
            "Casa Ordos",
            "Ordos",
            "El subterfugio vence donde la fuerza cae.",
            "Mercaderes astutos de Sigma Draconis. Usan velocidad, sigilo, gas nervioso y sabotaje quirúrgico.",
            "#16A34A",
            "#4ADE80",
            "Deviator (convierte vehículos enemigos temporalmente)",
            "Saboteur (destruye edificios enemigos al instante)",
            "Stealth Raider en lugar de Trike, Deviator en Ix y Saboteur en Palacio.",
            UnitType.Deviator,
            UnitType.StealthRaider,
            SuperweaponType.SaboteurDrop,
            HasOrnithopterAirstrike: false,
            HasFremenBarracksUnit: false)
    };

    public static readonly IReadOnlyDictionary<HouseId, HouseDef> HousesById =
        Houses.ToDictionary(h => h.Id);

    public static readonly IReadOnlyList<BuildingDef> Buildings = new List<BuildingDef>
    {
        new(BuildingType.ConstructionYard, "Centro de Construcción", "Yard", "Base principal de obras. Puede desplegarse desde un MCV.", 3, 2, 0, 1400, +25, 1.0, 7.0, 500, 0, 0, 0, ProjectileType.Bullet, Array.Empty<BuildingType>()),
        new(BuildingType.ConcreteSlab, "Losas de Hormigón", "Losa", "Prepara roca 2×2: edificios nacen al 100 % HP sin erosión.", 2, 2, 20, 120, 0, 1.5, 2.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.ConstructionYard }),
        new(BuildingType.WindTrap, "Trampa de Viento", "Energía", "Genera +100 energía. Sin suficiente energía cae el radar y las torretas.", 2, 2, 300, 480, +100, 9.0, 5.0, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.ConstructionYard }),
        new(BuildingType.Refinery, "Refinería de Especia", "Refinería", "Almacena +1000 Solaris y entrega 1 Cosechadora gratis.", 3, 2, 400, 760, -40, 16.0, 6.0, 1000, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.WindTrap }),
        new(BuildingType.SpiceSilo, "Silo de Especia", "Silo", "Amplía la capacidad de almacenamiento en +1500 Solaris.", 2, 2, 150, 380, -10, 6.5, 4.5, 1500, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Refinery }),
        new(BuildingType.Barracks, "Cuartel", "Cuartel", "Entrena infantería ligera, troopers, ingenieros y Fremen.", 2, 2, 300, 540, -20, 12.0, 5.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.WindTrap }),
        new(BuildingType.LightFactory, "Fábrica Ligera", "Fáb. Ligera", "Construye Trikes, Stealth Raiders y Quads.", 2, 2, 400, 600, -25, 14.0, 5.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Refinery }),
        new(BuildingType.HeavyFactory, "Fábrica Pesada", "Fáb. Pesada", "Construye cosechadoras, tanques, MCV y unidades de Casa.", 3, 2, 600, 860, -35, 20.0, 6.0, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.LightFactory }),
        new(BuildingType.Outpost, "Puesto Avanzado (Radar)", "Radar", "Activa el minimapa radar mientras no exista déficit de energía.", 2, 2, 400, 620, -50, 14.0, 9.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Barracks }),
        new(BuildingType.GunTurret, "Torreta de Cañón", "Cañón", "Defensa económica rápida contra infantería y blindaje ligero.", 1, 1, 150, 420, -15, 7.5, 6.5, 0, 5.5, 22, 0.9, ProjectileType.CannonShell, new[] { BuildingType.Barracks }, IsTurret: true, IsDefenseOnly: true),
        new(BuildingType.RocketTurret, "Torreta de Misiles", "Misiles", "Defensa de largo alcance contra blindados pesados y aire.", 1, 1, 250, 500, -30, 10.5, 8.5, 0, 8.0, 44, 1.85, ProjectileType.Rocket, new[] { BuildingType.Outpost }, IsTurret: true, IsDefenseOnly: true),
        new(BuildingType.RepairPad, "Plataforma de Reparación", "Reparación", "Repara automáticamente vehículos aliados estacionados o cercanos.", 3, 2, 700, 720, -30, 14.0, 5.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.HeavyFactory }),
        new(BuildingType.HighTechFactory, "Fábrica de Alta Tecnología", "Alta Tec.", "Produce Carryalls y habilita el ataque aéreo Ornitóptero (Atreides).", 3, 2, 800, 780, -45, 18.0, 6.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Outpost, BuildingType.LightFactory }),
        new(BuildingType.Starport, "Puerto Espacial CHOAM", "Starport", "Compra directa de refuerzos con entrega aérea por Carryall.", 3, 3, 1200, 1050, -50, 22.0, 7.0, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Outpost, BuildingType.HeavyFactory }),
        new(BuildingType.IxResearchCenter, "Centro de Investigación Ix", "Ix", "Desbloquea Sonic Tank, Devastator o Deviator según tu Casa.", 2, 2, 900, 700, -60, 20.0, 6.5, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.Outpost, BuildingType.HeavyFactory }),
        new(BuildingType.Palace, "Palacio de la Casa", "Palacio", "Carga la superarma o unidad de élite de tu Gran Casa.", 3, 3, 1500, 1250, -80, 28.0, 8.0, 0, 0, 0, 0, ProjectileType.Bullet, new[] { BuildingType.IxResearchCenter, BuildingType.HighTechFactory })
    };

    public static readonly IReadOnlyDictionary<BuildingType, BuildingDef> BuildingsByType =
        Buildings.ToDictionary(b => b.Type);

    public static readonly IReadOnlyList<UnitDef> Units = new List<UnitDef>
    {
        new(UnitType.LightInfantry, "Infantería Ligera", "Infantería", "Barata, ideal para explorar y contener tropas.", UnitCategory.Infantry, 60, 65, 2.05, 5.0, 3.6, 8, 0.55, 0, ProjectileType.Bullet, 4.2, BuildingType.Barracks, Array.Empty<BuildingType>(), AvailableInStarport: true, StarportBasePrice: 55),
        new(UnitType.Trooper, "Trooper Lanzamisiles", "Trooper", "Infantería antitanque con buen alcance.", UnitCategory.Infantry, 110, 85, 1.8, 5.5, 5.0, 20, 1.35, 0.3, ProjectileType.Rocket, 6.0, BuildingType.Barracks, Array.Empty<BuildingType>(), AvailableInStarport: true, StarportBasePrice: 100),
        new(UnitType.Engineer, "Ingeniero", "Ingeniero", "Captura edificios enemigos entrando en contacto.", UnitCategory.Infantry, 300, 60, 1.85, 4.5, 0.9, 0, 1.0, 0, ProjectileType.Bullet, 8.5, BuildingType.Barracks, new[] { BuildingType.Outpost }, CanCapture: true),
        new(UnitType.Fremen, "Fremen de Arrakis", "Fremen", "Élite sigilosa de Atreides con gran cadencia.", UnitCategory.Infantry, 220, 135, 2.35, 6.8, 5.4, 24, 0.85, 0.25, ProjectileType.Bullet, 7.5, BuildingType.Barracks, new[] { BuildingType.Outpost }, HouseOnly: HouseId.Atreides, IsStealth: true),
        new(UnitType.Saboteur, "Saboteador Ordos", "Saboteador", "Sigiloso: destruye un edificio enemigo al instante.", UnitCategory.Infantry, 350, 75, 2.85, 6.2, 0.95, 0, 1.0, 0, ProjectileType.Bullet, 9.0, BuildingType.Palace, new[] { BuildingType.Palace }, HouseOnly: HouseId.Ordos, IsStealth: true, CanSabotage: true),

        new(UnitType.Harvester, "Cosechadora de Especia", "Cosechadora", "Recoge especia automáticamente y la lleva a Refinería.", UnitCategory.Vehicle, 600, 420, 1.55, 5.2, 0, 0, 0, 0, ProjectileType.Bullet, 13.5, BuildingType.HeavyFactory, new[] { BuildingType.Refinery }, MaxCargo: 700, AvailableInStarport: true, StarportBasePrice: 540),
        new(UnitType.Trike, "Trike de Exploración", "Trike", "Vehículo rápido anti-infantería y explorador.", UnitCategory.Vehicle, 180, 130, 3.9, 7.0, 4.1, 11, 0.45, 0, ProjectileType.Bullet, 6.5, BuildingType.LightFactory, Array.Empty<BuildingType>(), AvailableInStarport: true, StarportBasePrice: 165),
        new(UnitType.StealthRaider, "Raider Sigiloso", "Raider", "Explorador veloz con camuflaje exclusivo de Ordos.", UnitCategory.Vehicle, 220, 145, 4.35, 7.5, 4.4, 13, 0.42, 0, ProjectileType.Bullet, 7.0, BuildingType.LightFactory, Array.Empty<BuildingType>(), HouseOnly: HouseId.Ordos, IsStealth: true, AvailableInStarport: true, StarportBasePrice: 205),
        new(UnitType.Quad, "Quad de Asalto", "Quad", "Vehículo ligero con misiles ligeros contra blindados.", UnitCategory.Vehicle, 280, 200, 3.25, 6.4, 5.0, 20, 0.95, 0.2, ProjectileType.Rocket, 8.5, BuildingType.LightFactory, Array.Empty<BuildingType>(), AvailableInStarport: true, StarportBasePrice: 260),

        new(UnitType.CombatTank, "Tanque de Combate", "Combat Tank", "Espina dorsal blindada de toda fuerza de ataque.", UnitCategory.Vehicle, 450, 340, 2.35, 6.0, 5.3, 34, 1.15, 0.25, ProjectileType.CannonShell, 11.5, BuildingType.HeavyFactory, Array.Empty<BuildingType>(), AvailableInStarport: true, StarportBasePrice: 420),
        new(UnitType.SiegeTank, "Tanque de Asedio", "Siege Tank", "Artillería de área devastadora contra grupos y muros.", UnitCategory.Vehicle, 650, 390, 1.75, 6.8, 7.4, 56, 2.25, 1.35, ProjectileType.CannonShell, 14.5, BuildingType.HeavyFactory, new[] { BuildingType.Outpost }, AvailableInStarport: true, StarportBasePrice: 600),
        new(UnitType.MissileTank, "Tanque Lanzamisiles", "Missile Tank", "Largo alcance de cohetes contra blindados y torretas.", UnitCategory.Vehicle, 700, 290, 2.0, 7.2, 8.2, 48, 2.0, 0.8, ProjectileType.Rocket, 15.0, BuildingType.HeavyFactory, new[] { BuildingType.Outpost }, AvailableInStarport: true, StarportBasePrice: 640),

        new(UnitType.SonicTank, "Sonic Tank", "Sonic Tank", "Haz sónico penetrante en línea recta (fuego amigo real).", UnitCategory.Vehicle, 900, 380, 2.05, 6.8, 6.8, 62, 2.15, 0.45, ProjectileType.SonicBeam, 17.0, BuildingType.HeavyFactory, new[] { BuildingType.IxResearchCenter }, HouseOnly: HouseId.Atreides, FriendlyFireLine: true),
        new(UnitType.Devastator, "Devastator Tank", "Devastator", "Doble plasma Harkonnen con autodestrucción de área.", UnitCategory.Vehicle, 1100, 620, 1.45, 6.5, 6.1, 86, 2.3, 0.9, ProjectileType.Plasma, 19.5, BuildingType.HeavyFactory, new[] { BuildingType.IxResearchCenter }, HouseOnly: HouseId.Harkonnen, CanSelfDestruct: true),
        new(UnitType.Deviator, "Deviator Ordos", "Deviator", "Gas nervioso que convierte temporalmente vehículos enemigos.", UnitCategory.Vehicle, 850, 300, 2.2, 7.0, 7.2, 10, 2.8, 0.8, ProjectileType.DeviatorGas, 16.5, BuildingType.HeavyFactory, new[] { BuildingType.IxResearchCenter }, HouseOnly: HouseId.Ordos, AppliesDeviation: true),

        new(UnitType.Mcv, "Vehículo MCV", "MCV", "Se despliega en un nuevo Centro de Construcción sobre roca.", UnitCategory.Vehicle, 1200, 520, 1.4, 5.5, 0, 0, 0, 0, ProjectileType.Bullet, 18.0, BuildingType.HeavyFactory, new[] { BuildingType.RepairPad }, CanDeployMcv: true, AvailableInStarport: true, StarportBasePrice: 1100),
        new(UnitType.Carryall, "Carryall", "Carryall", "Transporte aéreo: rescata cosechadoras y entrega Starport.", UnitCategory.Air, 650, 300, 6.4, 7.5, 0, 0, 0, 0, ProjectileType.Bullet, 12.0, BuildingType.HighTechFactory, Array.Empty<BuildingType>(), IsAircraft: true),
        new(UnitType.Ornithopter, "Ornitóptero de Ataque", "Ornitóptero", "Apoyo aéreo Atreides con bombardeo de cohetes.", UnitCategory.Air, 0, 240, 7.4, 8.5, 5.5, 68, 0.65, 1.4, ProjectileType.Rocket, 1.0, BuildingType.HighTechFactory, Array.Empty<BuildingType>(), HouseOnly: HouseId.Atreides, IsAircraft: true)
    };

    public static readonly IReadOnlyDictionary<UnitType, UnitDef> UnitsByType =
        Units.ToDictionary(u => u.Type);

    public static bool CanBuildBuilding(BuildingType type, IEnumerable<BuildingType> ownedBuildings)
    {
        if (!BuildingsByType.TryGetValue(type, out var def))
        {
            return false;
        }

        if (type == BuildingType.ConstructionYard)
        {
            return false;
        }

        var owned = ownedBuildings as ISet<BuildingType> ?? ownedBuildings.ToHashSet();
        return def.RequiredBuildings.All(owned.Contains);
    }

    public static bool CanBuildUnit(UnitType type, HouseId house, IEnumerable<BuildingType> ownedBuildings)
    {
        if (!UnitsByType.TryGetValue(type, out var def))
        {
            return false;
        }

        if (type == UnitType.Ornithopter || type == UnitType.Saboteur)
        {
            return false;
        }

        if (house == HouseId.Ordos && type == UnitType.Trike)
        {
            return false;
        }

        if (def.HouseOnly.HasValue && def.HouseOnly.Value != house)
        {
            return false;
        }

        var owned = ownedBuildings as ISet<BuildingType> ?? ownedBuildings.ToHashSet();
        if (!owned.Contains(def.ProducerBuilding))
        {
            return false;
        }

        return def.ExtraRequirements.All(owned.Contains);
    }

    public static int GetAdjustedMaxHp(UnitType type, HouseId house)
    {
        var def = UnitsByType[type];
        if (house == HouseId.Harkonnen && def.Category == UnitCategory.Vehicle && type != UnitType.Harvester && type != UnitType.Mcv)
        {
            return (int)Math.Round(def.MaxHp * 1.1);
        }

        return def.MaxHp;
    }

    public static IReadOnlyList<UnitDef> GetStarportCatalog(HouseId house) =>
        Units.Where(u => u.AvailableInStarport &&
                         (!u.HouseOnly.HasValue || u.HouseOnly.Value == house) &&
                         !(house == HouseId.Ordos && u.Type == UnitType.Trike))
            .ToList();
}
