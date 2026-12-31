namespace Atc.Simulation;

public sealed record AirportValidationResult(bool IsValid, IReadOnlyList<string> Errors);

public static class AirportValidator
{
    private static readonly HashSet<string> ValidLegTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "IF", "TF", "CF", "VA", "VM", "HM"
    };

    private static readonly HashSet<string> ValidZoneKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        "Prohibited", "Restricted", "Danger", "VolcanicTfr"
    };

    public static AirportValidationResult Validate(AirportDefinition airport)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(airport.Icao) || airport.Icao.Length != 4)
        {
            errors.Add("El código OACI debe tener exactamente 4 caracteres.");
        }

        if (airport.LatLon is not { Length: 2 })
        {
            errors.Add("latLon debe contener [lat, lon].");
        }

        if (airport.Runways.Count == 0)
        {
            errors.Add("El aeropuerto debe definir al menos una pista.");
        }

        if (airport.Configurations.Count == 0)
        {
            errors.Add("El aeropuerto debe definir al menos una configuración operativa.");
        }

        if (string.IsNullOrWhiteSpace(airport.Region))
        {
            errors.Add("El aeropuerto debe especificar su región/zona mundial.");
        }

        if (airport.EffectivePhysicalRunways < 1)
        {
            errors.Add("El aeropuerto debe tener al menos 1 pista física.");
        }

        var fixIds = new HashSet<string>(airport.Fixes.Select(f => f.Id), StringComparer.OrdinalIgnoreCase);
        var runwayIds = new HashSet<string>(airport.Runways.Select(r => r.Id), StringComparer.OrdinalIgnoreCase);

        foreach (var runway in airport.Runways)
        {
            if (runway.ThresholdLatLon is not { Length: 2 })
            {
                errors.Add($"Pista {runway.Id}: thresholdLatLon inválido.");
            }

            if (runway.LengthFeet <= 0)
            {
                errors.Add($"Pista {runway.Id}: longitud inválida.");
            }

            if (runway.Ils != null)
            {
                if (!fixIds.Contains(runway.Ils.FafFix))
                {
                    errors.Add($"Pista {runway.Id}: FAF '{runway.Ils.FafFix}' no existe en fixes.");
                }

                if (!fixIds.Contains(runway.Ils.IafFix))
                {
                    errors.Add($"Pista {runway.Id}: IAF '{runway.Ils.IafFix}' no existe en fixes.");
                }

                if (!fixIds.Contains(runway.Ils.MissedFix))
                {
                    errors.Add($"Pista {runway.Id}: fix frustrada '{runway.Ils.MissedFix}' no existe en fixes.");
                }
            }
        }

        foreach (var config in airport.Configurations)
        {
            foreach (var rwy in config.Arrivals.Concat(config.Departures))
            {
                if (!runwayIds.Contains(rwy))
                {
                    errors.Add($"Configuración '{config.Name}': pista '{rwy}' no existe.");
                }
            }
        }

        ValidateProcedures(airport.Stars, "STAR", fixIds, runwayIds, errors);
        ValidateProcedures(airport.Sids, "SID", fixIds, runwayIds, errors);
        ValidateProcedures(airport.Approaches, "IAP", fixIds, runwayIds, errors);

        // Validar cobertura completa 0-360° de MSA
        for (int bearing = 0; bearing < 360; bearing += 5)
        {
            bool covered = airport.MsaSectors.Any(s =>
            {
                double from = Vector2.NormalizeDegrees(s.FromBearing);
                double to = s.ToBearing >= 360.0 ? 360.0 : Vector2.NormalizeDegrees(s.ToBearing);
                return from <= to
                    ? bearing >= from && bearing <= to
                    : bearing >= from || bearing <= to;
            });

            if (!covered)
            {
                errors.Add($"MSA sin cobertura en el rumbo {bearing:000}°.");
                break;
            }
        }

        foreach (var zone in airport.ExclusionZones)
        {
            if (!ValidZoneKinds.Contains(zone.Kind))
            {
                errors.Add($"Zona '{zone.Id}': tipo '{zone.Kind}' no reconocido.");
            }

            if (zone.FloorFeet > zone.CeilingFeet)
            {
                errors.Add($"Zona '{zone.Id}': piso ({zone.FloorFeet}) > techo ({zone.CeilingFeet}).");
            }

            bool hasPolygon = zone.Polygon is { Length: >= 3 };
            bool hasCircle = zone.Center is { Length: 2 } && zone.RadiusNm is > 0;
            if (!hasPolygon && !hasCircle)
            {
                errors.Add($"Zona '{zone.Id}': requiere polígono (>=3 puntos) o círculo válido.");
            }
        }

        return new AirportValidationResult(errors.Count == 0, errors);
    }

    private static void ValidateProcedures(
        IReadOnlyList<ProcedureDefinition> procedures,
        string kind,
        HashSet<string> fixIds,
        HashSet<string> runwayIds,
        List<string> errors)
    {
        foreach (var proc in procedures)
        {
            if (proc.Legs.Count == 0)
            {
                errors.Add($"{kind} '{proc.Id}': no tiene tramos.");
            }

            foreach (var rwy in proc.Runways)
            {
                if (!runwayIds.Contains(rwy))
                {
                    errors.Add($"{kind} '{proc.Id}': pista '{rwy}' no existe.");
                }
            }

            foreach (var leg in proc.Legs)
            {
                if (!ValidLegTypes.Contains(leg.LegType))
                {
                    errors.Add($"{kind} '{proc.Id}': tipo de tramo '{leg.LegType}' inválido.");
                }

                if (!string.IsNullOrWhiteSpace(leg.FixId) && !fixIds.Contains(leg.FixId))
                {
                    errors.Add($"{kind} '{proc.Id}': fix '{leg.FixId}' no existe.");
                }

                if (leg.LegType.Equals("TF", StringComparison.OrdinalIgnoreCase) && string.IsNullOrWhiteSpace(leg.FixId))
                {
                    errors.Add($"{kind} '{proc.Id}': tramo TF requiere fixId.");
                }
            }
        }
    }
}
