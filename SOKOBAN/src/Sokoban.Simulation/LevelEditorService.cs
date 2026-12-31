using System.Text;

namespace Sokoban.Simulation;

public sealed record LevelValidationResult(
    bool IsValid,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> Warnings)
{
    public string Summary => IsValid
        ? (Warnings.Count > 0 ? $"Válido (avisos: {string.Join(" · ", Warnings)})" : "Nivel válido.")
        : string.Join(" · ", Errors);
}

public sealed record SolveResult(
    bool Solvable,
    string Moves,
    int ExploredNodes,
    bool LimitReached,
    string Message);

/// <summary>
/// Servicios de edición, importación/exportación .xsb, validación estructural
/// y verificación de solubilidad BFS para niveles Sokoban.
/// </summary>
public static class LevelEditorService
{
    public static string ExportXsb(SokobanBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        var lines = new string[board.Height];
        var sb = new StringBuilder(board.Width);

        for (int y = 0; y < board.Height; y++)
        {
            sb.Clear();
            for (int x = 0; x < board.Width; x++)
            {
                var pos = new GridPos(x, y);
                bool isPlayer = board.Player == pos;
                bool hasBox = board.HasBox(pos);
                bool isGoal = board.IsGoal(pos);
                bool isWall = board.IsWall(pos);

                if (isWall)
                {
                    sb.Append('#');
                }
                else if (isPlayer && isGoal)
                {
                    sb.Append('+');
                }
                else if (isPlayer)
                {
                    sb.Append('@');
                }
                else if (hasBox && isGoal)
                {
                    sb.Append('*');
                }
                else if (hasBox)
                {
                    sb.Append('$');
                }
                else if (isGoal)
                {
                    sb.Append('.');
                }
                else
                {
                    sb.Append(' ');
                }
            }
            lines[y] = sb.ToString();
        }

        return string.Join('\n', lines);
    }

    public static string[] SplitXsbLines(string xsb)
    {
        if (string.IsNullOrWhiteSpace(xsb))
        {
            throw new FormatException("El texto .xsb está vacío.");
        }

        var rawLines = xsb.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var result = new List<string>();
        foreach (string line in rawLines)
        {
            string trimmedStart = line.TrimStart();
            if (trimmedStart.StartsWith(';'))
            {
                continue;
            }
            result.Add(line);
        }

        // Recortar únicamente líneas completamente vacías al inicio y al final
        while (result.Count > 0 && result[0].Length == 0)
        {
            result.RemoveAt(0);
        }
        while (result.Count > 0 && result[^1].Length == 0)
        {
            result.RemoveAt(result.Count - 1);
        }

        if (result.Count == 0)
        {
            throw new FormatException("El texto .xsb no contiene filas de mapa válidas.");
        }

        return result.ToArray();
    }

    public static SokobanBoard ParseXsb(string xsb)
    {
        string[] lines = SplitXsbLines(xsb);
        return SokobanBoard.Parse(lines);
    }

    public static LevelValidationResult ValidateLevel(SokobanBoard board)
    {
        ArgumentNullException.ThrowIfNull(board);
        var errors = new List<string>();
        var warnings = new List<string>();

        if (board.PlayerCount != 1)
        {
            errors.Add($"Debe haber exactamente 1 jugador ('@' o '+'); se encontraron {board.PlayerCount}.");
        }

        if (board.Boxes.Count < 1)
        {
            errors.Add("Debe haber al menos 1 caja ('$' o '*').");
        }

        if (board.Boxes.Count != board.Goals.Count)
        {
            errors.Add($"Cantidad desigual: {board.Boxes.Count} caja(s) vs {board.Goals.Count} meta(s).");
        }

        if (board.IsSolved && errors.Count == 0)
        {
            warnings.Add("Todas las cajas ya están sobre las metas.");
        }

        if (errors.Count == 0 && !board.IsStructurallyClosed())
        {
            warnings.Add("El mapa no está completamente cerrado por muros ('#').");
        }

        return new LevelValidationResult(errors.Count == 0, errors, warnings);
    }

    public static SolveResult TrySolveBfs(SokobanBoard board, int maxNodes = 25000)
    {
        ArgumentNullException.ThrowIfNull(board);
        if (maxNodes <= 0)
        {
            maxNodes = 1;
        }

        var validation = ValidateLevel(board);
        if (!validation.IsValid)
        {
            return new SolveResult(false, "", 0, false, validation.Summary);
        }

        if (board.IsSolved)
        {
            return new SolveResult(true, "", 1, false, "Nivel ya resuelto (0 movimientos).");
        }

        int width = board.Width;
        int height = board.Height;
        int totalCells = width * height;

        // Precomputar rejilla de muros, metas y casillas muertas estáticas
        var isWalkable = new bool[totalCells];
        var isGoal = new bool[totalCells];
        var staticDeadlocks = DeadlockAnalyzer.ComputeStaticDeadlockSquares(board);
        var isStaticDead = new bool[totalCells];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                var pos = new GridPos(x, y);
                int idx = y * width + x;
                isWalkable[idx] = board.IsWalkableBase(pos);
                isGoal[idx] = board.IsGoal(pos);
                isStaticDead[idx] = staticDeadlocks.Contains(pos) && !isGoal[idx];
            }
        }

        int startPlayer = board.Player.Y * width + board.Player.X;
        var initialBoxes = board.SnapshotBoxes();
        var startBoxes = new int[initialBoxes.Length];
        for (int i = 0; i < initialBoxes.Length; i++)
        {
            startBoxes[i] = initialBoxes[i].Y * width + initialBoxes[i].X;
        }
        Array.Sort(startBoxes);

        var startState = BuildStateKey(startPlayer, startBoxes);
        var visited = new HashSet<int[]>(IntArrayComparer.Instance) { startState };
        var parents = new List<(int Parent, char Move)> { (-1, '\0') };
        var queue = new Queue<int>();
        queue.Enqueue(0);

        var states = new List<int[]> { startState };
        var dirs = new (int Dx, int Dy, char Code)[]
        {
            (0, -1, 'u'),
            (0, 1, 'd'),
            (-1, 0, 'l'),
            (1, 0, 'r')
        };

        int explored = 0;
        while (queue.Count > 0)
        {
            int curId = queue.Dequeue();
            explored++;
            int[] curState = states[curId];
            int playerIdx = curState[0];
            int px = playerIdx % width;
            int py = playerIdx / width;

            for (int d = 0; d < 4; d++)
            {
                int nx = px + dirs[d].Dx;
                int ny = py + dirs[d].Dy;
                if (nx < 0 || ny < 0 || nx >= width || ny >= height)
                {
                    continue;
                }

                int nextIdx = ny * width + nx;
                if (!isWalkable[nextIdx])
                {
                    continue;
                }

                int boxPosInState = FindBoxIndex(curState, nextIdx);
                int[] nextState;

                if (boxPosInState >= 0)
                {
                    int bx = nx + dirs[d].Dx;
                    int by = ny + dirs[d].Dy;
                    if (bx < 0 || by < 0 || bx >= width || by >= height)
                    {
                        continue;
                    }

                    int behindIdx = by * width + bx;
                    if (!isWalkable[behindIdx] || isStaticDead[behindIdx] || FindBoxIndex(curState, behindIdx) >= 0)
                    {
                        continue;
                    }

                    nextState = (int[])curState.Clone();
                    nextState[0] = nextIdx;
                    nextState[boxPosInState] = behindIdx;
                    SortBoxesInPlace(nextState);
                }
                else
                {
                    nextState = (int[])curState.Clone();
                    nextState[0] = nextIdx;
                }

                if (!visited.Add(nextState))
                {
                    continue;
                }

                int newId = states.Count;
                states.Add(nextState);
                parents.Add((curId, dirs[d].Code));

                if (boxPosInState >= 0 && AllBoxesOnGoals(nextState, isGoal))
                {
                    string moves = ReconstructMoves(parents, newId);
                    return new SolveResult(
                        Solvable: true,
                        Moves: moves,
                        ExploredNodes: explored,
                        LimitReached: false,
                        Message: $"Resoluble en {moves.Length} movimientos ({explored} nodos explorados).");
                }

                if (visited.Count >= maxNodes)
                {
                    return new SolveResult(
                        Solvable: false,
                        Moves: "",
                        ExploredNodes: explored,
                        LimitReached: true,
                        Message: $"Límite BFS alcanzado ({maxNodes} nodos) sin hallar solución.");
                }

                queue.Enqueue(newId);
            }
        }

        return new SolveResult(
            Solvable: false,
            Moves: "",
            ExploredNodes: explored,
            LimitReached: false,
            Message: $"Nivel irresoluble ({explored} nodos explorados).");
    }

    public static LevelDefinition CreateCustomLevel(SokobanBoard board, string name = "Nivel personalizado", string? verifiedSolution = null)
    {
        string xsb = ExportXsb(board);
        string[] lines = xsb.Split('\n');
        int solMoves = verifiedSolution?.Length ?? 0;
        return new LevelDefinition(
            Number: 0,
            Id: "custom-editor",
            Name: string.IsNullOrWhiteSpace(name) ? "Nivel personalizado" : name.Trim(),
            Chapter: ChapterId.AlmacenBasico,
            Difficulty: Math.Clamp(board.Boxes.Count, 1, 5),
            AsciiLines: lines,
            ParMoves: solMoves > 0 ? Math.Max(solMoves, solMoves + 4) : 99,
            ParPushes: solMoves > 0 ? Math.Max(board.Boxes.Count, solMoves) : 99,
            VerifiedSolution: (verifiedSolution ?? "").ToUpperInvariant());
    }

    private static int[] BuildStateKey(int playerIdx, int[] sortedBoxes)
    {
        var state = new int[1 + sortedBoxes.Length];
        state[0] = playerIdx;
        Array.Copy(sortedBoxes, 0, state, 1, sortedBoxes.Length);
        return state;
    }

    private static int FindBoxIndex(int[] state, int cellIdx)
    {
        for (int i = 1; i < state.Length; i++)
        {
            if (state[i] == cellIdx)
            {
                return i;
            }
        }
        return -1;
    }

    private static void SortBoxesInPlace(int[] state)
    {
        for (int i = 2; i < state.Length; i++)
        {
            int val = state[i];
            int j = i - 1;
            while (j >= 1 && state[j] > val)
            {
                state[j + 1] = state[j];
                j--;
            }
            state[j + 1] = val;
        }
    }

    private static bool AllBoxesOnGoals(int[] state, bool[] isGoal)
    {
        for (int i = 1; i < state.Length; i++)
        {
            if (!isGoal[state[i]])
            {
                return false;
            }
        }
        return true;
    }

    private static string ReconstructMoves(List<(int Parent, char Move)> parents, int endId)
    {
        var chars = new List<char>();
        int cur = endId;
        while (cur > 0)
        {
            var entry = parents[cur];
            chars.Add(entry.Move);
            cur = entry.Parent;
        }
        chars.Reverse();
        return new string(chars.ToArray());
    }

    private sealed class IntArrayComparer : IEqualityComparer<int[]>
    {
        public static readonly IntArrayComparer Instance = new();

        public bool Equals(int[]? x, int[]? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null || x.Length != y.Length) return false;
            for (int i = 0; i < x.Length; i++)
            {
                if (x[i] != y[i]) return false;
            }
            return true;
        }

        public int GetHashCode(int[] obj)
        {
            var hash = new HashCode();
            for (int i = 0; i < obj.Length; i++)
            {
                hash.Add(obj[i]);
            }
            return hash.ToHashCode();
        }
    }
}
