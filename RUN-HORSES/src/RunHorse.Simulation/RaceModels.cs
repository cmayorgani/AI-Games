namespace RunHorse.Simulation;

public enum RaceMode
{
    SorteoJusto,
    GrandPrixTactico
}

public enum TournamentFormat
{
    SingleRace = 1,
    Cup3 = 3,
    Cup5 = 5
}

public enum RacePhase
{
    Setup,
    Opening,
    MidRace,
    FinalStretch,
    Finished
}

public sealed record LocalPlayerEntry(
    string Name,
    string HorseId,
    PaceStyle Pace = PaceStyle.Acecho);

public sealed class RunnerState
{
    public HorseProfile Profile { get; init; } = HorseCatalog.All[0];
    public string DisplayName { get; set; } = string.Empty;
    public int Lane { get; init; }
    public int LaneNumber => Lane + 1;
    public PaceStyle Pace { get; set; } = PaceStyle.Acecho;
    public bool IsPlayerSelected { get; set; }
    public string? PlayerOwnerName { get; set; }

    public double DistanceMeters { get; set; }
    public double Progress { get; set; }
    public double CurrentSpeedMps { get; set; }
    public double Stamina { get; set; } = 100.0;
    public double MaxStamina { get; init; } = 100.0;
    public double StaminaRatio => MaxStamina <= 0 ? 0 : Math.Clamp(Stamina / MaxStamina, 0.0, 1.0);

    public bool IsDrafting { get; set; }
    public bool IsBonked { get; set; }
    public bool IsSprinting { get; set; }
    public double SprintTimeRemaining { get; set; }
    public double StridePhase { get; set; }

    public int Rank { get; set; }
    public bool Finished { get; set; }
    public long FinishTimeMs { get; set; }
    public double BodiesBehindLeader { get; set; }

    // Parámetros internos de ritmo / sorteo justo
    internal int FairTargetRank { get; set; }
    internal double FairBaseMultiplier { get; set; } = 1.0;
    internal double WavePhaseA { get; set; }
    internal double WavePhaseB { get; set; }
    internal double WaveAmplitude { get; set; }
    internal double TacticalAptitude { get; set; } = 1.0;
    internal double SprintCooldownSeconds { get; set; }
    internal bool BonkAnnounced { get; set; }
    internal bool SurgeAnnounced { get; set; }
}

public sealed record FinishResult(
    int Rank,
    string HorseId,
    string DisplayName,
    string ColorHex,
    SilkPattern Pattern,
    int Lane,
    long FinishTimeMs,
    long GapMs,
    double BodiesBehind);

public sealed record PhotoFinishRunnerSnapshot(
    string HorseId,
    int Lane,
    double Progress,
    double CurrentSpeedMps,
    double Stamina,
    bool IsSprinting,
    bool IsBonked,
    bool IsDrafting,
    int Rank);

public sealed record PhotoFinishFrame(
    long RaceTimeMs,
    IReadOnlyList<PhotoFinishRunnerSnapshot> Runners);

public sealed record StandingsRow(
    string Key,
    string Label,
    string HorseId,
    string ColorHex,
    bool IsPlayer,
    int Points,
    int Wins,
    int Podiums,
    int Races);

public sealed record CommentaryEntry(
    long RaceTimeMs,
    string PhaseTag,
    string Text);

public sealed record SessionSummary(
    RaceMode Mode,
    TournamentFormat Format,
    int RaceNumber,
    int TotalRaces,
    TrackConfig Track,
    IReadOnlyList<FinishResult> LastRaceResults,
    IReadOnlyList<StandingsRow> Standings,
    string ChampionLabel,
    bool IsCupComplete);
