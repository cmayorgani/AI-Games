namespace Submarine.Simulation;

public static class SubCatalog
{
    public static readonly IReadOnlyList<SubmarineClassSpec> Classes = new[]
    {
        new SubmarineClassSpec(
            Id: SubClassId.TypeViiC,
            Name: "Tipo VIIC (U-Boat)",
            Era: SubEra.Ww2,
            IsNuclear: false,
            MaxSpeedKnots: 17.5,
            SilentMaxKnots: 4.5,
            TestDepthMeters: 165.0,
            CrushDepthMeters: 230.0,
            BaseNoiseDb: 108.0,
            TubeCount: 4,
            TorpedoReserve: 14,
            DecoyReserve: 4,
            TorpedoGuidance: TorpedoGuidance.RectoWw2,
            TorpedoSpeedKnots: 32.0,
            TorpedoRangeMeters: 5200.0,
            HasSnorkel: true,
            BatteryCapacityMinutes: 180.0,
            OxygenCapacityMinutes: 240.0,
            TurnRateDegPerSec: 3.4,
            DiveRateMetersPerSec: 2.8,
            Description: "Icónico diésel-eléctrico WWII. Gestiona batería, O₂ y snorkel; torpedos rectos con tiro por TMA."),

        new SubmarineClassSpec(
            Id: SubClassId.Gato,
            Name: "Clase Gato (Fleet Sub)",
            Era: SubEra.Ww2,
            IsNuclear: false,
            MaxSpeedKnots: 20.5,
            SilentMaxKnots: 5.0,
            TestDepthMeters: 120.0,
            CrushDepthMeters: 180.0,
            BaseNoiseDb: 112.0,
            TubeCount: 6,
            TorpedoReserve: 24,
            DecoyReserve: 5,
            TorpedoGuidance: TorpedoGuidance.RectoWw2,
            TorpedoSpeedKnots: 34.0,
            TorpedoRangeMeters: 5800.0,
            HasSnorkel: true,
            BatteryCapacityMinutes: 210.0,
            OxygenCapacityMinutes: 260.0,
            TurnRateDegPerSec: 3.1,
            DiveRateMetersPerSec: 2.6,
            Description: "Submarino oceánico WWII con 6 tubos y amplia reserva de torpedos para patrullas largas."),

        new SubmarineClassSpec(
            Id: SubClassId.Type212A,
            Name: "Tipo 212A (AIP)",
            Era: SubEra.Moderno,
            IsNuclear: false,
            MaxSpeedKnots: 20.0,
            SilentMaxKnots: 7.5,
            TestDepthMeters: 280.0,
            CrushDepthMeters: 380.0,
            BaseNoiseDb: 88.0,
            TubeCount: 4,
            TorpedoReserve: 12,
            DecoyReserve: 8,
            TorpedoGuidance: TorpedoGuidance.FiloguiadoModerno,
            TorpedoSpeedKnots: 44.0,
            TorpedoRangeMeters: 12000.0,
            HasSnorkel: true,
            BatteryCapacityMinutes: 480.0,
            OxygenCapacityMinutes: 540.0,
            TurnRateDegPerSec: 4.5,
            DiveRateMetersPerSec: 3.8,
            Description: "Propulsión por celda de combustible (AIP). Extremadamente silencioso en estrechos y aguas someras."),

        new SubmarineClassSpec(
            Id: SubClassId.LosAngeles688i,
            Name: "Clase Los Angeles (688i)",
            Era: SubEra.Moderno,
            IsNuclear: true,
            MaxSpeedKnots: 32.0,
            SilentMaxKnots: 9.0,
            TestDepthMeters: 320.0,
            CrushDepthMeters: 440.0,
            BaseNoiseDb: 96.0,
            TubeCount: 4,
            TorpedoReserve: 22,
            DecoyReserve: 10,
            TorpedoGuidance: TorpedoGuidance.FiloguiadoModerno,
            TorpedoSpeedKnots: 48.0,
            TorpedoRangeMeters: 15000.0,
            HasSnorkel: false,
            BatteryCapacityMinutes: 9999.0,
            OxygenCapacityMinutes: 9999.0,
            TurnRateDegPerSec: 4.0,
            DiveRateMetersPerSec: 4.2,
            Description: "SSN nuclear de ataque rápido: autonomía ilimitada, sonar potente y torpedos filoguiados Mk 48.")
    };

    public static readonly IReadOnlyList<TheaterSpec> Theaters = new[]
    {
        new TheaterSpec(
            Id: TheaterId.GiukGap,
            Name: "Brecha GIUK (Atlántico Norte)",
            SeabedDepthMeters: 480.0,
            ThermoclineTopMeters: 75.0,
            ThermoclineBottomMeters: 115.0,
            ThermoclineAttenuationDb: 18.0,
            AmbientNoiseDb: 62.0,
            SeaState: 3,
            HasIcebergs: false,
            HasMines: false,
            HasNeutrals: false,
            Description: "Aguas profundas con fuerte termoclina ideal para cazar convoyes y duelos submarinos."),

        new TheaterSpec(
            Id: TheaterId.Gibraltar,
            Name: "Estrecho de Gibraltar",
            SeabedDepthMeters: 310.0,
            ThermoclineTopMeters: 55.0,
            ThermoclineBottomMeters: 85.0,
            ThermoclineAttenuationDb: 15.0,
            AmbientNoiseDb: 68.0,
            SeaState: 2,
            HasIcebergs: false,
            HasMines: false,
            HasNeutrals: true,
            Description: "Paso estrecho muy transitado con escoltas ASW y buques mercantes neutrales."),

        new TheaterSpec(
            Id: TheaterId.NorthSea,
            Name: "Mar del Norte",
            SeabedDepthMeters: 145.0,
            ThermoclineTopMeters: 40.0,
            ThermoclineBottomMeters: 62.0,
            ThermoclineAttenuationDb: 13.0,
            AmbientNoiseDb: 66.0,
            SeaState: 4,
            HasIcebergs: false,
            HasMines: true,
            HasNeutrals: false,
            Description: "Fondo bajo con riesgo de encallar y campos de minas fondeadas en las rutas."),

        new TheaterSpec(
            Id: TheaterId.NorwegianArctic,
            Name: "Mar de Noruega / Ártico",
            SeabedDepthMeters: 420.0,
            ThermoclineTopMeters: 60.0,
            ThermoclineBottomMeters: 95.0,
            ThermoclineAttenuationDb: 16.0,
            AmbientNoiseDb: 54.0,
            SeaState: 2,
            HasIcebergs: true,
            HasMines: false,
            HasNeutrals: false,
            Description: "Ruido ambiental muy bajo (alcances pasivos enormes) con témpanos en superficie."),

        new TheaterSpec(
            Id: TheaterId.MalaccaStrait,
            Name: "Estrecho de Malaca",
            SeabedDepthMeters: 220.0,
            ThermoclineTopMeters: 35.0,
            ThermoclineBottomMeters: 65.0,
            ThermoclineAttenuationDb: 22.0,
            AmbientNoiseDb: 72.0,
            SeaState: 1,
            HasIcebergs: false,
            HasMines: false,
            HasNeutrals: true,
            Description: "Aguas cálidas con la capa térmica más marcada y tráfico neutral constante.")
    };

    public static readonly IReadOnlyList<MissionSpec> AcademyExercises = new[]
    {
        new MissionSpec(
            Id: "acad-1", Index: 1,
            Title: "Academia 1: Inmersión y Capa Térmica",
            Mode: SubGameMode.Academia,
            DefaultClass: SubClassId.Type212A,
            Theater: TheaterId.GiukGap,
            Briefing: "Aprende a maniobrar bajo la termoclina (75–115 m) en silencio y alcanza el punto de navegación alfa.",
            PrimaryObjectiveText: "Baja bajo 120 m y alcanza el punto alfa (2.5 km al Norte).",
            RequiredEnemyKills: 0,
            ReachWaypointMeters: new Vec2(0.0, -2500.0),
            ProtectNeutrals: false,
            TimeLimitSeconds: 600.0),

        new MissionSpec(
            Id: "acad-2", Index: 2,
            Title: "Academia 2: Análisis TMA y Tiro",
            Mode: SubGameMode.Academia,
            DefaultClass: SubClassId.LosAngeles688i,
            Theater: TheaterId.GiukGap,
            Briefing: "Detecta al mercante blanco con sonar pasivo/periscopio o PING y húndelo con torpedo.",
            PrimaryObjectiveText: "Hunde 1 mercante objetivo.",
            RequiredEnemyKills: 1,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 600.0),

        new MissionSpec(
            Id: "acad-3", Index: 3,
            Title: "Academia 3: Evasión ASW y Señuelos",
            Mode: SubGameMode.Academia,
            DefaultClass: SubClassId.Type212A,
            Theater: TheaterId.Gibraltar,
            Briefing: "Una fragata enemiga patrulla la zona. Usa silencio, termoclina y señuelos acústicos para escapar.",
            PrimaryObjectiveText: "Alcanza la zona segura (3.2 km al Noreste) o hunde la fragata.",
            RequiredEnemyKills: 0,
            ReachWaypointMeters: new Vec2(2400.0, -2200.0),
            ProtectNeutrals: true,
            TimeLimitSeconds: 600.0)
    };

    public static readonly IReadOnlyList<MissionSpec> TacticalMissions = new[]
    {
        new MissionSpec(
            Id: "mis-1", Index: 1,
            Title: "1. Convoy en la Brecha GIUK",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.TypeViiC,
            Theater: TheaterId.GiukGap,
            Briefing: "Intercepta dos mercantes que cruzan la Brecha GIUK bajo la protección de una fragata ASW.",
            PrimaryObjectiveText: "Hunde 2 objetivos enemigos.",
            RequiredEnemyKills: 2,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 900.0),

        new MissionSpec(
            Id: "mis-2", Index: 2,
            Title: "2. Paso Silencioso en Gibraltar",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.Type212A,
            Theater: TheaterId.Gibraltar,
            Briefing: "Cruza el estrecho vigilado sin hundir buques neutrales ni ser destruido por las escoltas.",
            PrimaryObjectiveText: "Alcanza la salida (4.2 km al Este).",
            RequiredEnemyKills: 0,
            ReachWaypointMeters: new Vec2(4200.0, -400.0),
            ProtectNeutrals: true,
            TimeLimitSeconds: 900.0),

        new MissionSpec(
            Id: "mis-3", Index: 3,
            Title: "3. Aguas Minadas del Mar del Norte",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.Gato,
            Theater: TheaterId.NorthSea,
            Briefing: "Navega con precaución sobre un fondo somero de 145 m esquivando minas y hunde 2 buques hostiles.",
            PrimaryObjectiveText: "Hunde 2 buques enemigos.",
            RequiredEnemyKills: 2,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 900.0),

        new MissionSpec(
            Id: "mis-4", Index: 4,
            Title: "4. Duelo Ártico (Sub vs Sub)",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.LosAngeles688i,
            Theater: TheaterId.NorwegianArctic,
            Briefing: "Un submarino cazador enemigo acecha entre los témpanos. Escucha primero y golpea con Mk 48.",
            PrimaryObjectiveText: "Hunde al submarino enemigo.",
            RequiredEnemyKills: 1,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 900.0),

        new MissionSpec(
            Id: "mis-5", Index: 5,
            Title: "5. Bloqueo Limpio en Malaca",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.Type212A,
            Theater: TheaterId.MalaccaStrait,
            Briefing: "Identifica con periscopio o TMA antes de disparar: hay mercantes neutrales en la ruta.",
            PrimaryObjectiveText: "Hunde 2 buques hostiles sin dañar neutrales.",
            RequiredEnemyKills: 2,
            ReachWaypointMeters: null,
            ProtectNeutrals: true,
            TimeLimitSeconds: 900.0),

        new MissionSpec(
            Id: "mis-6", Index: 6,
            Title: "6. Manada de Lobos (Tipo VIIC)",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.TypeViiC,
            Theater: TheaterId.GiukGap,
            Briefing: "Un petrolero escoltado por un destructor rápido. Usa el crepúsculo y los torpedos rectos con precisión.",
            PrimaryObjectiveText: "Hunde 3 objetivos enemigos.",
            RequiredEnemyKills: 3,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 1080.0),

        new MissionSpec(
            Id: "mis-7", Index: 7,
            Title: "7. Caza Filoguiada 688i",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.LosAngeles688i,
            Theater: TheaterId.NorwegianArctic,
            Briefing: "Dos submarinos hostiles y una fragata protegen el corredor polar. Usa cable y termoclina.",
            PrimaryObjectiveText: "Hunde 3 contactos enemigos.",
            RequiredEnemyKills: 3,
            ReachWaypointMeters: null,
            ProtectNeutrals: false,
            TimeLimitSeconds: 1080.0),

        new MissionSpec(
            Id: "mis-8", Index: 8,
            Title: "8. Fuga del Grupo ASW",
            Mode: SubGameMode.Misiones,
            DefaultClass: SubClassId.Gato,
            Theater: TheaterId.Gibraltar,
            Briefing: "Rodeado por destructores ASW tras atacar el convoy. Alcanza aguas profundas al Oeste para sobrevivir.",
            PrimaryObjectiveText: "Escapa al punto de extracción (4.5 km al Oeste).",
            RequiredEnemyKills: 0,
            ReachWaypointMeters: new Vec2(-4500.0, -200.0),
            ProtectNeutrals: true,
            TimeLimitSeconds: 900.0)
    };

    public static SubmarineClassSpec GetClass(SubClassId id) =>
        Classes.First(c => c.Id == id);

    public static TheaterSpec GetTheater(TheaterId id) =>
        Theaters.First(t => t.Id == id);
}
