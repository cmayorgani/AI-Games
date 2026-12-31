namespace Atc.Simulation;

public sealed record MsawAlert(
    Flight Flight,
    double MinimumSafeAltitudeFeet,
    double CurrentAltitudeFeet);

public sealed record ExclusionAlert(
    Flight Flight,
    ExclusionZone Zone,
    ConflictSeverity Severity,
    double DistanceNm);
