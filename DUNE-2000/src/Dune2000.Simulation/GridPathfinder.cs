using System;
using System.Collections.Generic;

namespace Dune2000.Simulation;

/// <summary>
/// Buscador de rutas A* de 8 direcciones sin recorte de esquinas sobre la cuadrícula de Arrakis.
/// Puro en C# y optimizado con arrays planos para mapas grandes (80×60 a 104×76).
/// </summary>
public static class GridPathfinder
{
    private const double DiagonalCost = 1.4142135623730951;
    private static readonly (int Dx, int Dy, double Cost)[] Neighbors =
    {
        (0, -1, 1.0),
        (1, 0, 1.0),
        (0, 1, 1.0),
        (-1, 0, 1.0),
        (1, -1, DiagonalCost),
        (1, 1, DiagonalCost),
        (-1, 1, DiagonalCost),
        (-1, -1, DiagonalCost)
    };

    public static bool HasClearLineOfSight(
        int width,
        int height,
        SimVec2 from,
        SimVec2 to,
        Func<int, int, bool> isWalkable)
    {
        double dist = from.DistanceTo(to);
        if (dist < 1e-4) return true;

        int steps = Math.Max(1, (int)Math.Ceiling(dist / 0.4));
        for (int i = 1; i <= steps; i++)
        {
            double t = i / (double)steps;
            double wx = from.X + ((to.X - from.X) * t);
            double wy = from.Y + ((to.Y - from.Y) * t);
            int tx = Math.Clamp((int)Math.Floor(wx), 0, width - 1);
            int ty = Math.Clamp((int)Math.Floor(wy), 0, height - 1);
            if (!isWalkable(tx, ty))
            {
                return false;
            }
        }
        return true;
    }

    public static (int Tx, int Ty)? FindNearestWalkableTile(
        int width,
        int height,
        int tx,
        int ty,
        Func<int, int, bool> isWalkable,
        int maxRadius = 8)
    {
        tx = Math.Clamp(tx, 0, width - 1);
        ty = Math.Clamp(ty, 0, height - 1);
        if (isWalkable(tx, ty)) return (tx, ty);

        for (int r = 1; r <= maxRadius; r++)
        {
            int bestX = -1;
            int bestY = -1;
            int bestDistSq = int.MaxValue;
            for (int dy = -r; dy <= r; dy++)
            {
                int ny = ty + dy;
                if (ny < 0 || ny >= height) continue;
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != r) continue;
                    int nx = tx + dx;
                    if (nx < 0 || nx >= width) continue;
                    if (!isWalkable(nx, ny)) continue;
                    int dSq = (dx * dx) + (dy * dy);
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        bestX = nx;
                        bestY = ny;
                    }
                }
            }
            if (bestX >= 0) return (bestX, bestY);
        }

        return null;
    }

    public static List<SimVec2> FindPath(
        int width,
        int height,
        SimVec2 start,
        SimVec2 goal,
        Func<int, int, bool> isWalkable,
        Func<int, int, double> tileCost,
        int maxExpandedNodes = 4096)
    {
        var result = new List<SimVec2>();
        if (width <= 0 || height <= 0) return result;

        int sx = Math.Clamp((int)Math.Floor(start.X), 0, width - 1);
        int sy = Math.Clamp((int)Math.Floor(start.Y), 0, height - 1);
        int gx = Math.Clamp((int)Math.Floor(goal.X), 0, width - 1);
        int gy = Math.Clamp((int)Math.Floor(goal.Y), 0, height - 1);

        var startResolved = FindNearestWalkableTile(width, height, sx, sy, isWalkable);
        var goalResolved = FindNearestWalkableTile(width, height, gx, gy, isWalkable);
        if (startResolved == null || goalResolved == null) return result;

        sx = startResolved.Value.Tx;
        sy = startResolved.Value.Ty;
        gx = goalResolved.Value.Tx;
        gy = goalResolved.Value.Ty;

        if (sx == gx && sy == gy)
        {
            result.Add(new SimVec2(gx + 0.5, gy + 0.5));
            return result;
        }

        int total = width * height;
        double[] gScore = new double[total];
        int[] cameFrom = new int[total];
        bool[] closed = new bool[total];
        Array.Fill(gScore, double.PositiveInfinity);
        Array.Fill(cameFrom, -1);

        int startIdx = (sy * width) + sx;
        int goalIdx = (gy * width) + gx;
        gScore[startIdx] = 0.0;

        var open = new PriorityQueue<int, double>();
        open.Enqueue(startIdx, Octile(sx, sy, gx, gy));

        int expanded = 0;
        int bestIdx = startIdx;
        double bestHeuristic = Octile(sx, sy, gx, gy);
        bool reached = false;

        while (open.Count > 0 && expanded < maxExpandedNodes)
        {
            int current = open.Dequeue();
            if (closed[current]) continue;
            closed[current] = true;
            expanded++;

            if (current == goalIdx)
            {
                reached = true;
                bestIdx = current;
                break;
            }

            int cx = current % width;
            int cy = current / width;
            double ch = Octile(cx, cy, gx, gy);
            if (ch < bestHeuristic)
            {
                bestHeuristic = ch;
                bestIdx = current;
            }

            double curG = gScore[current];
            for (int i = 0; i < Neighbors.Length; i++)
            {
                var (dx, dy, baseCost) = Neighbors[i];
                int nx = cx + dx;
                int ny = cy + dy;
                if (nx < 0 || nx >= width || ny < 0 || ny >= height) continue;

                int nIdx = (ny * width) + nx;
                if (closed[nIdx]) continue;
                if (!isWalkable(nx, ny)) continue;

                // Sin recorte de esquinas en movimientos diagonales
                if (dx != 0 && dy != 0)
                {
                    if (!isWalkable(cx + dx, cy) || !isWalkable(cx, cy + dy))
                        continue;
                }

                double moveCost = baseCost * Math.Max(0.1, tileCost(nx, ny));
                double tentativeG = curG + moveCost;
                if (tentativeG < gScore[nIdx])
                {
                    cameFrom[nIdx] = current;
                    gScore[nIdx] = tentativeG;
                    double f = tentativeG + Octile(nx, ny, gx, gy);
                    open.Enqueue(nIdx, f);
                }
            }
        }

        int traceIdx = reached ? goalIdx : bestIdx;
        if (traceIdx == startIdx) return result;

        var raw = new List<(int X, int Y)>();
        while (traceIdx != -1 && traceIdx != startIdx)
        {
            raw.Add((traceIdx % width, traceIdx / width));
            traceIdx = cameFrom[traceIdx];
        }
        raw.Reverse();

        if (raw.Count == 0) return result;

        // Simplificar segmentos colineales para waypoints limpios
        int prevDx = raw[0].X - sx;
        int prevDy = raw[0].Y - sy;
        for (int i = 0; i < raw.Count - 1; i++)
        {
            int curDx = raw[i + 1].X - raw[i].X;
            int curDy = raw[i + 1].Y - raw[i].Y;
            if (curDx != prevDx || curDy != prevDy)
            {
                result.Add(new SimVec2(raw[i].X + 0.5, raw[i].Y + 0.5));
                prevDx = curDx;
                prevDy = curDy;
            }
        }

        var last = raw[^1];
        result.Add(new SimVec2(last.X + 0.5, last.Y + 0.5));
        return result;
    }

    private static double Octile(int x1, int y1, int x2, int y2)
    {
        int dx = Math.Abs(x1 - x2);
        int dy = Math.Abs(y1 - y2);
        return (dx + dy) + ((DiagonalCost - 2.0) * Math.Min(dx, dy));
    }
}
