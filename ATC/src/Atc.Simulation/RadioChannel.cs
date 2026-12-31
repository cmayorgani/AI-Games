namespace Atc.Simulation;

public enum RadioSpeaker
{
    Atc,
    Pilot,
    System
}

public sealed record RadioMessage(
    double TimeSeconds,
    RadioSpeaker Speaker,
    string Callsign,
    string Text,
    bool IsReadbackError = false,
    bool IsPriority = false);

public sealed class RadioChannel
{
    private readonly Queue<(double ReadyAt, RadioMessage Message)> _queue = new();
    private readonly List<RadioMessage> _history = new();
    private readonly int _maxHistory;
    private double _busyUntilSeconds;

    public RadioChannel(int maxHistory = 80)
    {
        _maxHistory = maxHistory;
    }

    public IReadOnlyList<RadioMessage> History => _history;

    public bool IsBusy(double currentTimeSeconds) => currentTimeSeconds < _busyUntilSeconds;

    public void Enqueue(double currentTimeSeconds, RadioSpeaker speaker, string callsign, string text, double durationSeconds = 1.6, bool isReadbackError = false, bool isPriority = false)
    {
        double start = Math.Max(currentTimeSeconds, _busyUntilSeconds);
        double readyAt = start + durationSeconds * 0.4;
        _busyUntilSeconds = start + durationSeconds;
        _queue.Enqueue((readyAt, new RadioMessage(readyAt, speaker, callsign, text, isReadbackError, isPriority)));
    }

    public void AddImmediate(double currentTimeSeconds, RadioSpeaker speaker, string callsign, string text, bool isPriority = false)
    {
        AppendHistory(new RadioMessage(currentTimeSeconds, speaker, callsign, text, false, isPriority));
    }

    public void Update(double currentTimeSeconds)
    {
        while (_queue.Count > 0 && _queue.Peek().ReadyAt <= currentTimeSeconds)
        {
            var (_, msg) = _queue.Dequeue();
            AppendHistory(msg);
        }
    }

    public void Clear()
    {
        _queue.Clear();
        _history.Clear();
        _busyUntilSeconds = 0;
    }

    private void AppendHistory(RadioMessage message)
    {
        _history.Add(message);
        if (_history.Count > _maxHistory)
        {
            _history.RemoveAt(0);
        }
    }
}
