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
            "Rampa Ski-Jump STOVL con cubierta compacta. Exige precisión y giro al viento.")
    };

    public static readonly IReadOnlyList<AircraftTypeSpec> AircraftTypes = new[]
    {
        new AircraftTypeSpec(AircraftRole.FighterCap, "F18E", "F/A-18E Super Hornet", 28.0, 7.0, 480.0, 138.0, true, "Caza polivalente para CAP y escolta."),
        new AircraftTypeSpec(AircraftRole.StealthStrike, "F35C", "F-35C Lightning II", 32.0, 8.0, 510.0, 142.0, true, "Ataque sigiloso y superioridad aérea."),
        new AircraftTypeSpec(AircraftRole.Awacs, "E2D", "E-2D Hawkeye (AWACS)", 45.0, 9.0, 310.0, 118.0, true, "Multiplica el alcance radar del CIC."),
        new AircraftTypeSpec(AircraftRole.ElectronicWarfare, "EA18", "EA-18G Growler", 30.0, 7.5, 450.0, 136.0, true, "Guerra electrónica y supresión SAM."),
        new AircraftTypeSpec(AircraftRole.Tanker, "MQ25", "MQ-25 Stingray (Cisterna)", 55.0, 6.0, 360.0, 122.0, true, "Reabastece cazas en Bingo Fuel."),
        new AircraftTypeSpec(AircraftRole.AswHelo, "MH60", "MH-60R Seahawk (ASW/SAR)", 38.0, 6.5, 145.0, 80.0, false, "Patrulla antisubmarina y rescate.")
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

    public static CarrierClassSpec GetCarrier(CarrierClassId id) => Carriers.First(c => c.Id == id);
    public static AircraftTypeSpec GetAircraftType(AircraftRole role) => AircraftTypes.First(a => a.Role == role);
}
