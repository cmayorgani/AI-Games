namespace Centipede.Simulation;

/// <summary>
/// Coordenada entera de celda en la grilla táctica (28×30).
/// </summary>
public readonly record struct GridPos(int X, int Y);

/// <summary>
/// Modo de disparo del Bug Blaster.
/// </summary>
public enum FireMode
{
    /// <summary>Modo arcade clásico de 1981: máximo 1 proyectil activo en pantalla.</summary>
    ClasicoArcade = 0,
    /// <summary>Modo moderno rápido: hasta 3 proyectiles simultáneos en pantalla.</summary>
    ModernoRapido = 1
}

/// <summary>
/// Eventos discretos emitidos por la simulación para disparar audio y efectos en la capa de presentación.
/// </summary>
public enum GameEventKind
{
    ShotFired,
    MushroomHit,
    MushroomDestroyed,
    MushroomRegenerated,
    SegmentHit,
    HeadDestroyed,
    PoisonDive,
    SpiderHit,
    FleaHit,
    FleaDestroyed,
    ScorpionDestroyed,
    LifeLost,
    ExtraLife,
    WaveCleared,
    GameOver
}

/// <summary>
/// Estado de un hongo destructible en el jardín táctico (HP 1..4).
/// </summary>
public sealed class MushroomState
{
    public const int MaxHp = 4;

    public int X { get; }
    public int Y { get; }
    public int Hp { get; set; }
    public bool IsPoisoned { get; set; }

    public GridPos Position => new(X, Y);

    public MushroomState(int x, int y, int hp = MaxHp, bool isPoisoned = false)
    {
        X = x;
        Y = y;
        Hp = Math.Clamp(hp, 1, MaxHp);
        IsPoisoned = isPoisoned;
    }
}

/// <summary>
/// Segmento individual de una cadena de ciempiés.
/// </summary>
public sealed class CentipedeSegment
{
    public int Id { get; }
    public int X { get; set; }
    public int Y { get; set; }
    public int DirX { get; set; }
    public int VerticalDir { get; set; } = 1;
    public bool IsHead { get; set; }
    public bool IsDiving { get; set; }
    public bool PoisonedDive { get; set; }
    public int ChainId { get; set; }
    public List<GridPos> History { get; } = new();

    public GridPos Position => new(X, Y);

    public CentipedeSegment(
        int id,
        int x,
        int y,
        int dirX,
        bool isHead,
        int chainId,
        bool isDiving = false,
        bool poisonedDive = false,
        int verticalDir = 1)
    {
        Id = id;
        X = x;
        Y = y;
        DirX = dirX >= 0 ? 1 : -1;
        IsHead = isHead;
        ChainId = chainId;
        IsDiving = isDiving;
        PoisonedDive = poisonedDive;
        VerticalDir = verticalDir >= 0 ? 1 : -1;
    }

    public void RecordHistory(GridPos pos, int maxLength = 6)
    {
        History.Insert(0, pos);
        if (History.Count > maxLength)
        {
            History.RemoveAt(History.Count - 1);
        }
    }
}

/// <summary>
/// Estado de la Araña que rebota diagonalmente en la zona del jugador.
/// </summary>
public sealed class SpiderState
{
    public int X { get; set; }
    public int Y { get; set; }
    public int DirX { get; set; }
    public int DirY { get; set; }
    public int MushroomsEaten { get; set; }
    public int StepCounter { get; set; }
    public GridPos PreviousPosition { get; set; }

    public GridPos Position => new(X, Y);

    public SpiderState(int x, int y, int dirX, int dirY)
    {
        X = x;
        Y = y;
        DirX = dirX >= 0 ? 1 : -1;
        DirY = dirY >= 0 ? 1 : -1;
        PreviousPosition = new GridPos(x, y);
    }
}

/// <summary>
/// Estado de la Pulga que desciende verticalmente sembrando hongos cuando escasean en la zona baja.
/// </summary>
public sealed class FleaState
{
    public const int MaxHp = 2;

    public int X { get; set; }
    public int Y { get; set; }
    public int Hp { get; set; } = MaxHp;
    public bool IsAccelerated => Hp == 1;
    public float SpeedMultiplier => Hp == 1 ? 1.85f : 1.0f;

    public GridPos Position => new(X, Y);

    public FleaState(int x, int y, int hp = MaxHp)
    {
        X = x;
        Y = y;
        Hp = Math.Clamp(hp, 1, MaxHp);
    }
}

/// <summary>
/// Estado del Escorpión que cruza las filas medias-altas envenenando hongos normales.
/// </summary>
public sealed class ScorpionState
{
    public int X { get; set; }
    public int Y { get; set; }
    public int DirX { get; set; }
    public int PoisonedCount { get; set; }

    public GridPos Position => new(X, Y);

    public ScorpionState(int x, int y, int dirX)
    {
        X = x;
        Y = y;
        DirX = dirX >= 0 ? 1 : -1;
    }
}

/// <summary>
/// Proyectil vertical disparado por el jugador.
/// </summary>
public sealed class Projectile
{
    public int Id { get; }
    public int X { get; }
    public float Y { get; set; }
    public int CellY => (int)MathF.Floor(Y + 0.5f);

    public Projectile(int id, int x, float y)
    {
        Id = id;
        X = x;
        Y = y;
    }
}

/// <summary>
/// Texto flotante de puntuación (300/600/900/1000/+100/+10/+5).
/// </summary>
public sealed class FloatingScore
{
    public float X { get; }
    public float Y { get; set; }
    public string Text { get; }
    public int Points { get; }
    public float RemainingSeconds { get; set; }
    public float TotalSeconds { get; }
    public bool IsSpecial { get; }

    public FloatingScore(float x, float y, int points, string? text = null, float duration = 0.95f, bool isSpecial = false)
    {
        X = x;
        Y = y;
        Points = points;
        Text = text ?? $"+{points}";
        TotalSeconds = duration;
        RemainingSeconds = duration;
        IsSpecial = isSpecial;
    }
}

/// <summary>
/// Resumen determinista de la partida al perder todas las vidas.
/// </summary>
public sealed record SessionSummary(
    int Seed,
    int FinalScore,
    int HighScore,
    bool IsNewHighScore,
    int WaveReached,
    int SegmentsDestroyed,
    int HeadsDestroyed,
    int MushroomsDestroyed,
    int MushroomsRegenerated,
    int SpidersDestroyed,
    int FleasDestroyed,
    int ScorpionsDestroyed,
    int ExtraLivesEarned,
    double ElapsedSeconds,
    FireMode FireMode,
    string EndReason);
