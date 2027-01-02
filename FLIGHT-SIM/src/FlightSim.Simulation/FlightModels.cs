using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace FlightSim.Simulation;

public readonly record struct Vec3(double X, double Y, double Z)
{
    public static readonly Vec3 Zero = new(0, 0, 0);
    public static readonly Vec3 UnitX = new(1, 0, 0);
    public static readonly Vec3 UnitY = new(0, 1, 0);
    public static readonly Vec3 UnitZ = new(0, 0, 1);

    public double LengthSquared => X * X + Y * Y + Z * Z;
    public double Length => Math.Sqrt(LengthSquared);

    public Vec3 Normalized()
    {
        double len = Length;
        return len > 1e-9 ? new Vec3(X / len, Y / len, Z / len) : Zero;
    }

    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
    public static Vec3 operator *(Vec3 a, double s) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator *(double s, Vec3 a) => new(a.X * s, a.Y * s, a.Z * s);
    public static Vec3 operator /(Vec3 a, double s) => new(a.X / s, a.Y / s, a.Z / s);

    public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

    public static Vec3 Cross(Vec3 a, Vec3 b) => new(
        a.Y * b.Z - a.Z * b.Y,
        a.Z * b.X - a.X * b.Z,
        a.X * b.Y - a.Y * b.X);

    public static double Distance(Vec3 a, Vec3 b) => (a - b).Length;

    public static double HorizontalDistance(Vec3 a, Vec3 b)
    {
        double dx = a.X - b.X;
        double dz = a.Z - b.Z;
        return Math.Sqrt(dx * dx + dz * dz);
    }

    public static Vec3 HeadingForward(double headingDeg)
    {
        double rad = headingDeg * Math.PI / 180.0;
        return new Vec3(Math.Sin(rad), 0.0, -Math.Cos(rad));
    }

    public static Vec3 HeadingRight(double headingDeg)
    {
        double rad = headingDeg * Math.PI / 180.0;
        return new Vec3(Math.Cos(rad), 0.0, Math.Sin(rad));
    }
}

public static class FlightUnits
{
    public const double MsToKnots = 1.94384449;
    public const double KnotsToMs = 1.0 / MsToKnots;
    public const double MetersToFeet = 3.2808399;
    public const double FeetToMeters = 1.0 / MetersToFeet;
    public const double MsToFpm = 196.850394;
    public const double MetersToNm = 1.0 / 1852.0;
    public const double NmToMeters = 1852.0;
    public const double DegToRad = Math.PI / 180.0;
    public const double RadToDeg = 180.0 / Math.PI;
    public const double Gravity = 9.80665;
    public const double SeaLevelDensity = 1.225;

    public static double NormalizeHeading(double deg)
    {
        double h = deg % 360.0;
        if (h < 0.0) h += 360.0;
        return h;
    }

    public static double WrapAngle180(double deg)
    {
        double a = (deg + 180.0) % 360.0;
        if (a < 0.0) a += 360.0;
        return a - 180.0;
    }

    public static double AirDensity(double altitudeMeters)
    {
        double h = Math.Max(0.0, altitudeMeters);
        return SeaLevelDensity * Math.Exp(-h / 8500.0);
    }
}

public readonly struct AttitudeFrame
{
    public Vec3 Forward { get; }
    public Vec3 Right { get; }
    public Vec3 Up { get; }

    public AttitudeFrame(Vec3 forward, Vec3 right, Vec3 up)
    {
        var f = forward.Normalized();
        if (f.LengthSquared < 1e-6) f = new Vec3(0, 0, -1);

        var r = right - Vec3.Dot(right, f) * f;
        if (r.LengthSquared < 1e-6)
        {
            r = Vec3.Cross(f, Vec3.UnitY);
            if (r.LengthSquared < 1e-6) r = Vec3.UnitX;
        }
        r = r.Normalized();

        var u = Vec3.Cross(r, f).Normalized();
        Forward = f;
        Right = r;
        Up = u;
    }

    public static AttitudeFrame FromEuler(double headingDeg, double pitchDeg, double rollDeg)
    {
        var frame = new AttitudeFrame(
            Vec3.HeadingForward(headingDeg),
            Vec3.HeadingRight(headingDeg),
            Vec3.UnitY);
        return frame
            .RotatePitch(pitchDeg * FlightUnits.DegToRad)
            .RotateRoll(rollDeg * FlightUnits.DegToRad);
    }

    public AttitudeFrame RotatePitch(double radians)
    {
        double c = Math.Cos(radians);
        double s = Math.Sin(radians);
        var f = Forward * c + Up * s;
        var u = Up * c - Forward * s;
        return new AttitudeFrame(f, Right, u);
    }

    public AttitudeFrame RotateRoll(double radians)
    {
        double c = Math.Cos(radians);
        double s = Math.Sin(radians);
        var r = Right * c - Up * s;
        var u = Up * c + Right * s;
        return new AttitudeFrame(Forward, r, u);
    }

    public AttitudeFrame RotateYaw(double radians)
    {
        double c = Math.Cos(radians);
        double s = Math.Sin(radians);
        var f = Forward * c + Right * s;
        var r = Right * c - Forward * s;
        return new AttitudeFrame(f, r, Up);
    }

    public AttitudeFrame ApplyLocalRates(double pitchRateRad, double rollRateRad, double yawRateRad, double dt)
    {
        return RotatePitch(pitchRateRad * dt)
            .RotateYaw(yawRateRad * dt)
            .RotateRoll(rollRateRad * dt);
    }

    public double PitchDeg => Math.Asin(Math.Clamp(Forward.Y, -1.0, 1.0)) * FlightUnits.RadToDeg;

    public double HeadingDeg
    {
        get
        {
            if (Forward.X * Forward.X + Forward.Z * Forward.Z < 1e-6)
            {
                return FlightUnits.NormalizeHeading(Math.Atan2(-Up.X, Up.Z) * FlightUnits.RadToDeg);
            }
            return FlightUnits.NormalizeHeading(Math.Atan2(Forward.X, -Forward.Z) * FlightUnits.RadToDeg);
        }
    }

    public double RollDeg
    {
        get
        {
            double sinRoll = -Vec3.Dot(Right, Vec3.UnitY);
            double cosRoll = Vec3.Dot(Up, Vec3.UnitY);
            if (Math.Abs(sinRoll) < 1e-6 && Math.Abs(cosRoll) < 1e-6) return 0.0;
            return Math.Atan2(sinRoll, cosRoll) * FlightUnits.RadToDeg;
        }
    }
}

public enum AircraftId
{
    Cessna172 = 0,
    TwinTurboprop = 1,
    CommercialJet = 2,
    TacticalFighter = 3
}

public enum WeatherKind
{
    Despejado = 0,
    Nublado = 1,
    NieblaILS = 2,
    Tormenta = 3
}

public enum TimeOfDay
{
    Dia = 0,
    Atardecer = 1,
    Noche = 2
}

public enum FlightMode
{
    FreeFlight = 0,
    FlightSchool = 1,
    Challenge = 2
}

public enum FlightPhase
{
    Preflight = 0,
    Takeoff = 1,
    Climb = 2,
    Cruise = 3,
    Approach = 4,
    Final = 5,
    Landed = 6,
    TacticalPatrol = 7,
    Crashed = 8
}

public enum FlightEventKind
{
    Info = 0,
    Atc = 1,
    Warning = 2,
    Gpws = 3,
    Touchdown = 4,
    GearToggle = 5,
    FlapsToggle = 6,
    ObjectiveMet = 7,
    TargetLocked = 8,
    TargetIntercepted = 9,
    Victory = 10,
    Crash = 11
}

public sealed record AircraftSpec(
    AircraftId Id,
    string Name,
    string ShortName,
    string Role,
    double MassKg,
    double WingAreaM2,
    double AspectRatio,
    double OswaldE,
    double MaxThrustN,
    double AfterburnerMultiplier,
    double Cl0,
    double ClAlphaPerRad,
    double ClMaxClean,
    double ClFlapBonus,
    double StallAoaDeg,
    double Cd0,
    double CdFlap,
    double CdGear,
    double CdSpoiler,
    double CruiseSpeedKt,
    double ApproachSpeedKt,
    double StallSpeedKt,
    double VneKt,
    double MaxPitchRateDeg,
    double MaxRollRateDeg,
    double MaxYawRateDeg,
    double PitchDamping,
    double RollDamping,
    double YawDamping,
    double WheelHeightM,
    double BrakeDecelMs2,
    bool HasRetractableGear,
    bool HasReverseThrust,
    bool HasSpoilers,
    bool HasAfterburner,
    bool HasMilitaryRadar,
    int FlapDetents,
    double MaxLandingFpm,
    double MaxG);

public sealed record RunwayDef(
    string Id,
    double CenterX,
    double CenterZ,
    double ElevationM,
    double HeadingDeg,
    double LengthM,
    double WidthM,
    bool HasIls,
    string IlsFreq)
{
    public Vec3 Center => new(CenterX, ElevationM, CenterZ);
    public Vec3 Forward => Vec3.HeadingForward(HeadingDeg);
    public Vec3 Right => Vec3.HeadingRight(HeadingDeg);
    public Vec3 ThresholdStart => Center - Forward * (LengthM * 0.5);
    public Vec3 ThresholdEnd => Center + Forward * (LengthM * 0.5);
    public Vec3 TouchdownZone => ThresholdStart + Forward * Math.Min(300.0, LengthM * 0.22);
    public Vec3 PapiPosition => TouchdownZone - Right * (WidthM * 0.5 + 14.0);
}

public sealed record AirportDef(
    string Icao,
    string Name,
    double CenterX,
    double CenterZ,
    double ElevationM,
    double ApronRadiusM,
    RunwayDef Runway);

public sealed record RegionDef(
    string Id,
    string Name,
    string Description,
    int Seed,
    double BaseElevationM,
    double MaxTerrainHeightM,
    bool HasCitySkyline,
    bool HasOcean,
    double DefaultCrosswindKt,
    string BiomeStyle,
    IReadOnlyList<AirportDef> Airports);

public sealed record WaypointDef(
    string Name,
    Vec3 Position,
    double CaptureRadiusM,
    double TargetAltitudeM);

public sealed record NavWaypoint(
    string Name,
    Vec3 Position,
    double TargetAltitudeM,
    bool IsAirport = false);

public sealed class AiTrafficAircraft
{
    public int Id { get; init; }
    public string Callsign { get; init; } = "";
    public Vec3 Center { get; init; }
    public double SemiMajorM { get; init; }
    public double SemiMinorM { get; init; }
    public double AltitudeM { get; init; }
    public double OrbitAngleRad { get; set; }
    public double SpeedMs { get; init; }
    public double OrientationRad { get; init; }
    public Vec3 Position { get; set; }
    public double HeadingDeg { get; set; }
}

public sealed record ReplaySample(
    double Time,
    Vec3 Pos,
    double PitchDeg,
    double RollDeg,
    double HeadingDeg,
    bool GearDown);

public sealed record LessonDef(
    int Index,
    string Id,
    string Title,
    string Summary,
    string ObjectiveHint,
    AircraftId RecommendedAircraft,
    string RegionId,
    WeatherKind Weather,
    TimeOfDay Time,
    bool StartAirborne,
    double StartAltM,
    double StartSpeedKt,
    double StartOffsetBackM);

public sealed record ChallengeDef(
    int Index,
    string Id,
    string Title,
    string Summary,
    string ObjectiveHint,
    AircraftId Aircraft,
    string RegionId,
    WeatherKind Weather,
    TimeOfDay Time,
    bool IsTactical,
    bool StartAirborne,
    double StartAltM,
    double StartSpeedKt,
    double StartOffsetBackM,
    double WindSpeedKt,
    double WindFromDeg,
    bool FailEngineAfterTakeoff);

public sealed class AutopilotState
{
    public bool Enabled { get; set; }
    public bool HeadingHold { get; set; }
    public bool AltHold { get; set; }
    public bool AutoThrottle { get; set; }
    public bool ApproachIls { get; set; }
    public double TargetHeadingDeg { get; set; }
    public double TargetAltitudeFt { get; set; } = 3000.0;
    public double TargetVsFpm { get; set; }
    public double TargetSpeedKt { get; set; } = 115.0;
}

public sealed class NavState
{
    public string ActiveAirportIcao { get; set; } = "";
    public string ActiveRunwayId { get; set; } = "";
    public bool IlsActive { get; set; }
    public bool LocalizerValid { get; set; }
    public bool GlideslopeValid { get; set; }
    public double LocalizerDots { get; set; }
    public double GlideslopeDots { get; set; }
    public double VorRadialDeg { get; set; }
    public double BearingToRunwayDeg { get; set; }
    public double DmeNm { get; set; }
    public double CrossTrackErrorM { get; set; }
    public double GlideAngleDeg { get; set; }
    public int PapiWhiteCount { get; set; } = 2;
    public string ActiveWaypointName { get; set; } = "";
    public double WaypointDistNm { get; set; }
    public double WaypointBearingDeg { get; set; }
}

public sealed class AtcState
{
    public string Frequency { get; set; } = "118.40";
    public string LastMessage { get; set; } = "";
    public FlightPhase Phase { get; set; } = FlightPhase.Preflight;
    public int MessageSequence { get; set; }
}

public sealed class TacticalTarget
{
    public int Id { get; set; }
    public string Callsign { get; set; } = "";
    public Vec3 Position { get; set; }
    public Vec3 Velocity { get; set; }
    public double HeadingDeg { get; set; }
    public double AltitudeM { get; set; }
    public bool Intercepted { get; set; }
    public double RangeNm { get; set; }
    public double BearingDeg { get; set; }
    public double RelativeBearingDeg { get; set; }
    public double ClosureKt { get; set; }
    public bool InLockCone { get; set; }
}

public sealed record LandingGrade(
    string Grade,
    string Label,
    double TouchdownFpm,
    double CenterlineOffsetM,
    double TouchdownZoneOffsetM,
    double RollAtTouchdownDeg,
    string AirportIcao,
    string RunwayId,
    bool OnRunway,
    int Score);

public sealed record FlightEvent(
    FlightEventKind Kind,
    string Message,
    double TimeSec);

public sealed record FlightLaunchConfig(
    FlightMode Mode,
    AircraftId Aircraft,
    string RegionId,
    WeatherKind Weather,
    TimeOfDay Time,
    int CurriculumIndex = 0,
    int Seed = 2026);

public struct ControlInput
{
    public double Pitch { get; set; }
    public double Roll { get; set; }
    public double Yaw { get; set; }
    public double ThrottleDelta { get; set; }
    public double TrimDelta { get; set; }
    public bool Brakes { get; set; }
    public double? SetThrottle { get; set; }
}

public sealed class ProgressSave
{
    public HashSet<string> CompletedLessons { get; set; } = new();
    public HashSet<string> CompletedChallenges { get; set; } = new();
    public Dictionary<string, string> BestGrades { get; set; } = new();
    public double TotalFlightMinutes { get; set; }
    public int TotalLandings { get; set; }
    public int TotalIntercepts { get; set; }

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static ProgressSave LoadFromFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                var loaded = JsonSerializer.Deserialize<ProgressSave>(File.ReadAllText(path), JsonOptions);
                if (loaded != null) return loaded;
            }
        }
        catch
        {
            // Ignore corrupt save safely
        }
        return new ProgressSave();
    }

    public void SaveToFile(string path)
    {
        try
        {
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir)) Directory.CreateDirectory(dir);
            File.WriteAllText(path, JsonSerializer.Serialize(this, JsonOptions));
        }
        catch
        {
            // Ignore write failures in headless/sandboxed runs
        }
    }
}
