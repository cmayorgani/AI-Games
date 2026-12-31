namespace Atc.Simulation;

public sealed record CommandResult(bool Accepted, string Message, FlightCommand? Command = null);
