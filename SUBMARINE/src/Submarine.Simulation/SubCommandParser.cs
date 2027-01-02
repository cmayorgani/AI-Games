using System.Globalization;

namespace Submarine.Simulation;

/// <summary>
/// Parser determinista de comandos de puente para Submarine.
/// Admite órdenes compuestas en una sola línea (ej: "R 270 P 140 V 1/3 SILENCIO").
/// </summary>
public static class SubCommandParser
{
    public static SubCommandResult Execute(string rawInput, SubmarineSession session, string? selectedContactDesignator = null)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return new SubCommandResult(false, "Escribe una orden (ej: R 270 · P 140 · V 1/3 · PERI · SILENCIO · PING · FUEGO).");
        }

        string[] tokens = rawInput
            .Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
        {
            return new SubCommandResult(false, "Orden vacía. Pulsa F1 para ver la lista de comandos.");
        }

        var done = new List<string>();
        int idx = 0;
        while (idx < tokens.Length)
        {
            string rawCmd = tokens[idx++];
            string cmd = rawCmd.ToUpperInvariant();

            switch (cmd)
            {
                case "R":
                case "HDG":
                case "RUMBO":
                    {
                        if (idx >= tokens.Length)
                        {
                            return new SubCommandResult(false, $"Falta rumbo tras {cmd} (ej: R 270 o R +15).");
                        }
                        string arg = tokens[idx++];
                        bool relative = arg.StartsWith('+') || arg.StartsWith('-');
                        if (!TryParseDouble(arg, out double val))
                        {
                            return new SubCommandResult(false, $"Rumbo '{arg}' inválido.");
                        }
                        double target = relative
                            ? Vec2.NormalizeDegrees(session.Player.TargetHeadingDeg + val)
                            : Vec2.NormalizeDegrees(val);
                        session.SetTargetHeading(target);
                        done.Add($"RUMBO {target:000}°");
                        break;
                    }

                case "IZQ":
                case "L":
                case "LEFT":
                case "DER":
                case "D":
                case "RIGHT":
                    {
                        if (idx >= tokens.Length || !TryParseDouble(tokens[idx++], out double delta) || delta < 1 || delta > 359)
                        {
                            return new SubCommandResult(false, $"Uso: {cmd} <1..359> (ej: {cmd} 30).");
                        }
                        bool left = cmd is "IZQ" or "L" or "LEFT";
                        double target = Vec2.NormalizeDegrees(session.Player.TargetHeadingDeg + (left ? -delta : delta));
                        session.SetTargetHeading(target);
                        done.Add($"RUMBO {target:000}°");
                        break;
                    }

                case "P":
                case "PROF":
                case "DEPTH":
                    {
                        if (idx >= tokens.Length || !TryParseDouble(tokens[idx++], out double depth))
                        {
                            return new SubCommandResult(false, $"Falta profundidad en metros tras {cmd} (ej: P 140).");
                        }
                        session.SetTargetDepth(depth);
                        done.Add($"PROF {Math.Max(0.0, depth):0}m");
                        break;
                    }

                case "SUP":
                case "SURFACE":
                    session.SetPeriscope(false);
                    session.SetTargetDepth(0.0);
                    done.Add("SUPERFICIE (0m)");
                    break;

                case "PERI":
                case "PERISCOPIO":
                    session.SetTargetDepth(15.0);
                    session.SetPeriscope(true);
                    done.Add("COTA PERISCÓPICA (15m)");
                    break;

                case "BAJARPERI":
                    session.SetPeriscope(false);
                    done.Add("PERISCOPIO ARRIADO");
                    break;

                case "VER":
                    {
                        if (idx >= tokens.Length)
                        {
                            return new SubCommandResult(false, "Uso: VER <grados|+d|-d> (ej: VER 090 o VER +15).");
                        }
                        string arg = tokens[idx++];
                        bool relative = arg.StartsWith('+') || arg.StartsWith('-');
                        if (!TryParseDouble(arg, out double val))
                        {
                            return new SubCommandResult(false, $"Marcación de periscopio '{arg}' inválida.");
                        }
                        double target = relative
                            ? Vec2.NormalizeDegrees(session.Player.PeriscopeBearingDeg + val)
                            : Vec2.NormalizeDegrees(val);
                        session.SetPeriscopeBearing(target);
                        done.Add($"PERISCOPIO {target:000}°");
                        break;
                    }

                case "CRASH":
                case "EMERGENCIA":
                    session.CrashDive();
                    done.Add("INMERSIÓN RÁPIDA");
                    break;

                case "TERMO":
                case "TERMOCLINA":
                    {
                        double underLayer = Math.Min(session.Theater.SeabedDepthMeters - 20.0, session.Theater.ThermoclineBottomMeters + 25.0);
                        session.SetTargetDepth(underLayer);
                        done.Add($"BAJO TERMOCLINA ({underLayer:0}m)");
                        break;
                    }

                case "V":
                case "SPD":
                case "VEL":
                    {
                        if (idx >= tokens.Length)
                        {
                            return new SubCommandResult(false, $"Falta telégrafo tras {cmd}: ALTO, 1/3, 2/3, EST, FLANCO (o 0..4).");
                        }
                        string arg = tokens[idx++].ToUpperInvariant();
                        TelegraphSpeed? tel = arg switch
                        {
                            "0" or "ALTO" or "STOP" => TelegraphSpeed.Alto,
                            "1" or "1/3" or "UNTERCIO" => TelegraphSpeed.UnTercio,
                            "2" or "2/3" or "DOSTERCIOS" => TelegraphSpeed.DosTercios,
                            "3" or "EST" or "ESTANDAR" or "STD" => TelegraphSpeed.Estandar,
                            "4" or "FLANCO" or "FLANK" or "FULL" => TelegraphSpeed.Flanco,
                            _ => null
                        };
                        if (!tel.HasValue)
                        {
                            return new SubCommandResult(false, $"Velocidad '{arg}' inválida. Usa: ALTO, 1/3, 2/3, EST, FLANCO (o 0–4).");
                        }
                        session.SetTelegraph(tel.Value);
                        done.Add($"TEL {tel.Value}");
                        break;
                    }

                case "SILENCIO":
                case "RIG":
                    session.ToggleSilentRunning();
                    done.Add(session.Player.SilentRunning ? "SILENCIO ON" : "SILENCIO OFF");
                    break;

                case "PING":
                case "SONAR":
                    {
                        var pingRes = session.EmitActivePing();
                        if (!pingRes.Accepted)
                        {
                            return pingRes;
                        }
                        done.Add("PING ACTIVO");
                        break;
                    }

                case "SNORKEL":
                    {
                        var snRes = session.ToggleSnorkel();
                        if (!snRes.Accepted)
                        {
                            return snRes;
                        }
                        done.Add(session.Player.SnorkelUp ? "SNORKEL ON" : "SNORKEL OFF");
                        break;
                    }

                case "BOMBAS":
                case "ACHIQUE":
                    session.ToggleBilgePumps();
                    done.Add(session.Player.BilgePumpsActive ? "BOMBAS ON" : "BOMBAS OFF");
                    break;

                case "REPARAR":
                case "DC":
                    {
                        var rRes = session.StartDamageControl();
                        if (!rRes.Accepted)
                        {
                            return rRes;
                        }
                        done.Add("CONTROL DE DAÑOS");
                        break;
                    }

                case "SEÑUELO":
                case "SENUELO":
                case "DECOY":
                case "CM":
                    {
                        var dRes = session.DeployDecoy();
                        if (!dRes.Accepted)
                        {
                            return dRes;
                        }
                        done.Add("SEÑUELO LANZADO");
                        break;
                    }

                case "FUEGO":
                case "FIRE":
                    {
                        int? tube = null;
                        string? contact = selectedContactDesignator;
                        double? manualBearing = null;

                        if (idx < tokens.Length && int.TryParse(tokens[idx], NumberStyles.Integer, CultureInfo.InvariantCulture, out int maybeNum))
                        {
                            if (maybeNum >= 1 && maybeNum <= session.SubSpec.TubeCount)
                            {
                                tube = maybeNum;
                                idx++;
                            }
                            else
                            {
                                manualBearing = Vec2.NormalizeDegrees(maybeNum);
                                contact = null;
                                idx++;
                            }
                        }

                        if (idx < tokens.Length && !IsKnownKeyword(tokens[idx]))
                        {
                            string targetTok = tokens[idx++];
                            if (TryParseDouble(targetTok, out double b))
                            {
                                manualBearing = Vec2.NormalizeDegrees(b);
                                contact = null;
                            }
                            else
                            {
                                contact = targetTok.ToUpperInvariant();
                            }
                        }

                        var fRes = session.FireTorpedo(tube, contact, manualBearing);
                        if (!fRes.Accepted)
                        {
                            return fRes;
                        }
                        done.Add(fRes.Message);
                        break;
                    }

                case "GUIAR":
                case "WIRE":
                    {
                        if (idx + 1 >= tokens.Length ||
                            !int.TryParse(tokens[idx++], NumberStyles.Integer, CultureInfo.InvariantCulture, out int torpId) ||
                            !TryParseDouble(tokens[idx++], out double newHdg))
                        {
                            return new SubCommandResult(false, "Uso: GUIAR <idTorpedo> <rumbo> [profundidad]");
                        }
                        double? newDepth = null;
                        if (idx < tokens.Length && TryParseDouble(tokens[idx], out double dVal))
                        {
                            newDepth = dVal;
                            idx++;
                        }
                        var wRes = session.SteerWireTorpedo(torpId, newHdg, newDepth);
                        if (!wRes.Accepted)
                        {
                            return wRes;
                        }
                        done.Add(wRes.Message);
                        break;
                    }

                default:
                    return new SubCommandResult(false, $"Comando no reconocido: '{rawCmd}'. Pulsa F1 para ver la guía de puente.");
            }
        }

        return new SubCommandResult(true, string.Join(" · ", done));
    }

    private static bool IsKnownKeyword(string token) => token.ToUpperInvariant() is
        "R" or "HDG" or "RUMBO" or "IZQ" or "L" or "LEFT" or "DER" or "D" or "RIGHT" or
        "P" or "PROF" or "DEPTH" or "SUP" or "SURFACE" or "PERI" or "PERISCOPIO" or "BAJARPERI" or "VER" or
        "CRASH" or "EMERGENCIA" or "TERMO" or "TERMOCLINA" or
        "V" or "SPD" or "VEL" or "SILENCIO" or "RIG" or "PING" or "SONAR" or
        "SNORKEL" or "BOMBAS" or "REPARAR" or "DC" or "ACHIQUE" or
        "SEÑUELO" or "SENUELO" or "DECOY" or "CM" or "FUEGO" or "FIRE" or "GUIAR" or "WIRE";

    private static bool TryParseDouble(string text, out double value) =>
        double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}
