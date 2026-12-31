using F1.Simulation;

namespace F1.Simulation.Tests;

public class CircuitAndSplineTests
{
    [Fact]
    public void All24Circuits_PassValidatorAndHaveUniqueIds()
    {
        Assert.Equal(24, CircuitCatalog.All.Count);
        var result = CircuitValidator.ValidateCatalog(CircuitCatalog.All);
        Assert.True(result.IsValid, string.Join("\n", result.Errors));
    }

    [Fact]
    public void All24Circuits_HaveRealMetadataAndIconicCornerLabels()
    {
        var monza = CircuitCatalog.GetById("monza");
        Assert.Equal(5.793, monza.LengthKm, 3);
        Assert.Equal(11, monza.Turns);
        Assert.Equal(2, monza.DrsZones);
        Assert.Equal(53, monza.Laps);
        Assert.Contains(monza.CornerLabels, c => c.Name.Contains("Parabolica"));

        var spa = CircuitCatalog.GetById("spa");
        Assert.Equal(7.004, spa.LengthKm, 3);
        Assert.Equal(19, spa.Turns);
        Assert.Equal(44, spa.Laps);
        Assert.Contains(spa.CornerLabels, c => c.Name.Contains("Eau Rouge"));

        var suzuka = CircuitCatalog.GetById("suzuka");
        Assert.True(suzuka.AllowsBridgeCrossing);
        Assert.Equal(5.807, suzuka.LengthKm, 3);
        Assert.Contains(suzuka.CornerLabels, c => c.Name.Contains("130R"));

        var mexico = CircuitCatalog.GetById("mexico");
        Assert.Equal(2240, mexico.AltitudeM);
        Assert.Contains(mexico.CornerLabels, c => c.Name.Contains("Foro Sol"));

        var monaco = CircuitCatalog.GetById("monaco");
        Assert.Equal(3.337, monaco.LengthKm, 3);
        Assert.Equal(78, monaco.Laps);
        Assert.Contains(monaco.CornerLabels, c => c.Name.Contains("Loews"));

        var silverstone = CircuitCatalog.GetById("silverstone");
        Assert.Contains(silverstone.CornerLabels, c => c.Name.Contains("Maggotts"));

        var montreal = CircuitCatalog.GetById("montreal");
        Assert.Contains(montreal.CornerLabels, c => c.Name.Contains("Muro de los Campeones"));

        var interlagos = CircuitCatalog.GetById("interlagos");
        Assert.Contains(interlagos.CornerLabels, c => c.Name.Contains("Senna"));
    }

    [Fact]
    public void Spline_ClosedContinuityAndTargetLengthMatch()
    {
        var circuit = CircuitCatalog.GetById("melbourne");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);

        Assert.InRange(spline.TotalLengthM, circuit.LengthM - 5.0, circuit.LengthM + 5.0);
        var start = spline.SampleAt(0.0);
        var wrap = spline.SampleAt(1.0);
        Assert.True(start.Position.DistanceTo(wrap.Position) < 0.01);
        Assert.True(start.Tangent.Dot(wrap.Tangent) > 0.999);
    }

    [Fact]
    public void Spline_ProjectPoint_RecoversNormalizedTAndSignedLateralOffset()
    {
        var circuit = CircuitCatalog.GetById("bahrain");
        var spline = new TrackSpline(circuit.ControlPoints, 320, circuit.LengthM);

        double expectedT = 0.42;
        double expectedLat = 4.2;
        var point = spline.PointAtOffset(expectedT, expectedLat);
        var proj = spline.ProjectPoint(point);

        Assert.InRange(proj.NormalizedT, expectedT - 0.01, expectedT + 0.01);
        Assert.InRange(proj.LateralOffsetM, expectedLat - 0.5, expectedLat + 0.5);
    }

    [Fact]
    public void Validator_RejectsInvalidCircuitMetadata()
    {
        var bad = CircuitCatalog.GetById("monza") with
        {
            LengthKm = 1.2,
            Turns = 4,
            Laps = 10,
            DrsZones = 3 // No coincide con DrsRanges.Count (2)
        };
        var res = CircuitValidator.Validate(bad);
        Assert.False(res.IsValid);
        Assert.True(res.Errors.Count >= 4);
    }
}
