using System.Globalization;

namespace Atc.Simulation;

public sealed record AtcCommandParseResult(
    bool Success,
    Flight? TargetFlight,
    IReadOnlyList<FlightCommand> Commands,
    bool CorrectReadback,
    int? SwitchConfigIndex,
    string Message,
    bool AcknowledgeContact = false,
    bool PerformHandoff = false);

public sealed record TextCommandExecutionResult(
    bool Accepted,
    Flight? TargetFlight,
    string Message);

/// <summary>
/// Parser puro y determinista de comandos ATC en texto libre.
/// Soporta indicativo opcional (usa el vuelo seleccionado si se omite)
/// y comandos compuestos en una sola línea (p. ej. "AUR104 H 270 A 6000 S 190").
/// </summary>
public static class AtcCommandParser
{
    private static readonly HashSet<string> CommandKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "A", "ALT", "CLIMB", "DESC", "C", "FL",
        "H", "HDG", "L", "LEFT", "IZQ", "R", "RIGHT", "DER",
        "S", "SPD", "VEL",
        "D", "DCT", "DIR",
        "HOLD",
        "ILS", "APP",
        "TO", "DESP", "DEP",
        "GA", "GOAROUND",
        "SQ", "SQUAWK",
        "ID", "IDENT",
        "CANCEL", "CXL",
        "FIX", "CORREGIR", "READBACK",
        "CFG", "CONFIG",
        "CON", "CONTACT",
        "HO", "HANDOFF"
    };

    private static readonly string[] CanonicalAutocompleteCommands =
    {
        "A", "ALT", "FL", "CLIMB", "DESC",
        "H", "HDG", "L", "R", "IZQ", "DER",
        "S", "SPD", "VEL",
        "DCT", "DIR", "HOLD",
        "ILS", "APP",
        "TO", "DESP", "DEP",
        "GA", "GOAROUND",
        "SQ", "SQUAWK", "ID", "IDENT",
        "CANCEL", "CXL",
        "FIX", "CORREGIR", "READBACK",
        "CON", "CONTACT",
        "HO", "HANDOFF",
        "CFG", "CONFIG"
    };

    public static IReadOnlyList<string> GetAutocompleteSuggestions(string rawInput, AtcSession session)
    {
        string input = rawInput ?? "";
        bool endsWithSpace = input.Length > 0 && char.IsWhiteSpace(input[^1]);
        string[] tokens = input
            .Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        string prefix = endsWithSpace || tokens.Length == 0 ? "" : tokens[^1];
        string? prevToken = endsWithSpace
            ? (tokens.Length > 0 ? tokens[^1].ToUpperInvariant() : null)
            : (tokens.Length > 1 ? tokens[^2].ToUpperInvariant() : null);

        var candidates = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        void AddIfMatch(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }
            if ((string.IsNullOrEmpty(prefix) || value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                && seen.Add(value))
            {
                candidates.Add(value);
            }
        }

        if (prevToken is "DCT" or "D" or "DIR" or "HOLD")
        {
            foreach (var fix in session.Airport.Fixes
                .OrderByDescending(f => f.IsVor ? 1 : 0)
                .ThenBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
            {
                AddIfMatch(fix.Id);
            }
            return candidates;
        }

        if (prevToken is "ILS" or "APP" or "TO" or "DESP" or "DEP")
        {
            bool forArrival = prevToken is "ILS" or "APP";
            var preferred = forArrival ? session.UnlockedArrivalRunways : session.UnlockedDepartureRunways;
            foreach (var rwyId in preferred)
            {
                AddIfMatch(rwyId);
            }
            foreach (var rwy in session.Airport.Runways.OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase))
            {
                AddIfMatch(rwy.Id);
            }
            return candidates;
        }

        bool isFirstToken = prevToken == null;
        if (isFirstToken)
        {
            foreach (var flight in session.Flights.Where(f => f.IsActive).OrderBy(f => f.Callsign, StringComparer.OrdinalIgnoreCase))
            {
                AddIfMatch(flight.Callsign);
            }
            foreach (var cmd in CanonicalAutocompleteCommands)
            {
                AddIfMatch(cmd);
            }
            return candidates;
        }

        foreach (var cmd in CanonicalAutocompleteCommands)
        {
            AddIfMatch(cmd);
        }

        if (!string.IsNullOrEmpty(prefix))
        {
            foreach (var fix in session.Airport.Fixes
                .OrderByDescending(f => f.IsVor ? 1 : 0)
                .ThenBy(f => f.Id, StringComparer.OrdinalIgnoreCase))
            {
                AddIfMatch(fix.Id);
            }
            foreach (var rwy in session.Airport.Runways.OrderBy(r => r.Id, StringComparer.OrdinalIgnoreCase))
            {
                AddIfMatch(rwy.Id);
            }
        }

        return candidates;
    }

    public static AtcCommandParseResult Parse(string rawInput, AtcSession session, Flight? selectedFlight)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return Fail(null, "Escribe un comando (ej: A 6000 · FL080 · H 270 · S 190 · DCT FIX · ILS). Pulsa F1 para ayuda.");
        }

        string[] tokens = rawInput
            .Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return Fail(null, "Escribe un comando válido. Pulsa F1 para ver la sintaxis.");
        }

        // Comando global de cambio de configuración de pistas (no requiere vuelo)
        if (IsKeyword(tokens[0], "CFG", "CONFIG"))
        {
            if (tokens.Length < 2 || !int.TryParse(tokens[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int cfgNumber))
            {
                return Fail(null, $"Uso: CFG <1..{session.Airport.Configurations.Count}>");
            }

            if (cfgNumber < 1 || cfgNumber > session.Airport.Configurations.Count)
            {
                return Fail(null, $"Configuración fuera de rango. {session.Airport.Icao} tiene {session.Airport.Configurations.Count} configuración(es) (1–{session.Airport.Configurations.Count}).");
            }

            var cfg = session.Airport.Configurations[cfgNumber - 1];
            return new AtcCommandParseResult(
                true,
                null,
                Array.Empty<FlightCommand>(),
                CorrectReadback: false,
                SwitchConfigIndex: cfgNumber - 1,
                Message: $"Cambiar a configuración #{cfgNumber}: {cfg.Name}");
        }

        // Resolver vuelo objetivo (indicativo exacto, sufijo único o vuelo seleccionado)
        int index = 0;
        Flight? target = null;
        string firstUpper = tokens[0].ToUpperInvariant();
        var activeFlights = session.Flights.Where(f => f.IsActive).ToArray();

        var exactMatch = activeFlights.FirstOrDefault(f => string.Equals(f.Callsign, tokens[0], StringComparison.OrdinalIgnoreCase));
        if (exactMatch != null)
        {
            target = exactMatch;
            index = 1;
        }
        else if (!IsCommandToken(firstUpper))
        {
            var suffixMatches = activeFlights
                .Where(f => f.Callsign.EndsWith(tokens[0], StringComparison.OrdinalIgnoreCase))
                .ToArray();
            if (suffixMatches.Length == 1)
            {
                target = suffixMatches[0];
                index = 1;
            }
            else if (suffixMatches.Length > 1)
            {
                string matches = string.Join(", ", suffixMatches.Select(f => f.Callsign));
                return Fail(null, $"Indicativo '{tokens[0]}' ambiguo. Coincide con: {matches}.");
            }
            else if (tokens.Length > 1 && IsCommandToken(tokens[1].ToUpperInvariant()))
            {
                return Fail(null, $"Vuelo '{tokens[0].ToUpperInvariant()}' no encontrado o inactivo.");
            }
        }

        if (target == null)
        {
            if (selectedFlight != null && selectedFlight.IsActive)
            {
                target = selectedFlight;
            }
            else
            {
                return Fail(null, "Selecciona un vuelo o escribe su indicativo al inicio (ej: AUR104 A 6000).");
            }
        }

        if (index >= tokens.Length)
        {
            return Fail(target, $"Falta el comando para {target.Callsign} (ej: {target.Callsign} A 6000).");
        }

        var commands = new List<FlightCommand>();
        var summaryParts = new List<string>();
        bool correctReadback = false;
        bool acknowledgeContact = false;
        bool performHandoff = false;
        double currentTargetHeading = target.TargetHeadingDegrees;

        while (index < tokens.Length)
        {
            string rawCmd = tokens[index++];
            string cmd = rawCmd.ToUpperInvariant();

            // Nivel de vuelo pegado: FL080, FL60, FL120
            if (cmd.StartsWith("FL", StringComparison.Ordinal) && cmd.Length > 2)
            {
                if (!TryParseFlightLevel(cmd, out double flAlt, out string flErr))
                {
                    return Fail(target, flErr);
                }

                commands.Add(new AltitudeCommand(flAlt));
                summaryParts.Add($"FL{flAlt / 100:000} ({flAlt:0} ft)");
                continue;
            }

            switch (cmd)
            {
                case "A":
                case "ALT":
                case "CLIMB":
                case "DESC":
                case "C":
                case "FL":
                    {
                        if (index >= tokens.Length)
                        {
                            return Fail(target, $"Falta la altitud después de {cmd}. Ej: {cmd} 6000 o FL080.");
                        }

                        string altArg = tokens[index++];
                        bool forceFlightLevel = cmd == "FL";
                        if (!TryParseAltitude(altArg, forceFlightLevel, out double altFeet, out string altErr))
                        {
                            return Fail(target, altErr);
                        }

                        commands.Add(new AltitudeCommand(altFeet));
                        summaryParts.Add($"ALT {altFeet:0} ft");
                        break;
                    }

                case "H":
                case "HDG":
                    {
                        if (index >= tokens.Length)
                        {
                            return Fail(target, $"Falta el rumbo después de {cmd}. Ej: {cmd} 270 o {cmd} +15.");
                        }

                        string hdgArg = tokens[index++];
                        if (!TryParseHeading(hdgArg, currentTargetHeading, out double hdg, out string hdgErr))
                        {
                            return Fail(target, hdgErr);
                        }

                        currentTargetHeading = hdg;
                        commands.Add(new HeadingCommand(hdg));
                        summaryParts.Add($"HDG {hdg:000}°");
                        break;
                    }

                case "L":
                case "LEFT":
                case "IZQ":
                case "R":
                case "RIGHT":
                case "DER":
                    {
                        if (index >= tokens.Length || !TryParseDouble(tokens[index++], out double turnDeg) || turnDeg < 1 || turnDeg > 359)
                        {
                            return Fail(target, $"Uso: {cmd} <1..359> (ej: {cmd} 20).");
                        }

                        bool isLeft = cmd is "L" or "LEFT" or "IZQ";
                        double nextHdg = Vector2.NormalizeDegrees(currentTargetHeading + (isLeft ? -turnDeg : turnDeg));
                        currentTargetHeading = nextHdg;
                        commands.Add(new HeadingCommand(nextHdg));
                        summaryParts.Add($"HDG {nextHdg:000}°");
                        break;
                    }

                case "S":
                case "SPD":
                case "VEL":
                    {
                        if (index >= tokens.Length || !TryParseDouble(tokens[index++], out double spd))
                        {
                            return Fail(target, $"Falta la velocidad en nudos después de {cmd} (ej: {cmd} 190).");
                        }

                        if (spd < 80 || spd > 450)
                        {
                            return Fail(target, "Velocidad fuera de rango (80–450 kt IAS).");
                        }

                        commands.Add(new SpeedCommand(spd));
                        summaryParts.Add($"SPD {spd:0} kt");
                        break;
                    }

                case "D":
                case "DCT":
                case "DIR":
                    {
                        if (index >= tokens.Length)
                        {
                            return Fail(target, $"Falta el fix/VOR después de {cmd} (ej: DCT {SampleFixes(session)}).");
                        }

                        string arg = tokens[index++];
                        // Si el usuario escribe "D 5000" o "D FL060", interpretarlo como descenso de altitud
                        if (cmd == "D" && TryParseAltitude(arg, forceFlightLevel: false, out double descAlt, out _))
                        {
                            commands.Add(new AltitudeCommand(descAlt));
                            summaryParts.Add($"ALT {descAlt:0} ft");
                            break;
                        }

                        var fix = session.Airport.FindFix(arg);
                        if (fix == null)
                        {
                            return Fail(target, $"Fix/VOR '{arg.ToUpperInvariant()}' no encontrado en {session.Airport.Icao}. Disponibles: {SampleFixes(session)}.");
                        }

                        var fixPos = session.Projection.ToLocalNm(fix.Coordinate);
                        commands.Add(new DirectToFixCommand(fix.Id, fixPos));
                        summaryParts.Add($"DCT {fix.Id}");
                        break;
                    }

                case "HOLD":
                    {
                        NavFix? holdFix = null;
                        if (index < tokens.Length && !IsTurnDirection(tokens[index]) && !IsCommandToken(tokens[index].ToUpperInvariant()))
                        {
                            var found = session.Airport.FindFix(tokens[index]);
                            if (found == null)
                            {
                                return Fail(target, $"Fix/VOR '{tokens[index].ToUpperInvariant()}' no encontrado para HOLD. Disponibles: {SampleFixes(session)}.");
                            }

                            holdFix = found;
                            index++;
                        }

                        bool rightTurns = true;
                        if (index < tokens.Length && IsTurnDirection(tokens[index]))
                        {
                            string dir = tokens[index++].ToUpperInvariant();
                            rightTurns = dir is "R" or "RIGHT" or "DER";
                        }

                        holdFix ??= session.Airport.Fixes
                            .OrderByDescending(fx => fx.IsVor ? 1 : 0)
                            .ThenBy(fx => session.Projection.ToLocalNm(fx.Coordinate).DistanceTo(target.Position))
                            .FirstOrDefault();

                        if (holdFix == null)
                        {
                            return Fail(target, $"No hay fixes/VOR disponibles en {session.Airport.Icao}.");
                        }

                        var posNm = session.Projection.ToLocalNm(holdFix.Coordinate);
                        double inbound = session.Projection.BearingMagnetic(target.Position, posNm);
                        commands.Add(new HoldAtFixCommand(holdFix.Id, posNm, inbound, rightTurns));
                        summaryParts.Add($"HOLD {holdFix.Id} {(rightTurns ? "R" : "L")}");
                        break;
                    }

                case "ILS":
                case "APP":
                    {
                        string? explicitRwy = null;
                        if (index < tokens.Length && !IsCommandToken(tokens[index].ToUpperInvariant()))
                        {
                            explicitRwy = tokens[index++];
                        }

                        var rwy = ResolveRunway(session, target, explicitRwy, forArrival: true, out string rwyErr);
                        if (rwy == null)
                        {
                            return Fail(target, rwyErr);
                        }

                        commands.Add(new ClearApproachCommand(
                            rwy.Id,
                            session.Projection.ToLocalNm(rwy.ThresholdCoordinate),
                            rwy.HeadingMag,
                            rwy.TdzeFeet));
                        summaryParts.Add($"ILS {rwy.Id}");
                        break;
                    }

                case "TO":
                case "DESP":
                case "DEP":
                    {
                        string? explicitRwy = null;
                        if (index < tokens.Length && !IsCommandToken(tokens[index].ToUpperInvariant()))
                        {
                            explicitRwy = tokens[index++];
                        }

                        var rwy = ResolveRunway(session, target, explicitRwy, forArrival: false, out string rwyErr);
                        if (rwy == null)
                        {
                            return Fail(target, rwyErr);
                        }

                        var sid = session.Airport.FindProcedure(target.AssignedProcedureId) ?? session.Airport.Sids.FirstOrDefault();
                        commands.Add(new TakeoffCommand(rwy.Id, rwy.HeadingMag, session.Airport.ElevationFeet + 6000, sid));
                        summaryParts.Add($"DESP {rwy.Id}");
                        break;
                    }

                case "GA":
                case "GOAROUND":
                    {
                        var rwy = session.Airport.FindRunway(target.AssignedRunwayId);
                        double missedHdg = rwy?.Ils?.MissedHeadingMag ?? target.HeadingDegrees;
                        double missedAlt = rwy?.Ils?.MissedAltitudeFeet ?? (session.Airport.ElevationFeet + 4000);
                        commands.Add(new GoAroundCommand(missedHdg, missedAlt));
                        summaryParts.Add("GA");
                        break;
                    }

                case "SQ":
                case "SQUAWK":
                    {
                        if (index >= tokens.Length)
                        {
                            return Fail(target, "Falta código squawk de 4 dígitos octales (ej: SQ 2410).");
                        }

                        string code = tokens[index++];
                        if (code.Length != 4 || !code.All(c => c is >= '0' and <= '7'))
                        {
                            return Fail(target, $"Squawk '{code}' inválido. Debe tener 4 dígitos entre 0 y 7 (ej: SQ 2410).");
                        }

                        commands.Add(new SquawkCommand(code));
                        summaryParts.Add($"SQ {code}");
                        break;
                    }

                case "ID":
                case "IDENT":
                    commands.Add(new IdentCommand());
                    summaryParts.Add("IDENT");
                    break;

                case "CANCEL":
                case "CXL":
                    commands.Add(new CancelPendingCommand());
                    summaryParts.Add("CANCEL");
                    break;

                case "FIX":
                case "CORREGIR":
                case "READBACK":
                    correctReadback = true;
                    summaryParts.Add("FIX");
                    break;

                case "CON":
                case "CONTACT":
                    acknowledgeContact = true;
                    summaryParts.Add("CON");
                    break;

                case "HO":
                case "HANDOFF":
                    performHandoff = true;
                    summaryParts.Add("HO");
                    break;

                default:
                    return Fail(target, $"Comando no reconocido: '{rawCmd}'. Pulsa F1 para ver la guía de comandos.");
            }
        }

        string msg = $"{target.Callsign}: {string.Join(" · ", summaryParts)}";
        return new AtcCommandParseResult(true, target, commands, correctReadback, SwitchConfigIndex: null, msg, acknowledgeContact, performHandoff);
    }

    private static bool IsCommandToken(string upper)
    {
        if (CommandKeywords.Contains(upper))
        {
            return true;
        }
        return upper.StartsWith("FL", StringComparison.Ordinal) && upper.Length > 2 && upper.Skip(2).All(char.IsDigit);
    }

    private static bool IsKeyword(string token, string k1, string k2) =>
        string.Equals(token, k1, StringComparison.OrdinalIgnoreCase)
        || string.Equals(token, k2, StringComparison.OrdinalIgnoreCase);

    private static bool IsTurnDirection(string token) =>
        token.Equals("L", StringComparison.OrdinalIgnoreCase)
        || token.Equals("LEFT", StringComparison.OrdinalIgnoreCase)
        || token.Equals("IZQ", StringComparison.OrdinalIgnoreCase)
        || token.Equals("R", StringComparison.OrdinalIgnoreCase)
        || token.Equals("RIGHT", StringComparison.OrdinalIgnoreCase)
        || token.Equals("DER", StringComparison.OrdinalIgnoreCase);

    private static bool TryParseFlightLevel(string flToken, out double altitudeFeet, out string error)
    {
        altitudeFeet = 0;
        string digits = flToken.Substring(2);
        if (!int.TryParse(digits, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fl))
        {
            error = $"Nivel de vuelo '{flToken}' inválido (ej: FL080, FL120).";
            return false;
        }

        altitudeFeet = fl * 100.0;
        if (altitudeFeet < 1000 || altitudeFeet > 40000)
        {
            error = "Altitud fuera de rango (1000–40000 ft o FL010–FL400).";
            return false;
        }

        error = "";
        return true;
    }

    private static bool TryParseAltitude(string rawArg, bool forceFlightLevel, out double altitudeFeet, out string error)
    {
        altitudeFeet = 0;
        string upper = rawArg.ToUpperInvariant();
        if (upper.StartsWith("FL", StringComparison.Ordinal) && upper.Length > 2)
        {
            return TryParseFlightLevel(upper, out altitudeFeet, out error);
        }

        if (!TryParseDouble(rawArg, out double value))
        {
            error = $"Altitud '{rawArg}' inválida (ej: A 6000, FL080).";
            return false;
        }

        altitudeFeet = forceFlightLevel || value <= 400 ? value * 100.0 : value;
        if (altitudeFeet < 1000 || altitudeFeet > 40000)
        {
            error = "Altitud fuera de rango (1000–40000 ft o FL010–FL400).";
            return false;
        }

        error = "";
        return true;
    }

    private static bool TryParseHeading(string rawArg, double referenceHeading, out double headingDegrees, out string error)
    {
        headingDegrees = 0;
        bool isRelative = rawArg.StartsWith('+') || rawArg.StartsWith('-');
        if (!TryParseDouble(rawArg, out double value))
        {
            error = $"Rumbo '{rawArg}' inválido (ej: H 270, H +15, H -20).";
            return false;
        }

        if (isRelative)
        {
            if (Math.Abs(value) < 1 || Math.Abs(value) > 359)
            {
                error = "Ajuste de rumbo relativo fuera de rango (±1° a ±359°).";
                return false;
            }
            headingDegrees = Vector2.NormalizeDegrees(referenceHeading + value);
        }
        else
        {
            if (value < 0 || value > 360)
            {
                error = "Rumbo fuera de rango (0°–360°).";
                return false;
            }
            headingDegrees = Vector2.NormalizeDegrees(value);
        }

        error = "";
        return true;
    }

    private static bool TryParseDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);

    private static RunwayDefinition? ResolveRunway(
        AtcSession session,
        Flight target,
        string? explicitRwy,
        bool forArrival,
        out string error)
    {
        if (!string.IsNullOrWhiteSpace(explicitRwy))
        {
            var found = session.Airport.FindRunway(explicitRwy);
            if (found == null)
            {
                string valid = string.Join(", ", session.Airport.Runways.Select(r => r.Id));
                error = $"Pista '{explicitRwy.ToUpperInvariant()}' no existe en {session.Airport.Icao}. Pistas: {valid}.";
                return null;
            }

            error = "";
            return found;
        }

        string? fallbackId = target.AssignedRunwayId
            ?? (forArrival
                ? session.UnlockedArrivalRunways.FirstOrDefault() ?? session.ActiveConfiguration.Arrivals.FirstOrDefault()
                : session.UnlockedDepartureRunways.FirstOrDefault() ?? session.ActiveConfiguration.Departures.FirstOrDefault());

        var rwy = session.Airport.FindRunway(fallbackId);
        if (rwy == null)
        {
            error = $"No hay pista disponible para {(forArrival ? "aproximación" : "despegue")}.";
            return null;
        }

        error = "";
        return rwy;
    }

    private static string SampleFixes(AtcSession session) =>
        string.Join(", ", session.Airport.Fixes
            .OrderByDescending(f => f.IsVor ? 1 : 0)
            .Take(5)
            .Select(f => f.Id));

    private static AtcCommandParseResult Fail(Flight? target, string message) =>
        new(false, target, Array.Empty<FlightCommand>(), CorrectReadback: false, SwitchConfigIndex: null, message);
}
