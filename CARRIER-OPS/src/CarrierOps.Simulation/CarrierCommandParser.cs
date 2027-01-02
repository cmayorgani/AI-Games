using System.Globalization;

namespace CarrierOps.Simulation;

public static class CarrierCommandParser
{
    public const string AllCommandsHelp =
        "R <0..360> · V <nudos> · ALVIENTO · SUBIR [id] · CAT [id] [cat] · LANZAR [cat] · " +
        "RECUPERAR [id] · WAVEOFF · POWER · REDUCIR · IZQ · DER · CARGA [id] <CAP|ATAQUE|RECON> · " +
        "CISTERNA · DEFENSA · INTERCEPTAR [id] · ASW · BOMBEROS · " +
        "CASO <I|II|III> · CLIMA <visMN> <techoFt> <mar0-9> · HORA <0..24> · " +
        "DIFICULTAD <CADETE|AVIADOR|ALMIRANTE> · EMERGENCIA [id] <HIDR|FUEGO|FUEL|DANO> · " +
        "VELSIM <1..8> · PAUSA · HORARIO · LSO · ESTADO · AYUDA";

    public static CarrierCommandResult Execute(string rawInput, CarrierSession session, int? selectedAircraftId = null)
    {
        if (string.IsNullOrWhiteSpace(rawInput))
        {
            return new CarrierCommandResult(false, "Escribe una orden (ej: ALVIENTO · SUBIR · CAT · LANZAR · RECUPERAR · DEFENSA · ASW).");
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

                case "POWER":
                case "SUBIR_SENDA":
                    {
                        var r = session.IssueLsoCall(LsoCallKind.Power);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "REDUCIR":
                case "BAJAR_SENDA":
                case "EASY":
                    {
                        var r = session.IssueLsoCall(LsoCallKind.Easy);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "IZQ":
                case "LEFT":
                    {
                        var r = session.IssueLsoCall(LsoCallKind.ComeLeft);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "DER":
                case "RIGHT":
                    {
                        var r = session.IssueLsoCall(LsoCallKind.ComeRight);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "INTERCEPTAR":
                case "INTERCEPT":
                case "CAP":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        var r = session.DispatchCapIntercept(aid);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "CARGA":
                case "LOADOUT":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        if (!aid.HasValue)
                        {
                            var first = session.Aircraft.FirstOrDefault(a => a.Status != AircraftStatus.Lost);
                            aid = first?.Id;
                        }
                        if (!aid.HasValue || i >= tokens.Length)
                            return new CarrierCommandResult(false, "Uso: CARGA [id] <CAP|ATAQUE|RECON>");
                        string lv = tokens[i++].ToUpperInvariant();
                        SortieLoadout? loadout = lv switch
                        {
                            "CAP" or "AIRE" or "DEF" => SortieLoadout.Cap,
                            "ATAQUE" or "STRIKE" or "ATQ" => SortieLoadout.Strike,
                            "RECON" or "RCN" or "ISR" => SortieLoadout.Recon,
                            _ => null
                        };
                        if (loadout == null)
                            return new CarrierCommandResult(false, "Uso: CARGA [id] <CAP|ATAQUE|RECON>");
                        var r = session.SetAircraftLoadout(aid.Value, loadout.Value);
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

                case "ASW":
                case "TORPEDO":
                case "SUB":
                    {
                        var r = session.NeutralizeSubmarine();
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

                case "CASO":
                case "CASE":
                    {
                        if (i >= tokens.Length) return new CarrierCommandResult(false, "Uso: CASO <I|II|III|1|2|3>");
                        string val = tokens[i++].ToUpperInvariant();
                        CaseProcedure? cp = val switch
                        {
                            "1" or "I" or "CASEI" => CaseProcedure.CaseI,
                            "2" or "II" or "CASEII" => CaseProcedure.CaseII,
                            "3" or "III" or "CASEIII" => CaseProcedure.CaseIII,
                            _ => null
                        };
                        if (cp == null) return new CarrierCommandResult(false, "Uso: CASO <I|II|III|1|2|3>");
                        done.Add(session.SetCase(cp.Value).Message);
                        break;
                    }

                case "CLIMA":
                case "WEATHER":
                    {
                        if (i + 2 >= tokens.Length ||
                            !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double vis) ||
                            !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double ceil) ||
                            !int.TryParse(tokens[i++], NumberStyles.Integer, CultureInfo.InvariantCulture, out int sea))
                            return new CarrierCommandResult(false, "Uso: CLIMA <visMN> <techoFt> <mar0-9>");
                        session.SetWeather(vis, ceil, sea);
                        done.Add($"Clima {vis:0.#}MN/{ceil:0}ft/Mar{Math.Clamp(sea, 0, 9)} (req {session.RequiredCase})");
                        break;
                    }

                case "HORA":
                case "TIME":
                    {
                        if (i >= tokens.Length || !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double hr))
                            return new CarrierCommandResult(false, "Uso: HORA <0..24>");
                        session.SetClockHours(hr);
                        done.Add($"Hora {session.FormatClock()} ({(session.Weather.Night ? "Noche" : "Día")})");
                        break;
                    }

                case "DIFICULTAD":
                case "DIFF":
                    {
                        if (i >= tokens.Length) return new CarrierCommandResult(false, "Uso: DIFICULTAD <CADETE|AVIADOR|ALMIRANTE>");
                        string dv = tokens[i++].ToUpperInvariant();
                        Difficulty? d = dv switch
                        {
                            "CADETE" or "1" or "EASY" => Difficulty.Cadete,
                            "AVIADOR" or "2" or "NORMAL" => Difficulty.Aviador,
                            "ALMIRANTE" or "3" or "HARD" => Difficulty.Almirante,
                            _ => null
                        };
                        if (d == null) return new CarrierCommandResult(false, "Uso: DIFICULTAD <CADETE|AVIADOR|ALMIRANTE>");
                        session.SetDifficulty(d.Value);
                        done.Add($"Dificultad: {d.Value}");
                        break;
                    }

                case "EMERGENCIA":
                case "MAYDAY":
                    {
                        int? aid = TryReadOptionalInt(tokens, ref i) ?? selectedAircraftId;
                        if (!aid.HasValue)
                        {
                            var air = session.Aircraft.FirstOrDefault(a => a.Status is AircraftStatus.Airborne or AircraftStatus.MarshalStack or AircraftStatus.FinalApproach or AircraftStatus.BingoFuel);
                            aid = air?.Id;
                        }
                        if (!aid.HasValue || i >= tokens.Length)
                            return new CarrierCommandResult(false, "Uso: EMERGENCIA [id] <HIDR|FUEGO|FUEL|DANO>");
                        string ev = tokens[i++].ToUpperInvariant();
                        EmergencyKind kind = ev switch
                        {
                            "HIDR" or "HYD" or "HIDRAULICA" => EmergencyKind.HydraulicFailure,
                            "FUEGO" or "FIRE" or "MOTOR" => EmergencyKind.EngineFire,
                            "FUEL" or "COMBUSTIBLE" or "BINGO" => EmergencyKind.LowFuel,
                            "DANO" or "DAÑO" or "DAMAGE" => EmergencyKind.Damaged,
                            _ => EmergencyKind.None
                        };
                        if (kind == EmergencyKind.None) return new CarrierCommandResult(false, "Tipo inválido. Usa: HIDR, FUEGO, FUEL o DANO.");
                        var r = session.DeclareEmergency(aid.Value, kind);
                        if (!r.Accepted) return r;
                        done.Add(r.Message);
                        break;
                    }

                case "VELSIM":
                case "SPEED":
                    {
                        if (i >= tokens.Length || !double.TryParse(tokens[i++], NumberStyles.Float, CultureInfo.InvariantCulture, out double sc))
                            return new CarrierCommandResult(false, "Uso: VELSIM <1..8>");
                        session.SetTimeScale(sc);
                        done.Add($"Velocidad sim x{session.TimeScale:0.#}");
                        break;
                    }

                case "PAUSA":
                case "PAUSE":
                    session.SetPaused(!session.Paused);
                    done.Add(session.Paused ? "Simulación EN PAUSA" : "Simulación REANUDADA");
                    break;

                case "CONTINUAR":
                case "RESUME":
                    session.SetPaused(false);
                    done.Add("Simulación REANUDADA");
                    break;

                case "HORARIO":
                case "SCHEDULE":
                    done.Add(session.GetScheduleSummary());
                    break;

                case "LSO":
                    done.Add(session.GetLsoSummary());
                    break;

                case "ESTADO":
                case "STATUS":
                    done.Add($"HDG {session.ShipHeadingDeg:000}° · WOD {session.WindOverDeckKnots:0}kt · {session.CaseMode} (req {session.RequiredCase}) · Impactos {session.ShipHits}/3 · AWACS +{session.AwacsBonusRangeNm}MN · EW {(session.JammingActive ? "ACTIVO" : "OFF")}");
                    break;

                case "AYUDA":
                case "HELP":
                    done.Add(AllCommandsHelp);
                    break;

                default:
                    return new CarrierCommandResult(false, $"Comando no reconocido: '{raw}'. Escribe AYUDA o pulsa F1.");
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
