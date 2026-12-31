namespace Atc.Simulation;

public abstract record FlightCommand;

public sealed record HeadingCommand(double HeadingDegrees) : FlightCommand;

public sealed record AltitudeCommand(double AltitudeFeet) : FlightCommand;

public sealed record SpeedCommand(double SpeedKnots) : FlightCommand;

public sealed record DirectToFixCommand(string FixId, Vector2 FixPositionNm) : FlightCommand;

public sealed record ClearApproachCommand(string RunwayId, Vector2 ThresholdNm, double FinalHeadingMag, double TdzeFeet) : FlightCommand;

public sealed record HoldAtFixCommand(string FixId, Vector2 FixPositionNm, double InboundHeadingMag = 90.0, bool RightTurns = true) : FlightCommand;

public sealed record GoAroundCommand(double MissedHeadingMag, double MissedAltitudeFeet) : FlightCommand;

public sealed record TakeoffCommand(string RunwayId, double RunwayHeadingMag, double InitialAltitudeFeet, ProcedureDefinition? Sid = null) : FlightCommand;

public sealed record SquawkCommand(string Code) : FlightCommand;

public sealed record IdentCommand() : FlightCommand;

public sealed record CancelPendingCommand() : FlightCommand;
