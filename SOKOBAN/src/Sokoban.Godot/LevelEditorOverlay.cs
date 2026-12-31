using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Sokoban.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Sokoban.GodotUi;

/// <summary>
/// Lienzo interactivo de pintura por clic para el Editor de Niveles Sokoban.
/// </summary>
public partial class EditorGridCanvas : Control
{
    private char[,] _grid = new char[7, 5];
    private int _width = 7;
    private int _height = 5;
    private float _cellSize = 36f;
    private GodotVec2 _origin;
    private SokobanPalette _palette = GameTheme.WarehouseIndustrial;
    private bool _isDragging;

    public char ActiveBrush { get; set; } = '#';
    public event Action? GridChanged;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(280, 220);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        SizeFlagsVertical = SizeFlags.ExpandFill;
        ClipContents = true;
    }

    public void ApplyPalette(SokobanPalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public void LoadFromText(string xsb)
    {
        string[] raw = xsb.Replace("\r\n", "\n").Replace('\r', '\n')
            .Split('\n')
            .Where(l => !l.TrimStart().StartsWith(';'))
            .ToArray();

        while (raw.Length > 0 && raw[0].Length == 0) raw = raw[1..];
        while (raw.Length > 0 && raw[^1].Length == 0) raw = raw[..^1];

        if (raw.Length == 0)
        {
            raw = new[]
            {
                "#######",
                "#     #",
                "# @$ .#",
                "#     #",
                "#######"
            };
        }

        _height = Math.Clamp(raw.Length, 3, 20);
        _width = Math.Clamp(raw.Max(l => l.Length), 3, 24);
        _grid = new char[_width, _height];

        for (int y = 0; y < _height; y++)
        {
            string line = y < raw.Length ? raw[y] : "";
            for (int x = 0; x < _width; x++)
            {
                char ch = x < line.Length ? line[x] : ' ';
                _grid[x, y] = ch is '#' or '@' or '+' or '$' or '*' or '.' ? ch : ' ';
            }
        }
        QueueRedraw();
    }

    public string ExportText()
    {
        var lines = new string[_height];
        for (int y = 0; y < _height; y++)
        {
            var chars = new char[_width];
            for (int x = 0; x < _width; x++)
            {
                chars[x] = _grid[x, y];
            }
            lines[y] = new string(chars);
        }
        return string.Join('\n', lines);
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            _isDragging = mb.Pressed;
            if (mb.Pressed)
            {
                PaintAt(mb.Position);
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm && _isDragging)
        {
            PaintAt(mm.Position);
            AcceptEvent();
        }
    }

    private void PaintAt(GodotVec2 pos)
    {
        if (_cellSize <= 1f) return;
        int cx = (int)MathF.Floor((pos.X - _origin.X) / _cellSize);
        int cy = (int)MathF.Floor((pos.Y - _origin.Y) / _cellSize);
        if (cx < 0 || cy < 0 || cx >= _width || cy >= _height) return;

        char current = _grid[cx, cy];
        char next = ActiveBrush switch
        {
            '#' => '#',
            ' ' => ' ',
            '.' => current switch
            {
                '$' or '*' => '*',
                '@' or '+' => '+',
                _ => '.'
            },
            '$' => current is '.' or '*' or '+' ? '*' : '$',
            '@' => current is '.' or '*' or '+' ? '+' : '@',
            _ => ActiveBrush
        };

        if (next is '@' or '+')
        {
            // Asegurar un único jugador al pintar en cuadrícula
            for (int y = 0; y < _height; y++)
            {
                for (int x = 0; x < _width; x++)
                {
                    if (x == cx && y == cy) continue;
                    if (_grid[x, y] == '@') _grid[x, y] = ' ';
                    else if (_grid[x, y] == '+') _grid[x, y] = '.';
                }
            }
        }

        if (_grid[cx, cy] == next) return;
        _grid[cx, cy] = next;
        QueueRedraw();
        GridChanged?.Invoke();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background);
        float pad = 10f;
        float availW = MathF.Max(80f, Size.X - pad * 2f);
        float availH = MathF.Max(80f, Size.Y - pad * 2f);
        _cellSize = Mathf.Clamp(MathF.Min(availW / _width, availH / _height), 16f, 48f);

        float boardW = _width * _cellSize;
        float boardH = _height * _cellSize;
        _origin = new GodotVec2((Size.X - boardW) * 0.5f, (Size.Y - boardH) * 0.5f);

        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                var rect = new Rect2(_origin.X + x * _cellSize, _origin.Y + y * _cellSize, _cellSize, _cellSize);
                char ch = _grid[x, y];

                Color floor = ((x + y) % 2 == 0) ? _palette.FloorA : _palette.FloorB;
                DrawRect(rect, floor);

                if (ch == '#')
                {
                    DrawRect(rect, _palette.WallFill);
                    DrawRect(rect.Grow(-2f), _palette.WallTop);
                    DrawRect(rect, _palette.WallBorder, filled: false, width: 1.2f);
                }
                else
                {
                    if (ch is '.' or '*' or '+')
                    {
                        var c = rect.GetCenter();
                        float r = _cellSize * 0.22f;
                        DrawColoredPolygon(new[]
                        {
                            new GodotVec2(c.X, c.Y - r),
                            new GodotVec2(c.X + r, c.Y),
                            new GodotVec2(c.X, c.Y + r),
                            new GodotVec2(c.X - r, c.Y)
                        }, _palette.GoalBorder);
                    }

                    if (ch is '$' or '*')
                    {
                        var inner = rect.Grow(-_cellSize * 0.14f);
                        DrawRect(inner, ch == '*' ? _palette.BoxOnGoalFill : _palette.BoxFill);
                        DrawRect(inner, ch == '*' ? _palette.BoxOnGoalBorder : _palette.BoxBorder, filled: false, width: 2f);
                    }

                    if (ch is '@' or '+')
                    {
                        DrawCircle(rect.GetCenter(), _cellSize * 0.28f, _palette.PlayerBody);
                        DrawArc(rect.GetCenter(), _cellSize * 0.28f, 0f, MathF.Tau, 18, _palette.PlayerAccent, 1.5f);
                    }

                    DrawRect(rect, _palette.GridLine, filled: false, width: 1f);
                }
            }
        }
    }
}
