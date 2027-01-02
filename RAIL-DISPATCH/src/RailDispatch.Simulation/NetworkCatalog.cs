using System;
using System.Collections.Generic;
using System.Linq;

namespace RailDispatch.Simulation;

public static class NetworkCatalog
{
    public static readonly IReadOnlyList<NetworkDefinition> Networks = new List<NetworkDefinition>
    {
        BuildValleVerde(),
        BuildCruceDelRio(),
        BuildTunelSierra(),
        BuildNodoIndustrial(),
        BuildDeltaFerroviario(),
        BuildCorredorNorte(),
        BuildCordilleraAzul(),
        BuildGranMetropoli()
    };

    public static NetworkDefinition GetById(string? id)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            var found = Networks.FirstOrDefault(n => n.Id == id);
            if (found != null) return found;
        }
        return Networks[0];
    }

    public static int GetIndexById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return 0;
        for (int i = 0; i < Networks.Count; i++)
        {
            if (Networks[i].Id == id) return i;
        }
        return 0;
    }

    private static RailNode Portal(string id, string name, double x, double y, bool entry, bool exit) => new()
    {
        Id = id,
        Name = name,
        Kind = NodeKind.Portal,
        Pos = new Vec2(x, y),
        ColorHex = "#64748B",
        IsEntryPortal = entry,
        IsExitPortal = exit
    };

    private static RailNode Station(string id, string name, double x, double y, string colorHex, int platforms = 2, bool small = false, double dwell = 4.2, int waiting = 3) => new()
    {
        Id = id,
        Name = name,
        Kind = NodeKind.Station,
        Pos = new Vec2(x, y),
        ColorHex = colorHex,
        Platforms = platforms,
        IsSmallStop = small,
        DefaultDwellSeconds = dwell,
        WaitingPassengers = waiting,
        MaxPassengers = 6
    };

    private static RailNode Junction(string id, string name, double x, double y, int activeBranch = 0) => new()
    {
        Id = id,
        Name = name,
        Kind = NodeKind.Junction,
        Pos = new Vec2(x, y),
        ColorHex = "#F59E0B",
        ActiveBranchIndex = activeBranch
    };

    private static RailTrack Track(
        string id,
        RailNode from,
        RailNode to,
        double speedLimit = 110,
        bool bridge = false,
        bool tunnel = false,
        bool doubleTrack = false,
        bool bypass = false,
        bool locked = false,
        string label = "",
        params (double X, double Y)[] midPoints)
    {
        var pts = new List<Vec2> { from.Pos };
        foreach (var (mx, my) in midPoints)
        {
            pts.Add(new Vec2(mx, my));
        }
        pts.Add(to.Pos);
        var tr = new RailTrack
        {
            Id = id,
            FromNodeId = from.Id,
            ToNodeId = to.Id,
            SpeedLimit = speedLimit,
            IsBridge = bridge,
            IsTunnel = tunnel,
            IsDoubleTrack = doubleTrack,
            IsBypass = bypass,
            UnlockedByUpgrade = locked,
            IsUnlocked = !locked,
            Label = label,
            ControlPoints = pts
        };
        tr.RebuildGeometry();
        return tr;
    }

    private static RailSignal Sig(string id, string nodeId, string approachTrackId, string protectedTrackId, bool auto = false, SignalAspect aspect = SignalAspect.Green) => new()
    {
        Id = id,
        NodeId = nodeId,
        ApproachTrackId = approachTrackId,
        ProtectedTrackId = protectedTrackId,
        IsAutomatic = auto,
        Aspect = aspect
    };

    private static TimetableEntry Run(string id, string callsign, TrainType type, string entry, string exit, double spawn, double target, int bonus, params string[] stops) => new()
    {
        Id = id,
        Callsign = callsign,
        Type = type,
        EntryPortalId = entry,
        ExitPortalId = exit,
        SpawnTime = spawn,
        TargetArrivalTime = target,
        RewardBonus = bonus,
        StopStationIds = stops.ToList()
    };

    // 1. Valle Verde — Simple 2-station single line with passing loop & unlockable express siding
    private static NetworkDefinition BuildValleVerde()
    {
        var pW = Portal("pw", "Oeste", 60, 450, true, false);
        var j1 = Junction("j1", "Aguja Oeste", 360, 450);
        var sA = Station("sa", "Est. Alameda", 660, 450, "#2563EB", 2, false, 4.0, 4);
        var sB = Station("sb", "San Martín", 990, 310, "#10B981", 1, true, 3.6, 3);
        var j2 = Junction("j2", "Aguja Este", 1250, 450);
        var pE = Portal("pe", "Este", 1540, 450, false, true);

        var t1 = Track("t1", pW, j1, 115, doubleTrack: true, label: "Acceso Oeste");
        var tMain = Track("t_main", j1, sA, 105, label: "Vía Principal");
        var tMain2 = Track("t_main2", sA, j2, 110, label: "Recta Central");
        var tLoop1 = Track("t_loop1", j1, sB, 98, bypass: true, label: "Ramal Norte", midPoints: (540, 315));
        var tLoop2 = Track("t_loop2", sB, j2, 98, bypass: true, label: "Bajada Este", midPoints: (1140, 330));
        var tBypass = Track("t_bypass", j1, j2, 145, bypass: true, locked: true, doubleTrack: true, label: "Bypass Sur", midPoints: [(610, 620), (1000, 620)]);
        var tExit = Track("t_exit", j2, pE, 125, doubleTrack: true, label: "Salida Este");

        var net = new NetworkDefinition
        {
            Id = "valle_verde",
            Name = "Valle Verde",
            Region = "Sector 1 · Llanura Central",
            Subtitle = "Línea principal con bucle de adelantamiento norte y bypass sur desbloqueable.",
            DifficultyStars = 1,
            StartingCredits = 300,
            TargetDeliveries = 7,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 220,
            Nodes = new() { pW, j1, sA, sB, j2, pE },
            Tracks = new() { t1, tMain, tMain2, tLoop1, tLoop2, tBypass, tExit },
            Signals = new()
            {
                Sig("sig_j1_m", "j1", "t1", "t_main", auto: false),
                Sig("sig_j2_m", "j2", "t_main2", "t_exit", auto: false),
                Sig("sig_j2_l", "j2", "t_loop2", "t_exit", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "CER-101", TrainType.Commuter, "pw", "pe", 1.5, 29, 40, "sa"),
                Run("r2", "CRG-201", TrainType.Freight, "pw", "pe", 11.0, 50, 60),
                Run("r3", "EXP-301", TrainType.Express, "pw", "pe", 22.0, 42, 95),
                Run("r4", "CER-102", TrainType.Commuter, "pw", "pe", 33.0, 61, 45, "sa"),
                Run("r5", "CRG-202", TrainType.Freight, "pw", "pe", 44.0, 82, 65),
                Run("r6", "EXP-302", TrainType.Express, "pw", "pe", 55.0, 74, 100),
                Run("r7", "CER-103", TrainType.Commuter, "pw", "pe", 66.0, 93, 45, "sa"),
                Run("r8", "EXP-303", TrainType.Express, "pw", "pe", 78.0, 98, 110)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 36,
                        Points = new() { new(1410, 0), new(1380, 260), new(1430, 560), new(1390, 900) }
                    }
                },
                Ridges = new()
                {
                    new RidgeFeature { Center = new(780, 140), RadiusX = 240, RadiusY = 85, AngleRad = -0.08, Elevation = 0.7 },
                    new RidgeFeature { Center = new(340, 760), RadiusX = 180, RadiusY = 75, AngleRad = 0.14, Elevation = 0.6 }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(660, 465), Radius = 78, Label = "Alameda" },
                    new CityFeature { Center = new(990, 295), Radius = 58, Label = "San Martín" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(240, 220), Radius = 105, Seed = 11 },
                    new ForestFeature { Center = new(1260, 730), Radius = 115, Seed = 23 },
                    new ForestFeature { Center = new(820, 770), Radius = 85, Seed = 37 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 2. Cruce del Río — Steel truss bridge over a wide meandering river with 3 stations
    private static NetworkDefinition BuildCruceDelRio()
    {
        var pW = Portal("pw", "Poniente", 60, 480, true, false);
        var sR = Station("sr", "Ribera Oeste", 300, 480, "#2563EB", 2, false, 4.0, 4);
        var j1 = Junction("j1", "Desvío Puente", 520, 480);
        var sN = Station("sn", "Puerto Norte", 820, 260, "#0891B2", 2, false, 4.2, 5);
        var sS = Station("ss", "Astillero Sur", 840, 680, "#D97706", 1, true, 3.8, 3);
        var j2 = Junction("j2", "Empalme Este", 1160, 480);
        var pE = Portal("pe", "Levante", 1540, 480, false, true);

        var t1 = Track("t1", pW, sR, 110, label: "Ribera");
        var t2 = Track("t2", sR, j1, 108, label: "Acceso");
        var tN1 = Track("tn1", j1, sN, 92, bridge: true, label: "Puente Norte", midPoints: (640, 310));
        var tN2 = Track("tn2", sN, j2, 105, label: "Corredor Norte", midPoints: (1020, 300));
        var tS1 = Track("ts1", j1, sS, 84, bridge: true, label: "Puente Carga", midPoints: (650, 640));
        var tS2 = Track("ts2", sS, j2, 95, label: "Ramal Sur", midPoints: (1030, 640));
        var tCenter = Track("t_center", j1, j2, 138, bridge: true, locked: true, doubleTrack: true, label: "Viaducto Rápido", midPoints: (840, 470));
        var tOut = Track("t_out", j2, pE, 125, doubleTrack: true, label: "Salida Levante");

        var net = new NetworkDefinition
        {
            Id = "cruce_del_rio",
            Name = "Cruce del Río",
            Region = "Sector 2 · Cuenca Fluvial",
            Subtitle = "Dos puentes de celosía metálica sobre el río Bravo y viaducto rápido desbloqueable.",
            DifficultyStars = 2,
            StartingCredits = 340,
            TargetDeliveries = 8,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_center",
            BypassCost = 260,
            Nodes = new() { pW, sR, j1, sN, sS, j2, pE },
            Tracks = new() { t1, t2, tN1, tN2, tS1, tS2, tCenter, tOut },
            Signals = new()
            {
                Sig("sig_j1", "j1", "t2", "tn1", auto: false),
                Sig("sig_j2_n", "j2", "tn2", "t_out", auto: false),
                Sig("sig_j2_s", "j2", "ts2", "t_out", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "CER-111", TrainType.Commuter, "pw", "pe", 1.0, 34, 45, "sr", "sn"),
                Run("r2", "CRG-211", TrainType.Freight, "pw", "pe", 9.0, 56, 70),
                Run("r3", "EXP-311", TrainType.Express, "pw", "pe", 20.0, 42, 105),
                Run("r4", "CER-112", TrainType.Commuter, "pw", "pe", 29.0, 62, 50, "sr", "ss"),
                Run("r5", "CRG-212", TrainType.Freight, "pw", "pe", 40.0, 86, 75),
                Run("r6", "EXP-312", TrainType.Express, "pw", "pe", 50.0, 72, 110),
                Run("r7", "CER-113", TrainType.Commuter, "pw", "pe", 61.0, 94, 50, "sn"),
                Run("r8", "EXP-313", TrainType.Express, "pw", "pe", 72.0, 93, 120),
                Run("r9", "CRG-213", TrainType.Freight, "pw", "pe", 82.0, 126, 80)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 78,
                        Points = new() { new(680, 0), new(645, 230), new(705, 470), new(640, 720), new(690, 900) }
                    }
                },
                Ridges = new()
                {
                    new RidgeFeature { Center = new(1320, 160), RadiusX = 210, RadiusY = 80, AngleRad = 0.2, Elevation = 0.75 },
                    new RidgeFeature { Center = new(1280, 780), RadiusX = 200, RadiusY = 75, AngleRad = -0.15, Elevation = 0.65 }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(300, 480), Radius = 72, Label = "Ribera" },
                    new CityFeature { Center = new(820, 260), Radius = 68, Label = "Puerto Norte" },
                    new CityFeature { Center = new(840, 680), Radius = 60, Label = "Astillero" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(240, 190), Radius = 110, Seed = 41 },
                    new ForestFeature { Center = new(290, 760), Radius = 115, Seed = 53 },
                    new ForestFeature { Center = new(1150, 180), Radius = 80, Seed = 67 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 3. Túnel de Sierra — Mountain ridge tunnel straight through vs scenic valley loop
    private static NetworkDefinition BuildTunelSierra()
    {
        var pNW = Portal("pnw", "Valle Alto", 60, 320, true, false);
        var pSW = Portal("psw", "Cantera Sur", 60, 660, true, false);
        var jW = Junction("jw", "Boca Oeste", 360, 480);
        var sV = Station("sv", "Vega Baja", 790, 690, "#10B981", 2, false, 4.4, 4);
        var sC = Station("sc", "Cumbre", 820, 260, "#DC2626", 1, true, 3.6, 3);
        var jE = Junction("je", "Boca Este", 1230, 480);
        var sE = Station("se", "Mirador", 1410, 480, "#2563EB", 2, false, 3.8, 3);
        var pE = Portal("pe", "Costa Este", 1550, 480, false, true);

        var tNW = Track("tnw", pNW, jW, 110, label: "Descenso Norte", midPoints: (200, 355));
        var tSW = Track("tsw", pSW, jW, 92, label: "Rampa Cantera", midPoints: (210, 625));
        var tTunnel = Track("t_tunnel", jW, jE, 140, tunnel: true, doubleTrack: true, label: "Túnel de Sierra", midPoints: [(650, 455), (960, 455)]);
        var tLow1 = Track("t_low1", jW, sV, 95, label: "Circuito Sur", midPoints: (540, 650));
        var tLow2 = Track("t_low2", sV, jE, 98, label: "Subida Este", midPoints: (1060, 655));
        var tHigh1 = Track("t_high1", jW, sC, 115, bypass: true, locked: true, label: "Paso Alto O", midPoints: (560, 270));
        var tHigh2 = Track("t_high2", sC, jE, 115, bypass: true, locked: false, label: "Paso Alto E", midPoints: (1060, 275));
        var tMid = Track("t_mid", jE, sE, 108, label: "Andén Mirador");
        var tOut = Track("t_out", sE, pE, 120, label: "Salida Costa");

        // Keep tHigh2 also locked until tHigh1 unlocked OR just make tHigh1 unlockable bypass loop:
        tHigh2.IsUnlocked = true;

        var net = new NetworkDefinition
        {
            Id = "tunel_sierra",
            Name = "Túnel de Sierra",
            Region = "Sector 3 · Paso Montañoso",
            Subtitle = "Dos entradas convergen antes del gran túnel central y el valle sur.",
            DifficultyStars = 2,
            StartingCredits = 360,
            TargetDeliveries = 9,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_high1",
            BypassCost = 240,
            Nodes = new() { pNW, pSW, jW, sV, sC, jE, sE, pE },
            Tracks = new() { tNW, tSW, tTunnel, tLow1, tLow2, tHigh1, tHigh2, tMid, tOut },
            Signals = new()
            {
                Sig("sig_nw", "jw", "tnw", "t_tunnel", auto: false),
                Sig("sig_sw", "jw", "tsw", "t_tunnel", auto: false),
                Sig("sig_je_tun", "je", "t_tunnel", "t_mid", auto: false),
                Sig("sig_je_low", "je", "t_low2", "t_mid", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "EXP-321", TrainType.Express, "pnw", "pe", 1.0, 24, 105),
                Run("r2", "CRG-221", TrainType.Freight, "psw", "pe", 6.0, 56, 75),
                Run("r3", "CER-121", TrainType.Commuter, "pnw", "pe", 15.0, 48, 50, "sv", "se"),
                Run("r4", "EXP-322", TrainType.Express, "pnw", "pe", 26.0, 49, 110),
                Run("r5", "CRG-222", TrainType.Freight, "psw", "pe", 32.0, 82, 75),
                Run("r6", "CER-122", TrainType.Commuter, "pnw", "pe", 44.0, 77, 50, "sv"),
                Run("r7", "EXP-323", TrainType.Express, "pnw", "pe", 56.0, 79, 115),
                Run("r8", "CER-123", TrainType.Commuter, "psw", "pe", 66.0, 99, 55, "se"),
                Run("r9", "CRG-223", TrainType.Freight, "psw", "pe", 74.0, 122, 85),
                Run("r10", "EXP-324", TrainType.Express, "pnw", "pe", 84.0, 108, 120)
            },
            Terrain = new NetworkTerrain
            {
                Ridges = new()
                {
                    new RidgeFeature { Center = new(800, 455), RadiusX = 240, RadiusY = 128, AngleRad = 0.04, Elevation = 1.0 },
                    new RidgeFeature { Center = new(610, 415), RadiusX = 120, RadiusY = 90, AngleRad = -0.25, Elevation = 0.85 },
                    new RidgeFeature { Center = new(995, 430), RadiusX = 130, RadiusY = 88, AngleRad = 0.22, Elevation = 0.82 }
                },
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 30,
                        Points = new() { new(0, 820), new(420, 790), new(980, 825), new(1600, 790) }
                    }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(790, 695), Radius = 66, Label = "Vega Baja" },
                    new CityFeature { Center = new(1410, 495), Radius = 58, Label = "Mirador" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(240, 160), Radius = 120, Seed = 71 },
                    new ForestFeature { Center = new(1260, 180), Radius = 110, Seed = 89 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 4. Nodo Industrial — Freight yard siding & heavy commuter traffic, 4 stations
    private static NetworkDefinition BuildNodoIndustrial()
    {
        var pNW = Portal("pnw", "Acero Norte", 60, 260, true, false);
        var pSW = Portal("psw", "Carbón Sur", 60, 640, true, false);
        var sF = Station("sf", "Fundición", 310, 640, "#D97706", 2, true, 4.5, 2);
        var j1 = Junction("j1", "Patio Oeste", 520, 430);
        var sM = Station("sm", "Central Obrera", 820, 260, "#2563EB", 2, false, 4.2, 5);
        var sI = Station("si", "Logística", 840, 560, "#7C3AED", 2, false, 4.0, 4);
        var j2 = Junction("j2", "Patio Este", 1140, 430);
        var sP = Station("sp", "Puerto Carga", 1360, 600, "#0D9488", 2, false, 4.2, 4);
        var pNE = Portal("pne", "Exprés Este", 1540, 260, false, true);
        var pSE = Portal("pse", "Muelle Sur", 1540, 640, false, true);

        var tNW = Track("tnw", pNW, j1, 118, label: "Línea Norte", midPoints: (290, 320));
        var tSW1 = Track("tsw1", pSW, sF, 88, label: "Mina");
        var tSW2 = Track("tsw2", sF, j1, 88, label: "Subida Patio", midPoints: (430, 560));
        var tUp1 = Track("tup1", j1, sM, 115, label: "Vía Pasajeros", midPoints: (660, 290));
        var tUp2 = Track("tup2", sM, j2, 115, label: "Salida Central", midPoints: (1000, 300));
        var tMid1 = Track("tmid1", j1, sI, 96, label: "Ramal Carga", midPoints: (670, 520));
        var tMid2 = Track("tmid2", sI, j2, 98, label: "Enlace Este", midPoints: (1000, 520));
        var tBypass = Track("t_bypass", j1, j2, 140, bypass: true, locked: true, doubleTrack: true, label: "Recta Exprés", midPoints: (830, 415));
        var tOutN = Track("toutn", j2, pNE, 130, doubleTrack: true, label: "Corredor NE", midPoints: (1340, 300));
        var tOutS1 = Track("touts1", j2, sP, 95, label: "Bajada Muelle", midPoints: (1250, 535));
        var tOutS2 = Track("touts2", sP, pSE, 100, label: "Dársena");

        var net = new NetworkDefinition
        {
            Id = "nodo_industrial",
            Name = "Nodo Industrial",
            Region = "Sector 4 · Cinturón Fabril",
            Subtitle = "Patio de clasificación con doble salida este y intenso tráfico de mercancías.",
            DifficultyStars = 3,
            StartingCredits = 380,
            TargetDeliveries = 10,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 280,
            Nodes = new() { pNW, pSW, sF, j1, sM, sI, j2, sP, pNE, pSE },
            Tracks = new() { tNW, tSW1, tSW2, tUp1, tUp2, tMid1, tMid2, tBypass, tOutN, tOutS1, tOutS2 },
            Signals = new()
            {
                Sig("sig_nw", "j1", "tnw", "tup1", auto: false),
                Sig("sig_sw", "j1", "tsw2", "tmid1", auto: false),
                Sig("sig_j2_u", "j2", "tup2", "toutn", auto: false),
                Sig("sig_j2_m", "j2", "tmid2", "touts1", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "CRG-231", TrainType.Freight, "psw", "pse", 1.0, 56, 75, "sf", "sp"),
                Run("r2", "EXP-331", TrainType.Express, "pnw", "pne", 7.0, 32, 115),
                Run("r3", "CER-131", TrainType.Commuter, "pnw", "pne", 15.0, 44, 50, "sm"),
                Run("r4", "CRG-232", TrainType.Freight, "psw", "pse", 22.0, 78, 80, "si", "sp"),
                Run("r5", "EXP-332", TrainType.Express, "pnw", "pne", 33.0, 57, 120),
                Run("r6", "CER-132", TrainType.Commuter, "pnw", "pne", 41.0, 70, 55, "sm"),
                Run("r7", "CRG-233", TrainType.Freight, "psw", "pne", 49.0, 102, 85, "sf"),
                Run("r8", "EXP-333", TrainType.Express, "pnw", "pne", 60.0, 84, 125),
                Run("r9", "CER-133", TrainType.Commuter, "psw", "pse", 68.0, 102, 55, "si", "sp"),
                Run("r10", "CRG-234", TrainType.Freight, "psw", "pse", 77.0, 128, 90, "sp"),
                Run("r11", "EXP-334", TrainType.Express, "pnw", "pne", 87.0, 111, 130)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 46,
                        Points = new() { new(1460, 0), new(1420, 380), new(1480, 900) }
                    }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(310, 650), Radius = 62, Label = "Fundición" },
                    new CityFeature { Center = new(820, 250), Radius = 72, Label = "Obrera" },
                    new CityFeature { Center = new(840, 565), Radius = 68, Label = "Logística" },
                    new CityFeature { Center = new(1360, 610), Radius = 64, Label = "Puerto" }
                },
                Ridges = new()
                {
                    new RidgeFeature { Center = new(610, 110), RadiusX = 190, RadiusY = 65, AngleRad = -0.05, Elevation = 0.65 }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(1160, 140), Radius = 90, Seed = 101 },
                    new ForestFeature { Center = new(1040, 780), Radius = 110, Seed = 113 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 5. Delta Ferroviario — Twin rivers, double bridges, central hub station
    private static NetworkDefinition BuildDeltaFerroviario()
    {
        var pNW = Portal("pnw", "Canal Norte", 60, 240, true, false);
        var pW = Portal("pw", "Delta Oeste", 60, 520, true, false);
        var j1 = Junction("j1", "Isla Oeste", 360, 390);
        var sN = Station("sn", "Faro Norte", 760, 210, "#0284C7", 2, false, 4.0, 4);
        var sHub = Station("shub", "Gran Delta", 800, 460, "#DC2626", 3, false, 4.2, 6);
        var sS = Station("ss", "Salinas Sur", 820, 720, "#059669", 1, true, 3.8, 3);
        var j2 = Junction("j2", "Dique Este", 1220, 460);
        var sE = Station("se", "Bahía Azul", 1400, 330, "#2563EB", 2, false, 4.0, 4);
        var pE = Portal("pe", "Litoral", 1540, 460, false, true);

        var tNW = Track("tnw", pNW, j1, 114, label: "Ribera Norte", midPoints: (205, 290));
        var tW = Track("tw", pW, j1, 108, label: "Dique Oeste", midPoints: (210, 470));
        var t1N = Track("t1n", j1, sN, 98, bridge: true, label: "Puente Faro", midPoints: (540, 240));
        var t1H = Track("t1h", j1, sHub, 102, bridge: true, doubleTrack: true, label: "Puente Central", midPoints: (580, 435));
        var t1S = Track("t1s", j1, sS, 92, bridge: true, label: "Puente Salinas", midPoints: (560, 650));
        var t2N = Track("t2n", sN, j2, 106, bridge: true, label: "Tramo Faro", midPoints: (1010, 265));
        var t2H = Track("t2h", sHub, j2, 112, bridge: true, doubleTrack: true, label: "Tramo Delta", midPoints: (1020, 460));
        var t2S = Track("t2s", sS, j2, 96, bridge: true, label: "Tramo Salinas", midPoints: (1035, 655));
        var tByp = Track("t_bypass", j1, j2, 145, bridge: true, bypass: true, locked: true, doubleTrack: true, label: "Viaducto Exprés", midPoints: [(790, 340)]);
        var tOutE1 = Track("toute1", j2, sE, 110, label: "Acceso Bahía", midPoints: (1310, 375));
        var tOutE2 = Track("toute2", sE, pE, 118, label: "Salida Litoral", midPoints: (1485, 395));
        var tOutD = Track("toutd", j2, pE, 128, doubleTrack: true, label: "Directo Litoral");

        var net = new NetworkDefinition
        {
            Id = "delta_ferroviario",
            Name = "Delta Ferroviario",
            Region = "Sector 5 · Estuario Gemelo",
            Subtitle = "Dos brazos fluviales cruzan la red hacia la estación central del Delta.",
            DifficultyStars = 3,
            StartingCredits = 400,
            TargetDeliveries = 11,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 300,
            Nodes = new() { pNW, pW, j1, sN, sHub, sS, j2, sE, pE },
            Tracks = new() { tNW, tW, t1N, t1H, t1S, t2N, t2H, t2S, tByp, tOutE1, tOutE2, tOutD },
            Signals = new()
            {
                Sig("sig_nw", "j1", "tnw", "t1h", auto: false),
                Sig("sig_w", "j1", "tw", "t1h", auto: false),
                Sig("sig_j2_n", "j2", "t2n", "toutd", auto: false),
                Sig("sig_j2_h", "j2", "t2h", "toutd", auto: false),
                Sig("sig_j2_s", "j2", "t2s", "toutd", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "EXP-341", TrainType.Express, "pnw", "pe", 1.0, 29, 120),
                Run("r2", "CER-141", TrainType.Commuter, "pw", "pe", 7.0, 41, 55, "shub", "se"),
                Run("r3", "CRG-241", TrainType.Freight, "pw", "pe", 15.0, 62, 80),
                Run("r4", "CER-142", TrainType.Commuter, "pnw", "pe", 24.0, 56, 55, "sn"),
                Run("r5", "EXP-342", TrainType.Express, "pnw", "pe", 32.0, 59, 125),
                Run("r6", "CRG-242", TrainType.Freight, "pw", "pe", 40.0, 86, 85),
                Run("r7", "CER-143", TrainType.Commuter, "pw", "pe", 50.0, 84, 55, "ss"),
                Run("r8", "EXP-343", TrainType.Express, "pnw", "pe", 59.0, 87, 125),
                Run("r9", "CER-144", TrainType.Commuter, "pnw", "pe", 68.0, 102, 55, "shub", "se"),
                Run("r10", "CRG-243", TrainType.Freight, "pw", "pe", 76.0, 122, 90),
                Run("r11", "EXP-344", TrainType.Express, "pnw", "pe", 86.0, 113, 130)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 64,
                        Points = new() { new(535, 0), new(500, 250), new(565, 520), new(520, 900) }
                    },
                    new RiverFeature
                    {
                        Width = 58,
                        Points = new() { new(1045, 0), new(1085, 290), new(1015, 580), new(1065, 900) }
                    }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(760, 210), Radius = 60, Label = "Faro" },
                    new CityFeature { Center = new(800, 460), Radius = 82, Label = "Gran Delta" },
                    new CityFeature { Center = new(820, 720), Radius = 55, Label = "Salinas" },
                    new CityFeature { Center = new(1400, 330), Radius = 62, Label = "Bahía" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(210, 730), Radius = 120, Seed = 131 },
                    new ForestFeature { Center = new(1320, 710), Radius = 115, Seed = 149 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 6. Corredor Norte — High-speed Express corridor merging with dense commuter network
    private static NetworkDefinition BuildCorredorNorte()
    {
        var pExp = Portal("pexp", "LAV Oeste", 60, 230, true, false);
        var pCom = Portal("pcom", "Metro Sur", 60, 620, true, false);
        var j1 = Junction("j1", "Bifurcación Norte", 350, 250);
        var sA = Station("sa", "Avenida Park", 410, 620, "#2563EB", 2, false, 4.0, 5);
        var sB = Station("sb", "Norte Exprés", 790, 220, "#DC2626", 2, false, 3.4, 4);
        var j2 = Junction("j2", "Nudo Central", 780, 460);
        var sC = Station("sc", "Jardines", 1040, 640, "#10B981", 2, true, 3.8, 4);
        var j3 = Junction("j3", "Aguja Terminal", 1280, 390);
        var sD = Station("sd", "Capital", 1420, 390, "#7C3AED", 3, false, 4.0, 6);
        var pE = Portal("pe", "LAV Este", 1550, 390, false, true);

        var t1 = Track("t1", pExp, j1, 148, doubleTrack: true, label: "Alta Velocidad O");
        var t2 = Track("t2", pCom, sA, 108, label: "Metro Acceso");
        var t1B = Track("t1b", j1, sB, 148, doubleTrack: true, label: "Recta Exprés");
        var t1J2 = Track("t1j2", j1, j2, 118, label: "Diagonal Centro", midPoints: (560, 365));
        var tAJ2 = Track("taj2", sA, j2, 108, label: "Sube Centro", midPoints: (600, 560));
        var tByp = Track("t_bypass", sB, j3, 152, bypass: true, locked: true, doubleTrack: true, label: "Salto LAV", midPoints: (1060, 235));
        var tBJ3 = Track("tbj3", sB, j3, 132, bridge: true, label: "Puente Exprés", midPoints: (1040, 305));
        var tJ2C = Track("tj2c", j2, sC, 98, label: "Vía Jardines", midPoints: (910, 565));
        var tJ2J3 = Track("tj2j3", j2, j3, 122, tunnel: true, label: "Túnel Central", midPoints: (1040, 415));
        var tCJ3 = Track("tcj3", sC, j3, 102, label: "Enlace Este", midPoints: (1185, 535));
        var tTerm = Track("tterm", j3, sD, 118, doubleTrack: true, label: "Llegada Capital");
        var tOut = Track("tout", sD, pE, 135, doubleTrack: true, label: "Salida LAV");

        var net = new NetworkDefinition
        {
            Id = "corredor_norte",
            Name = "Corredor Norte",
            Region = "Sector 6 · Alta Velocidad",
            Subtitle = "Separa los trenes Express (145 km/h) de Cercanías y Carga en el nudo central.",
            DifficultyStars = 4,
            StartingCredits = 420,
            TargetDeliveries = 12,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 320,
            Nodes = new() { pExp, pCom, j1, sA, sB, j2, sC, j3, sD, pE },
            Tracks = new() { t1, t2, t1B, t1J2, tAJ2, tByp, tBJ3, tJ2C, tJ2J3, tCJ3, tTerm, tOut },
            Signals = new()
            {
                Sig("sig_j1", "j1", "t1", "t1b", auto: false),
                Sig("sig_j2_1", "j2", "t1j2", "tj2j3", auto: false),
                Sig("sig_j2_a", "j2", "taj2", "tj2c", auto: false),
                Sig("sig_j3_b", "j3", "tbj3", "tterm", auto: false),
                Sig("sig_j3_2", "j3", "tj2j3", "tterm", auto: false),
                Sig("sig_j3_c", "j3", "tcj3", "tterm", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "EXP-351", TrainType.Express, "pexp", "pe", 1.0, 26, 135),
                Run("r2", "CER-151", TrainType.Commuter, "pcom", "pe", 5.0, 42, 55, "sa", "sc", "sd"),
                Run("r3", "CRG-251", TrainType.Freight, "pcom", "pe", 13.0, 62, 85),
                Run("r4", "EXP-352", TrainType.Express, "pexp", "pe", 21.0, 45, 140, "sb"),
                Run("r5", "CER-152", TrainType.Commuter, "pcom", "pe", 29.0, 66, 55, "sa", "sd"),
                Run("r6", "EXP-353", TrainType.Express, "pexp", "pe", 38.0, 62, 140),
                Run("r7", "CRG-252", TrainType.Freight, "pcom", "pe", 46.0, 95, 90),
                Run("r8", "CER-153", TrainType.Commuter, "pcom", "pe", 54.0, 91, 60, "sc", "sd"),
                Run("r9", "EXP-354", TrainType.Express, "pexp", "pe", 63.0, 87, 145, "sb"),
                Run("r10", "CER-154", TrainType.Commuter, "pcom", "pe", 72.0, 108, 60, "sa", "sc"),
                Run("r11", "CRG-253", TrainType.Freight, "pcom", "pe", 80.0, 128, 95),
                Run("r12", "EXP-355", TrainType.Express, "pexp", "pe", 89.0, 113, 150)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 52,
                        Points = new() { new(1010, 0), new(985, 220), new(1035, 360), new(1005, 500) }
                    }
                },
                Ridges = new()
                {
                    new RidgeFeature { Center = new(1040, 415), RadiusX = 115, RadiusY = 66, AngleRad = -0.1, Elevation = 0.92 }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(410, 630), Radius = 68, Label = "Avenida" },
                    new CityFeature { Center = new(790, 215), Radius = 62, Label = "Norte" },
                    new CityFeature { Center = new(1040, 650), Radius = 60, Label = "Jardines" },
                    new CityFeature { Center = new(1420, 395), Radius = 78, Label = "Capital" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(190, 430), Radius = 85, Seed = 157 },
                    new ForestFeature { Center = new(1330, 740), Radius = 115, Seed = 167 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 7. Cordillera Azul — Alpine mountain pass, twin tunnels, viaduct bridge, 5 stations
    private static NetworkDefinition BuildCordilleraAzul()
    {
        var pNW = Portal("pnw", "Glaciar", 60, 210, true, false);
        var pSW = Portal("psw", "Cañón", 60, 690, true, false);
        var sW = Station("sw", "Refugio", 290, 690, "#0D9488", 1, true, 3.8, 3);
        var j1 = Junction("j1", "Paso Oeste", 410, 390);
        var sN = Station("sn", "Lago Azul", 690, 195, "#0284C7", 2, false, 4.2, 5);
        var sM = Station("sm", "Cima", 820, 460, "#D97706", 2, false, 4.5, 4);
        var sS = Station("ss", "Vallecito", 790, 735, "#10B981", 1, true, 3.8, 3);
        var j2 = Junction("j2", "Mirador", 1180, 440);
        var sE = Station("se", "Estación Sur", 1370, 560, "#2563EB", 2, false, 4.0, 5);
        var pNE = Portal("pne", "Paso Norte", 1540, 250, false, true);
        var pSE = Portal("pse", "Valle Este", 1540, 560, false, true);

        var tNW = Track("tnw", pNW, j1, 110, tunnel: true, label: "Túnel Glaciar", midPoints: (240, 290));
        var tSW1 = Track("tsw1", pSW, sW, 95, label: "Cañón");
        var tSW2 = Track("tsw2", sW, j1, 90, bridge: true, label: "Viaducto Refugio", midPoints: (340, 540));
        var tN1 = Track("tn1", j1, sN, 100, label: "Cornisa Norte", midPoints: (540, 240));
        var tN2 = Track("tn2", sN, j2, 106, tunnel: true, label: "Túnel del Lago", midPoints: (960, 250));
        var tM1 = Track("tm1", j1, sM, 98, label: "Subida Cima", midPoints: (610, 440));
        var tM2 = Track("tm2", sM, j2, 102, bridge: true, label: "Puente Abismo", midPoints: (1010, 455));
        var tS1 = Track("ts1", j1, sS, 86, label: "Zigzag Sur", midPoints: (550, 665));
        var tS2 = Track("ts2", sS, j2, 92, label: "Falda Este", midPoints: (1015, 660));
        var tByp = Track("t_bypass", j1, j2, 138, tunnel: true, bypass: true, locked: true, doubleTrack: true, label: "Túnel Base", midPoints: [(790, 325)]);
        var tOutN = Track("toutn", j2, pNE, 125, doubleTrack: true, label: "Rampa Norte", midPoints: (1360, 320));
        var tOutS1 = Track("touts1", j2, sE, 100, label: "Bajada Sur");
        var tOutS2 = Track("touts2", sE, pSE, 118, label: "Salida Este");

        var net = new NetworkDefinition
        {
            Id = "cordillera_azul",
            Name = "Cordillera Azul",
            Region = "Sector 7 · Paso Alpino",
            Subtitle = "Túneles gemelos de montaña y viaducto sobre el abismo con 5 estaciones.",
            DifficultyStars = 4,
            StartingCredits = 450,
            TargetDeliveries = 13,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 340,
            Nodes = new() { pNW, pSW, sW, j1, sN, sM, sS, j2, sE, pNE, pSE },
            Tracks = new() { tNW, tSW1, tSW2, tN1, tN2, tM1, tM2, tS1, tS2, tByp, tOutN, tOutS1, tOutS2 },
            Signals = new()
            {
                Sig("sig_nw", "j1", "tnw", "tm1", auto: false),
                Sig("sig_sw", "j1", "tsw2", "ts1", auto: false),
                Sig("sig_j2_n", "j2", "tn2", "toutn", auto: false),
                Sig("sig_j2_m", "j2", "tm2", "toutn", auto: false),
                Sig("sig_j2_s", "j2", "ts2", "touts1", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "EXP-361", TrainType.Express, "pnw", "pne", 1.0, 29, 130),
                Run("r2", "CER-161", TrainType.Commuter, "psw", "pse", 6.0, 52, 55, "sw", "sm", "se"),
                Run("r3", "CRG-261", TrainType.Freight, "psw", "pse", 13.0, 74, 90),
                Run("r4", "EXP-362", TrainType.Express, "pnw", "pne", 22.0, 52, 135),
                Run("r5", "CER-162", TrainType.Commuter, "pnw", "pne", 30.0, 62, 60, "sn"),
                Run("r6", "CRG-262", TrainType.Freight, "psw", "pse", 38.0, 96, 95, "sw"),
                Run("r7", "EXP-363", TrainType.Express, "pnw", "pse", 47.0, 76, 140),
                Run("r8", "CER-163", TrainType.Commuter, "psw", "pse", 55.0, 98, 60, "ss", "se"),
                Run("r9", "CRG-263", TrainType.Freight, "psw", "pne", 64.0, 118, 95),
                Run("r10", "EXP-364", TrainType.Express, "pnw", "pne", 73.0, 99, 145),
                Run("r11", "CER-164", TrainType.Commuter, "pnw", "pse", 82.0, 118, 60, "sm", "se"),
                Run("r12", "EXP-365", TrainType.Express, "pnw", "pne", 92.0, 118, 150),
                Run("r13", "CRG-264", TrainType.Freight, "psw", "pse", 99.0, 152, 100)
            },
            Terrain = new NetworkTerrain
            {
                Ridges = new()
                {
                    new RidgeFeature { Center = new(245, 290), RadiusX = 115, RadiusY = 85, AngleRad = 0.25, Elevation = 0.95 },
                    new RidgeFeature { Center = new(960, 260), RadiusX = 160, RadiusY = 100, AngleRad = -0.1, Elevation = 1.0 },
                    new RidgeFeature { Center = new(790, 325), RadiusX = 125, RadiusY = 65, AngleRad = 0.05, Elevation = 0.85 },
                    new RidgeFeature { Center = new(560, 780), RadiusX = 190, RadiusY = 75, AngleRad = -0.12, Elevation = 0.72 }
                },
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 48,
                        Points = new() { new(1015, 340), new(1010, 560), new(960, 760), new(890, 900) }
                    },
                    new RiverFeature
                    {
                        Width = 34,
                        Points = new() { new(0, 520), new(350, 535), new(620, 610) }
                    }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(690, 195), Radius = 60, Label = "Lago Azul" },
                    new CityFeature { Center = new(820, 465), Radius = 68, Label = "Cima" },
                    new CityFeature { Center = new(1370, 565), Radius = 66, Label = "Est. Sur" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(150, 420), Radius = 80, Seed = 179 },
                    new ForestFeature { Center = new(1330, 150), Radius = 95, Seed = 193 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }

    // 8. Gran Metrópoli — Multi-junction river + mountain hub, 6 stations, heavy timetable
    private static NetworkDefinition BuildGranMetropoli()
    {
        var pNW = Portal("pnw", "Norte LAV", 60, 180, true, false);
        var pW = Portal("pw", "Metro Oeste", 60, 450, true, false);
        var pSW = Portal("psw", "Carga Sur", 60, 740, true, false);

        var jW1 = Junction("jw1", "Nudo Norte", 330, 240);
        var jW2 = Junction("jw2", "Nudo Sur", 340, 620);

        var sA = Station("sa", "Universidad", 610, 170, "#2563EB", 2, false, 3.8, 5);
        var sB = Station("sb", "Centro", 670, 445, "#DC2626", 3, false, 4.0, 6);
        var sC = Station("sc", "Arsenal", 650, 730, "#D97706", 2, true, 4.2, 4);

        var jC = Junction("jc", "Cruce Río", 960, 445);

        var sD = Station("sd", "Parque Este", 1180, 230, "#10B981", 2, false, 3.8, 4);
        var sE = Station("se", "Aduana", 1210, 690, "#7C3AED", 2, false, 4.0, 4);

        var jE = Junction("je", "Terminal Este", 1360, 445);
        var sF = Station("sf", "Metrópoli", 1455, 445, "#0284C7", 3, false, 3.8, 6);
        var pE1 = Portal("pe1", "Costa Norte", 1550, 280, false, true);
        var pE2 = Portal("pe2", "Costa Sur", 1550, 610, false, true);

        var tNW = Track("tnw", pNW, jW1, 145, doubleTrack: true, label: "LAV Norte");
        var tW1 = Track("tw1", pW, jW1, 110, label: "Metro N", midPoints: (205, 325));
        var tW2 = Track("tw2", pW, jW2, 108, label: "Metro S", midPoints: (205, 560));
        var tSW = Track("tsw", pSW, jW2, 92, label: "Acceso Carga", midPoints: (210, 695));

        var tA1 = Track("ta1", jW1, sA, 128, label: "Rama Univ.");
        var tA2 = Track("ta2", sA, jC, 124, tunnel: true, label: "Túnel Norte", midPoints: (810, 250));
        var tB1 = Track("tb1", jW1, sB, 118, doubleTrack: true, label: "Bajada Centro", midPoints: (495, 365));
        var tB1s = Track("tb1s", jW2, sB, 108, label: "Subida Centro", midPoints: (510, 520));
        var tB2 = Track("tb2", sB, jC, 122, bridge: true, doubleTrack: true, label: "Puente Central");
        var tC1 = Track("tc1", jW2, sC, 96, label: "Vía Arsenal", midPoints: (495, 705));
        var tC2 = Track("tc2", sC, jC, 98, bridge: true, label: "Puente Sur", midPoints: (835, 650));

        var tByp = Track("t_bypass", jW1, sD, 152, bypass: true, locked: true, doubleTrack: true, label: "Bypass Metrópoli", midPoints: [(760, 90), (1030, 125)]);

        var tD1 = Track("td1", jC, sD, 122, label: "Rama Parque", midPoints: (1065, 315));
        var tD2 = Track("td2", sD, jE, 124, label: "Cierre Norte", midPoints: (1285, 320));
        var tE1 = Track("te1", jC, sE, 102, label: "Rama Aduana", midPoints: (1075, 600));
        var tE2 = Track("te2", sE, jE, 104, label: "Cierre Sur", midPoints: (1300, 590));
        var tDirect = Track("tdirect", jC, jE, 134, doubleTrack: true, label: "Troncal Este");

        var tTerm = Track("tterm", jE, sF, 120, doubleTrack: true, label: "Andén Central");
        var tPE1 = Track("tpe1", sF, pE1, 130, label: "Salida Norte");
        var tPE2 = Track("tpe2", sF, pE2, 124, label: "Salida Sur");

        // Keep tW1 as part of entry portal routing (portal pW selects branch? Wait — portals have activeBranchIndex too! Let's make sure jW1 and pW are clear!)
        var net = new NetworkDefinition
        {
            Id = "gran_metropoli",
            Name = "Gran Metrópoli",
            Region = "Sector 8 · Capital Imperial",
            Subtitle = "Tres líneas de entrada, seis estaciones, túnel norte, puente central y bypass de alta velocidad.",
            DifficultyStars = 5,
            StartingCredits = 480,
            TargetDeliveries = 15,
            MaxCollisions = 3,
            UnlockableBypassTrackId = "t_bypass",
            BypassCost = 360,
            Nodes = new() { pNW, pW, pSW, jW1, jW2, sA, sB, sC, jC, sD, sE, jE, sF, pE1, pE2 },
            Tracks = new() { tNW, tW1, tW2, tSW, tA1, tA2, tB1, tB1s, tB2, tC1, tC2, tByp, tD1, tD2, tE1, tE2, tDirect, tTerm, tPE1, tPE2 },
            Signals = new()
            {
                Sig("sig_jw1_nw", "jw1", "tnw", "ta1", auto: false),
                Sig("sig_jw1_w", "jw1", "tw1", "tb1", auto: false),
                Sig("sig_jw2_w", "jw2", "tw2", "tb1s", auto: false),
                Sig("sig_jw2_sw", "jw2", "tsw", "tc1", auto: false),
                Sig("sig_jc_a", "jc", "ta2", "tdirect", auto: false),
                Sig("sig_jc_b", "jc", "tb2", "tdirect", auto: false),
                Sig("sig_jc_c", "jc", "tc2", "te1", auto: false),
                Sig("sig_je_d", "je", "td2", "tterm", auto: false),
                Sig("sig_je_dir", "je", "tdirect", "tterm", auto: false),
                Sig("sig_je_e", "je", "te2", "tterm", auto: false)
            },
            Timetable = new()
            {
                Run("r1", "EXP-371", TrainType.Express, "pnw", "pe1", 1.0, 29, 145),
                Run("r2", "CER-171", TrainType.Commuter, "pw", "pe1", 5.0, 42, 60, "sb", "sf"),
                Run("r3", "CRG-271", TrainType.Freight, "psw", "pe2", 11.0, 66, 95),
                Run("r4", "EXP-372", TrainType.Express, "pnw", "pe1", 19.0, 47, 150),
                Run("r5", "CER-172", TrainType.Commuter, "pw", "pe2", 26.0, 66, 65, "sa", "sd"),
                Run("r6", "CRG-272", TrainType.Freight, "psw", "pe2", 34.0, 91, 100, "sc"),
                Run("r7", "EXP-373", TrainType.Express, "pnw", "pe1", 42.0, 71, 150),
                Run("r8", "CER-173", TrainType.Commuter, "pw", "pe1", 50.0, 88, 65, "sb", "se", "sf"),
                Run("r9", "EXP-374", TrainType.Express, "pnw", "pe1", 58.0, 87, 155),
                Run("r10", "CRG-273", TrainType.Freight, "psw", "pe2", 65.0, 120, 105),
                Run("r11", "CER-174", TrainType.Commuter, "pw", "pe2", 73.0, 108, 65, "sb", "sf"),
                Run("r12", "EXP-375", TrainType.Express, "pnw", "pe1", 81.0, 109, 155),
                Run("r13", "CER-175", TrainType.Commuter, "pw", "pe1", 89.0, 126, 70, "sa", "sd"),
                Run("r14", "CRG-274", TrainType.Freight, "psw", "pe2", 97.0, 152, 110),
                Run("r15", "EXP-376", TrainType.Express, "pnw", "pe1", 105.0, 134, 160)
            },
            Terrain = new NetworkTerrain
            {
                Rivers = new()
                {
                    new RiverFeature
                    {
                        Width = 72,
                        Points = new() { new(865, 0), new(825, 290), new(845, 560), new(805, 900) }
                    }
                },
                Ridges = new()
                {
                    new RidgeFeature { Center = new(780, 210), RadiusX = 110, RadiusY = 62, AngleRad = 0.25, Elevation = 0.88 }
                },
                Cities = new()
                {
                    new CityFeature { Center = new(610, 175), Radius = 60, Label = "Univ." },
                    new CityFeature { Center = new(670, 445), Radius = 88, Label = "Centro" },
                    new CityFeature { Center = new(650, 735), Radius = 62, Label = "Arsenal" },
                    new CityFeature { Center = new(1180, 230), Radius = 62, Label = "Parque" },
                    new CityFeature { Center = new(1210, 695), Radius = 60, Label = "Aduana" },
                    new CityFeature { Center = new(1455, 445), Radius = 76, Label = "Metrópoli" }
                },
                Forests = new()
                {
                    new ForestFeature { Center = new(210, 820), Radius = 85, Seed = 211 },
                    new ForestFeature { Center = new(1390, 120), Radius = 90, Seed = 223 }
                }
            }
        };
        net.RebuildTopologyAndSignalPositions();
        return net;
    }
}
