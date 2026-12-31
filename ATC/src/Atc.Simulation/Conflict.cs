namespace Atc.Simulation;

public sealed record Conflict(
    Flight First,
    Flight Second,
    ConflictSeverity Severity,
    double TimeToClosestSeconds,
    double ClosestHorizontalDistance,
    double ClosestAltitudeDifference,
    Vector2 ClosestMidpointNm = default,
    bool IsWakeTurbulence = false,
    string Reason = "SEPARACIÓN");
