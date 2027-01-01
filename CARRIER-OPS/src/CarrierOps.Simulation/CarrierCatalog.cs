namespace CarrierOps.Simulation;

public static class CarrierCatalog
{
    public static readonly IReadOnlyList<CarrierClassSpec> Carriers = new[]
    {
        new CarrierClassSpec(CarrierClassId.NimitzCvn68, "Clase Nimitz (CVN-68)", LaunchSystem.SteamCatobar, 4, 4, 22.0, 31.0, 333.0, 14,
            "4 catapultas de vapor y 4 cables de frenado. Ala aérea pesada equilibrada."),
        new CarrierClassSpec(CarrierClassId.FordCvn78, "Clase Gerald R. Ford (CVN-78)", LaunchSystem.EmalsCatobar, 4, 3, 12.0, 33.0, 337.0, 16,
            "Catapultas electromagnéticas EMALS de recarga rápida y soporte MQ-25."),
        new CarrierClassSpec(CarrierClassId.QueenElizabethR08, "Clase Queen Elizabeth (R08)", LaunchSystem.SkiJumpStovl, 2, 3, 10.0, 26.0, 280.0, 10,
            "Rampa Ski-Jump STOVL con cubierta compacta. Exige precisión y giro al viento."),
        new CarrierClassSpec(CarrierClassId.CharlesDeGaulleR91, "Charles de Gaulle (R91)", LaunchSystem.SteamCatobarFrench, 2, 3, 24.0, 27.0, 261.5, 10,
            "Propulsión nuclear, 2 catapultas de vapor C13-3 y 3 cables. Ala aérea de Rafale M y E-2C/D."),
        new CarrierClassSpec(CarrierClassId.LiaoningCv16, "Liaoning (CV-16, ex-Kuznetsov)", LaunchSystem.SkiJumpStobar, 3, 4, 14.0, 32.0, 304.5, 14,
            "STOBAR: rampa ski-jump con 3 posiciones de despegue y 4 cables. Sin catapulta: Su-33/J-15 despegan con carrera larga.")
    };

    public static readonly IReadOnlyList<AircraftTypeSpec> AircraftTypes = new[]
    {
        new AircraftTypeSpec(AircraftRole.FighterCap, "F18E", "F/A-18E Super Hornet", 28.0, 7.0, 480.0, 138.0, true, "Caza polivalente para CAP y escolta."),
        new AircraftTypeSpec(AircraftRole.StealthStrike, "F35C", "F-35C Lightning II", 32.0, 8.0, 510.0, 142.0, true, "Ataque sigiloso y superioridad aérea."),
        new AircraftTypeSpec(AircraftRole.Awacs, "E2D", "E-2D Hawkeye (AWACS)", 45.0, 9.0, 310.0, 118.0, true, "Multiplica el alcance radar del CIC."),
        new AircraftTypeSpec(AircraftRole.ElectronicWarfare, "EA18", "EA-18G Growler", 30.0, 7.5, 450.0, 136.0, true, "Guerra electrónica y supresión SAM."),
        new AircraftTypeSpec(AircraftRole.Tanker, "MQ25", "MQ-25 Stingray (Cisterna)", 55.0, 6.0, 360.0, 122.0, true, "Reabastece cazas en Bingo Fuel."),
        new AircraftTypeSpec(AircraftRole.AswHelo, "MH60", "MH-60R Seahawk (ASW/SAR)", 38.0, 6.5, 145.0, 80.0, false, "Patrulla antisubmarina y rescate."),
        new AircraftTypeSpec(AircraftRole.StovlStrike, "F35B", "F-35B Lightning II (STOVL)", 30.0, 7.5, 500.0, 25.0, false, "Ataque sigiloso de despegue corto y aterrizaje vertical (Queen Elizabeth)."),
        new AircraftTypeSpec(AircraftRole.NavalMultirole, "RAFM", "Rafale M", 29.0, 7.0, 500.0, 130.0, true, "Caza polivalente de la Marine Nationale (Charles de Gaulle)."),
        new AircraftTypeSpec(AircraftRole.StobarFighter, "SU33", "Su-33 Flanker-D / J-15", 26.0, 6.5, 490.0, 140.0, false, "Caza pesado STOBAR con plano canard (Liaoning)."),
        new AircraftTypeSpec(AircraftRole.CargoCod, "C2A", "C-2A Greyhound (COD)", 240.0, 20.0, 260.0, 105.0, true, "Transporte de carga a bordo: personal y repuestos."),
        new AircraftTypeSpec(AircraftRole.FighterTwin, "F18F", "F/A-18F Super Hornet (Biplaza)", 29.0, 7.2, 475.0, 139.0, true, "Versión biplaza para ataque, control aéreo avanzado y escolta."),
        new AircraftTypeSpec(AircraftRole.UtilityHelo, "MH60S", "MH-60S Knighthawk (SAR/Vertrep)", 40.0, 6.5, 142.0, 78.0, false, "Rescate en combate, logística vertical y apoyo a cubierta."),
        new AircraftTypeSpec(AircraftRole.StobarLight, "MIG29K", "MiG-29K Fulcrum-D", 25.0, 6.5, 495.0, 136.0, false, "Caza polivalente compacto para operaciones STOBAR en rampa ski-jump.")
    };

    public static readonly IReadOnlyList<MissionSpec> AcademyExercises = new[]
    {
        new MissionSpec("ac-1", "Academia 1: Viento y Catapulta", CarrierGameMode.Academia, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            0.0, 18.0, 0.8, 2, 0, 0, false, 480, "Gira proa al viento (WOD ≥ 25 kt) y lanza 2 aeronaves."),
        new MissionSpec("ac-2", "Academia 2: Recuperación CASE I (La Bola)", CarrierGameMode.Academia, CarrierClassId.FordCvn78, CaseProcedure.CaseI,
            350.0, 20.0, 1.0, 0, 2, 0, false, 480, "Recupera 2 aeronaves en pista oblicua usando la vista LSO."),
        new MissionSpec("ac-3", "Academia 3: Emergencia Bingo y Defensa", CarrierGameMode.Academia, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            15.0, 16.0, 1.4, 1, 1, 1, false, 540, "Lanza 1, recupera 1 y derriba 1 amenaza con SAM/CIWS.")
    };

    public static readonly IReadOnlyList<MissionSpec> Missions = new[]
    {
        new MissionSpec("op-1", "1. Calificación Diurna CASE I", CarrierGameMode.Misiones, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            20.0, 16.0, 1.0, 3, 2, 0, false, 600, "Completa 3 lanzamientos y 2 recuperaciones seguras."),
        new MissionSpec("op-2", "2. Operaciones Nocturnas CASE III", CarrierGameMode.Misiones, CarrierClassId.FordCvn78, CaseProcedure.CaseIII,
            300.0, 22.0, 2.6, 2, 3, 0, false, 660, "Recupera 3 cazas en tormenta nocturna con oleaje."),
        new MissionSpec("op-3", "3. Escudo del Grupo de Combate", CarrierGameMode.Misiones, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            45.0, 18.0, 1.4, 2, 1, 3, false, 600, "Intercepta 3 amenazas aéreas/misiles y opera cubierta."),
        new MissionSpec("op-4", "4. Alerta de Fuego en Cubierta", CarrierGameMode.Misiones, CarrierClassId.FordCvn78, CaseProcedure.CaseI,
            90.0, 15.0, 1.5, 2, 2, 1, true, 660, "Extingue incendio, lanza 2, recupera 2 y destruye 1 amenaza."),
        new MissionSpec("op-5", "5. Cubierta Compacta R08", CarrierGameMode.Misiones, CarrierClassId.QueenElizabethR08, CaseProcedure.CaseI,
            180.0, 18.0, 1.8, 3, 2, 0, false, 600, "Opera el Ski-Jump bajo viento cambiante."),
        new MissionSpec("op-6", "6. Tormenta Atlántico Norte", CarrierGameMode.Misiones, CarrierClassId.NimitzCvn68, CaseProcedure.CaseIII,
            240.0, 26.0, 3.8, 2, 3, 2, false, 720, "Mantén el ritmo CASE III bajo oleaje severo."),
        new MissionSpec("op-7", "7. Patrulla AWACS y Rescate", CarrierGameMode.Misiones, CarrierClassId.FordCvn78, CaseProcedure.CaseI,
            320.0, 14.0, 1.2, 3, 2, 2, false, 660, "Despliega AWACS/CAP y completa 2 recuperaciones."),
        new MissionSpec("op-8", "8. Zafarrancho Máximo", CarrierGameMode.Misiones, CarrierClassId.NimitzCvn68, CaseProcedure.CaseIII,
            110.0, 24.0, 3.0, 4, 3, 4, true, 840, "Supera la prueba final: 4 lanz., 3 recup., 4 amenazas y fuego.")
    };

    public static readonly IReadOnlyList<MissionSpec> Campaign = new[]
    {
        new MissionSpec("cp-1", "Campaña 1: Patrulla Aérea de Combate", CarrierGameMode.Campana, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            20.0, 16.0, 1.0, 2, 1, 1, false, 600, "CAP: lanza 2, recupera 1 y derriba 1 intruso.", MissionKind.CombatAirPatrol),
        new MissionSpec("cp-2", "Campaña 2: Ataque Sigiloso", CarrierGameMode.Campana, CarrierClassId.FordCvn78, CaseProcedure.CaseI,
            340.0, 18.0, 1.2, 3, 2, 0, false, 660, "Lanza 2 F-35C de ataque y recupera 2 aeronaves.", MissionKind.Strike, 0, 2),
        new MissionSpec("cp-3", "Campaña 3: Búsqueda y Rescate", CarrierGameMode.Campana, CarrierClassId.CharlesDeGaulleR91, CaseProcedure.CaseII,
            60.0, 17.0, 1.6, 1, 2, 0, false, 660, "Lanza el helicóptero SAR, recupéralo y cierra la operación.", MissionKind.SearchAndRescue, 0, 0, 0, 1, 4.0, 2500.0, 14.0),
        new MissionSpec("cp-4", "Campaña 4: Reabastecimiento en Vuelo", CarrierGameMode.Campana, CarrierClassId.FordCvn78, CaseProcedure.CaseI,
            300.0, 15.0, 1.3, 2, 2, 0, false, 660, "Reabastece 2 aeronaves con el MQ-25 y recupéralas.", MissionKind.Refueling, 2),
        new MissionSpec("cp-5", "Campaña 5: Guerra Antisuperficie", CarrierGameMode.Campana, CarrierClassId.NimitzCvn68, CaseProcedure.CaseI,
            110.0, 18.0, 1.8, 2, 1, 2, false, 720, "Neutraliza amenazas antibuque y 1 submarino (ASW).", MissionKind.AntiSurface, 0, 0, 1),
        new MissionSpec("cp-6", "Campaña 6: Noche Cerrada STOBAR", CarrierGameMode.Campana, CarrierClassId.LiaoningCv16, CaseProcedure.CaseIII,
            250.0, 22.0, 2.6, 3, 3, 0, false, 780, "Operaciones nocturnas CASE III en cubierta ski-jump.", MissionKind.CombatAirPatrol, 0, 0, 0, 0, 2.0, 1000.0, 22.0),
        new MissionSpec("cp-7", "Campaña 7: Tormenta y Fuego", CarrierGameMode.Campana, CarrierClassId.QueenElizabethR08, CaseProcedure.CaseIII,
            200.0, 26.0, 3.6, 2, 2, 1, true, 780, "Mar gruesa, incendio en cubierta y amenaza aérea.", MissionKind.CombatAirPatrol, 0, 0, 0, 0, 3.0, 1500.0, 21.0),
        new MissionSpec("cp-8", "Campaña 8: Ofensiva Final", CarrierGameMode.Campana, CarrierClassId.FordCvn78, CaseProcedure.CaseIII,
            120.0, 24.0, 3.0, 4, 3, 4, true, 900, "Ataque, CAP y defensa: supera todo el ciclo de 24 horas.", MissionKind.Strike, 0, 3, 1, 0, 2.5, 1200.0, 20.0)
    };

    public static AircraftRole FighterRoleFor(CarrierClassId id) => id switch
    {
        CarrierClassId.CharlesDeGaulleR91 => AircraftRole.NavalMultirole,
        CarrierClassId.LiaoningCv16 => AircraftRole.StobarFighter,
        _ => AircraftRole.FighterCap
    };

    public static AircraftRole StrikeRoleFor(CarrierClassId id) => id switch
    {
        CarrierClassId.CharlesDeGaulleR91 => AircraftRole.NavalMultirole,
        CarrierClassId.LiaoningCv16 => AircraftRole.StobarFighter,
        CarrierClassId.QueenElizabethR08 => AircraftRole.StovlStrike,
        _ => AircraftRole.StealthStrike
    };

    public static CarrierClassSpec GetCarrier(CarrierClassId id) => Carriers.First(c => c.Id == id);
    public static AircraftTypeSpec GetAircraftType(AircraftRole role) => AircraftTypes.First(a => a.Role == role);
}
