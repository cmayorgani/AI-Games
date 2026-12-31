namespace Atc.Simulation;

public sealed record ConflictConfig(
    double HorizonSeconds = 120,
    double SampleStepSeconds = 2,
    double WarningDistance = 6.0,
    double CriticalDistance = 3.0,
    double WarningAltitudeDifference = 1200,
    double CriticalAltitudeDifference = 950,
    double ExclusionWarningDistanceNm = 2.0);
