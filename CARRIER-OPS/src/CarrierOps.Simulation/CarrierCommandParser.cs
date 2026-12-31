using System.Globalization;

namespace CarrierOps.Simulation;

public static class CarrierCommandParser
{
    public static CarrierCommandResult Execute(string rawInput, CarrierSession session, int? selectedAircraftId = null)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return new CarrierCommandResult(false, "Escribe una orden (ej: ALVIENTO · R 270 · V 25 · SUBIR · CAT · LANZAR · RECUPERAR · DEFENSA).");
        }

        string[] tokens = rawInput.Split(new[] { ' ', '\t', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var done = new List<string>();
        int i = 0;

        while (i < tokens.Length)
        {
            string raw = tokens[i++];
            string cmd = raw.ToUpperInvariant();

            switch (cmd)
            {
                case "R":
                case "HDG":
                case "RUMBO":
                    if (i >= tokens.Length || !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double hdg))
                        return new CarrierCommandResult(false, "Uso: R <0..360>");
                    session.SetTargetHeading(hdg);
                    done.Add($"RUMBO {Vec2.NormalizeDeg(hdg):000}°");
                    break;

                case "V":
                case "SPD":
                case "VEL":
                    if (i >= tokens.Length || !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double spd))
                        return new CarrierCommandResult(false, "Uso: V <nudos>");
                    session.SetTargetSpeed(spd);
                    done.Add($"VEL {spd:0} kt");
                    break;

                case "ALVIENTO":
                case "WIND":
                    session.TurnIntoWind();
                    done.Add($"PROA AL VIENTO ({session.TargetShipHeadingDeg:000}° / {session.TargetShipSpeedKnots:0} kt)");
                    break;

                case "SUBIR":
                case "ELEV":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        var r = session.MoveHangarToDeck(aid);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "CAT":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        int? catNum = TryReadOptionalInt(tokens, ref i);
                        var r = session.StageOnCatapult(aid, catNum);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "LANZAR":
                case "LAUNCH":
                    {
                        int? catNum = TryReadOptionalInt(tokens, ref i);
                        var r = session.LaunchCatapult(catNum);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "RECUPERAR":
                case "RECOVER":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        var r = session.ClearToLand(aid);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "WAVEOFF":
                case "ABORTAR":
                    {
                        var r = session.WaveOffFinal();
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "CISTERNA":
                case "REFUEL":
                    {
                        var r = session.RefuelBingoWithTanker();
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "DEFENSA":
                case "SAM":
                case "CIWS":
                    {
                        var r = session.FirePointDefense();
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "BOMBEROS":
                case "FIRE":
                    {
                        var r = session.ExtinguishDeckFire();
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                default:
                    return new CarrierCommandResult(false, $"Comando no reconocido: '{raw}'. Pulsa F1 para ayuda.");
            }
        }

        return new CarrierCommandResult(true, string.Join(" · ", done));
    }

    private static int? TryReadOptionalInt(string[] tokens, ref int idx)
    {
        if (idx < tokens.Length && int.TryParse(tokens[idx], NumberStyles.Integer, CultureInfo.InvariantCulture, out int val))
        {
            idx++;
            return val;
        }
        return null;
    }
}
