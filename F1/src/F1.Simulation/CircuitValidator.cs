namespace F1.Simulation;

public sealed record CircuitValidationResult(bool IsValid, IReadOnlyList<string> Errors)
{
    public static CircuitValidationResult Ok() => new(true, Array.Empty<string>());
}

public static class CircuitValidator
{
    public static CircuitValidationResult Validate(CircuitDefinition circuit)
    {
        var errors = new List<string>();

        if (string.IsNullOrWhiteSpace(circuit.Id))
        {
            errors.Add("El Id del circuito no puede estar vacío.");
        }
        if (circuit.LengthKm <= 2.0)
        {
            errors.Add($"{circuit.Id}: longitud ({circuit.LengthKm:0.000} km) debe ser > 2.0 km.");
        }
        if (circuit.LengthM <= 0.0)
        {
            errors.Add($"{circuit.Id}: LengthM debe ser positivo.");
        }
        if (circuit.Turns < 8)
        {
            errors.Add($"{circuit.Id}: número de curvas ({circuit.Turns}) debe ser >= 8.");
        }
        if (circuit.Laps < 30)
        {
            errors.Add($"{circuit.Id}: número de vueltas ({circuit.Laps}) debe ser >= 30.");
        }
        if (circuit.TrackWidthM < 8.0)
        {
            errors.Add($"{circuit.Id}: ancho de pista ({circuit.TrackWidthM} m) demasiado estrecho.");
        }
        if (circuit.DrsRanges.Count != circuit.DrsZones)
        {
            errors.Add($"{circuit.Id}: DrsRanges.Count ({circuit.DrsRanges.Count}) no coincide con DrsZones ({circuit.DrsZones}).");
        }
        for (int i = 0; i < circuit.DrsRanges.Count; i++)
        {
            var drs = circuit.DrsRanges[i];
            if (drs.StartT < 0.0 || drs.StartT >= 1.0 || drs.EndT < 0.0 || drs.EndT >= 1.0 || drs.DetectionT < 0.0 || drs.DetectionT >= 1.0)
            {
                errors.Add($"{circuit.Id}: rango DRS #{i + 1} fuera de [0, 1).");
            }
            if (Math.Abs(drs.EndT - drs.StartT) < 1e-4)
            {
                errors.Add($"{circuit.Id}: rango DRS #{i + 1} tiene longitud nula.");
            }
        }
        if (circuit.SectorSplits.Count != 2 || circuit.SectorSplits[0] <= 0.0 || circuit.SectorSplits[0] >= circuit.SectorSplits[1] || circuit.SectorSplits[1] >= 1.0)
        {
            errors.Add($"{circuit.Id}: SectorSplits debe tener exactamente 2 cortes válidos en (0, 1).");
        }
        if (circuit.ControlPoints.Count < 4)
        {
            errors.Add($"{circuit.Id}: se requieren al menos 4 puntos de control.");
        }

        // Verificar puntos duplicados
        for (int i = 0; i < circuit.ControlPoints.Count; i++)
        {
            for (int j = i + 1; j < circuit.ControlPoints.Count; j++)
            {
                if (circuit.ControlPoints[i].DistanceTo(circuit.ControlPoints[j]) < 1.0)
                {
                    errors.Add($"{circuit.Id}: puntos de control duplicados ({i} y {j}).");
                }
            }
        }

        // Verificar que el spline cerrado sea válido y no degenerado
        if (circuit.ControlPoints.Count >= 4 && circuit.LengthM > 0)
        {
            try
            {
                var spline = new TrackSpline(circuit.ControlPoints, 160, circuit.LengthM);
                if (double.IsNaN(spline.TotalLengthM) || spline.TotalLengthM <= 0.0)
                {
                    errors.Add($"{circuit.Id}: spline degenerado.");
                }
                else if (Math.Abs(spline.TotalLengthM - circuit.LengthM) > 10.0)
                {
                    errors.Add($"{circuit.Id}: longitud del spline ({spline.TotalLengthM:0.0} m) no coincide con LengthM ({circuit.LengthM:0.0} m).");
                }

                if (!circuit.AllowsBridgeCrossing && HasSelfIntersection(spline))
                {
                    errors.Add($"{circuit.Id}: el trazado tiene auto-intersección (solo permitido con AllowsBridgeCrossing=true).");
                }
            }
            catch (Exception ex)
            {
                errors.Add($"{circuit.Id}: error al construir spline: {ex.Message}");
            }
        }

        return new CircuitValidationResult(errors.Count == 0, errors);
    }

    public static CircuitValidationResult ValidateCatalog(IReadOnlyList<CircuitDefinition> circuits)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var c in circuits)
        {
            if (!ids.Add(c.Id))
            {
                errors.Add($"Id de circuito duplicado: {c.Id}");
            }

            var res = Validate(c);
            if (!res.IsValid)
            {
                errors.AddRange(res.Errors);
            }
        }

        return new CircuitValidationResult(errors.Count == 0, errors);
    }

    private static bool HasSelfIntersection(TrackSpline spline)
    {
        int n = spline.Samples.Count;
        for (int i = 0; i < n; i++)
        {
            var a1 = spline.Samples[i].Position;
            var a2 = spline.Samples[(i + 1) % n].Position;

            for (int j = i + 2; j < n; j++)
            {
                if (i == 0 && j == n - 1)
                {
                    continue;
                }
                var b1 = spline.Samples[j].Position;
                var b2 = spline.Samples[(j + 1) % n].Position;
                if (SegmentsIntersect(a1, a2, b1, b2))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool SegmentsIntersect(Vec2 p1, Vec2 p2, Vec2 p3, Vec2 p4)
    {
        double d1 = (p4 - p3).Cross(p1 - p3);
        double d2 = (p4 - p3).Cross(p2 - p3);
        double d3 = (p2 - p1).Cross(p3 - p1);
        double d4 = (p2 - p1).Cross(p4 - p1);

        return ((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) &&
               ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0));
    }
}
