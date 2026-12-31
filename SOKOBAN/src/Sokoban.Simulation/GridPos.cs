namespace Sokoban.Simulation;

public enum Direction
{
    Up,
    Down,
    Left,
    Right
}

public readonly record struct GridPos(int X, int Y)
{
    public GridPos Move(Direction direction) => direction switch
    {
        Direction.Up => new GridPos(X, Y - 1),
        Direction.Down => new GridPos(X, Y + 1),
        Direction.Left => new GridPos(X - 1, Y),
        Direction.Right => new GridPos(X + 1, Y),
        _ => this
    };

    public int ManhattanDistanceTo(GridPos other) => Math.Abs(X - other.X) + Math.Abs(Y - other.Y);

    public override string ToString() => $"({X},{Y})";
}

public static class DirectionExtensions
{
    public static readonly Direction[] All =
    {
        Direction.Up,
        Direction.Down,
        Direction.Left,
        Direction.Right
    };

    public static Direction Opposite(this Direction direction) => direction switch
    {
        Direction.Up => Direction.Down,
        Direction.Down => Direction.Up,
        Direction.Left => Direction.Right,
        Direction.Right => Direction.Left,
        _ => direction
    };

    public static char ToCode(this Direction direction) => direction switch
    {
        Direction.Up => 'U',
        Direction.Down => 'D',
        Direction.Left => 'L',
        Direction.Right => 'R',
        _ => '?'
    };

    public static bool TryParseCode(char c, out Direction direction)
    {
        switch (char.ToUpperInvariant(c))
        {
            case 'U':
                direction = Direction.Up;
                return true;
            case 'D':
                direction = Direction.Down;
                return true;
            case 'L':
                direction = Direction.Left;
                return true;
            case 'R':
                direction = Direction.Right;
                return true;
            default:
                direction = Direction.Up;
                return false;
        }
    }
}
