namespace Atc.Simulation;

public enum FlightState
{
    EnTierraListo,
    Entrante,
    EnSeguimiento,
    Vectorizado,
    EnRutaProcedimiento,
    EnAproximacion,
    Aterrizado,
    Saliente,
    EnEspera,
    Emergencia,
    AproximacionFrustrada,
    FueraDelSector
}

public enum NavigationMode
{
    Vectors,
    LnavProcedure,
    DirectToFix,
    Holding,
    ApproachIls,
    MissedApproach,
    GroundHold,
    NordoAvef
}

public enum FlightRole
{
    Arrival,
    Departure,
    VfrTraffic,
    MilitaryTransit,
    UasIntruder,
    UnknownPsr
}

public enum EmergencyKind
{
    None,
    EngineFailure,
    LowFuel,
    Medical
}
