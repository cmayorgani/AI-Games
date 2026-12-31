namespace Atc.Simulation;

public sealed class FixedStepSimulation
{
    public const double FixedStepSeconds = 0.1;
    public const double MaxRealDeltaSeconds = 0.25;
    private readonly IReadOnlyCollection<Flight> _flights;
    private double _accumulator;

    public FixedStepSimulation(IReadOnlyCollection<Flight> flights)
    {
        _flights = flights;
    }

    public double ElapsedSeconds { get; private set; }
    public bool Paused { get; private set; }
    public double TimeScale { get; private set; } = 1.0;

    public void SetPaused(bool paused) => Paused = paused;

    public void SetTimeScale(double timeScale)
    {
        if (timeScale is >= 0.25 and <= 8.0)
        {
            TimeScale = timeScale;
        }
    }

    public void Update(double realSeconds)
    {
        if (Paused || realSeconds <= 0)
        {
            return;
        }

        double clampedDelta = Math.Min(realSeconds, MaxRealDeltaSeconds);
        _accumulator += clampedDelta * TimeScale;
        while (_accumulator >= FixedStepSeconds)
        {
            foreach (var flight in _flights)
            {
                flight.Advance(FixedStepSeconds, null, null, null, ElapsedSeconds);
            }

            ElapsedSeconds += FixedStepSeconds;
            _accumulator -= FixedStepSeconds;
        }
    }
}
