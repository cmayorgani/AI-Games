namespace EagleLander.Simulation;

public enum FlightControlMode
{
    ClasicoAsistido,
    SimulacionApollo
}

public enum LanderPhase
{
    Ready,
    Running,
    Landed,
    Crashed
}

public enum ProgramAlarm
{
    None,
    Alarm1201,
    Alarm1202
}

public sealed class LandingPad
{
    public int Index { get; init; }
    public double BaseX1 { get; init; }
    public double BaseX2 { get; init; }
    public double BaseY { get; init; }
    public double X1 { get; set; }
    public double X2 { get; set; }
    public double Y { get; set; }
    public int Multiplier { get; init; }
    public bool IsMovingBarge { get; init; }
    public double MotionAmplitude { get; init; }
    public double MotionFrequency { get; init; }
    public double MotionPhase { get; init; }

    public double Width => X2 - X1;
    public double CenterX => (X1 + X2) * 0.5;
    public string Label => IsMovingBarge ? $"BARCAZA x{Multiplier}" : $"PAD x{Multiplier}";

    public void UpdateAtTime(double elapsedSeconds)
    {
        if (!IsMovingBarge)
        {
            X1 = BaseX1;
            X2 = BaseX2;
            Y = BaseY;
            return;
        }

        double offsetX = Math.Sin(elapsedSeconds * MotionFrequency + MotionPhase) * MotionAmplitude;
        double offsetY = Math.Sin(elapsedSeconds * (MotionFrequency * 2.1) + MotionPhase) * 6.0;
        X1 = BaseX1 + offsetX;
        X2 = BaseX2 + offsetX;
        Y = BaseY + offsetY;
    }
}

public readonly record struct BallisticPoint(double X, double Y, double TimeSeconds);

public readonly record struct TelemetrySample(double Time, double Altitude, double VerticalSpeed, double Fuel);

public readonly record struct ControlInput(
    bool Main = false,
    bool Left = false,
    bool Right = false,
    bool ThrottleUp = false,
    bool ThrottleDown = false,
    bool RotateLeft = false,
    bool RotateRight = false);

public sealed record SessionSummary(
    string BodyId,
    string BodyName,
    string SiteName,
    FlightControlMode ControlMode,
    int Seed,
    LanderPhase Phase,
    bool LandedSafely,
    string Reason,
    double ElapsedSeconds,
    double TouchdownVerticalSpeedMps,
    double TouchdownHorizontalSpeedMps,
    double TouchdownTiltDeg,
    double FuelRemainingPercent,
    double DeltaVRemainingMps,
    string PadLabel,
    int PadMultiplier,
    double CenterAccuracy,
    int Score,
    int AlarmsTriggered,
    int AlarmsCleared,
    IReadOnlyList<string> KeyEvents,
    IReadOnlyList<TelemetrySample>? TelemetryLog = null);
