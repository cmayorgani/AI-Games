namespace Atc.Simulation;

public enum SquawkKind
{
    Standard,
    Emergency7700,
    Nordo7600,
    Hijack7500,
    Vfr1200Or7000,
    Ifr2000,
    Uas7400,
    Military7777,
    PsrOnly
}

public sealed class TransponderState
{
    public const double IdentDurationSeconds = 10.0;

    public TransponderState(string code = "2000", bool modeCEnabled = true, bool psrOnly = false)
    {
        if (!psrOnly && !IsValidOctalCode(code))
        {
            throw new ArgumentException($"Código squawk octal inválido: '{code}'.", nameof(code));
        }

        Code = psrOnly ? "----" : code;
        ModeCEnabled = !psrOnly && modeCEnabled;
        PsrOnly = psrOnly;
    }

    public string Code { get; private set; }
    public bool ModeCEnabled { get; private set; }
    public bool PsrOnly { get; private set; }
    public double IdentRemainingSeconds { get; private set; }
    public bool IsIdentActive => IdentRemainingSeconds > 0;

    public SquawkKind Kind => PsrOnly
        ? SquawkKind.PsrOnly
        : Code switch
        {
            "7700" => SquawkKind.Emergency7700,
            "7600" => SquawkKind.Nordo7600,
            "7500" => SquawkKind.Hijack7500,
            "1200" or "7000" => SquawkKind.Vfr1200Or7000,
            "2000" => SquawkKind.Ifr2000,
            "7400" => SquawkKind.Uas7400,
            "7777" => SquawkKind.Military7777,
            _ => SquawkKind.Standard
        };

    public string? BadgeText => Kind switch
    {
        SquawkKind.Emergency7700 => "EMRG 7700",
        SquawkKind.Nordo7600 => "RDOF 7600",
        SquawkKind.Hijack7500 => "HIJK 7500",
        SquawkKind.Uas7400 => "UAS 7400",
        SquawkKind.Military7777 => "MIL 7777",
        SquawkKind.Vfr1200Or7000 => $"VFR {Code}",
        SquawkKind.PsrOnly => "PSR ONLY",
        _ => null
    };

    public static bool IsValidOctalCode(string? code)
    {
        if (string.IsNullOrEmpty(code) || code.Length != 4)
        {
            return false;
        }

        return code.All(ch => ch is >= '0' and <= '7');
    }

    public bool TrySetCode(string code)
    {
        if (PsrOnly || !IsValidOctalCode(code))
        {
            return false;
        }

        Code = code;
        return true;
    }

    public void TriggerIdent(double seconds = IdentDurationSeconds)
    {
        if (!PsrOnly)
        {
            IdentRemainingSeconds = Math.Max(IdentRemainingSeconds, seconds);
        }
    }

    public void SetPsrOnly()
    {
        PsrOnly = true;
        ModeCEnabled = false;
        Code = "----";
        IdentRemainingSeconds = 0;
    }

    public void Tick(double stepSeconds)
    {
        if (IdentRemainingSeconds > 0)
        {
            IdentRemainingSeconds = Math.Max(0, IdentRemainingSeconds - stepSeconds);
        }
    }
}
