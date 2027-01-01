using System;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public enum KpiIconKind
{
    Cash,
    Profit,
    Valuation,
    Fleet,
    Routes,
    Reputation,
    Fuel,
    Hub
}

public sealed partial class KpiIconView : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private KpiIconKind _kind;
    private Color? _tint;

    public void Configure(KpiIconKind kind, AirlinePalette palette, Color? tint = null, float size = 28f)
    {
        _kind = kind;
        _palette = palette;
        _tint = tint;
        CustomMinimumSize = new GodotVec2(size, size);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float s = Math.Min(Size.X, Size.Y);
        if (s < 6f) return;
        GodotVec2 c = Size * 0.5f;
        float r = s * 0.42f;
        Color col = _tint ?? _palette.Accent;
        Color bg = new(col.R, col.G, col.B, _palette.IsLight ? 0.14f : 0.18f);
        DrawCircle(c, r * 1.12f, bg);
        DrawArc(c, r * 1.12f, 0f, Mathf.Tau, 24, new Color(col.R, col.G, col.B, 0.55f), 1.4f);

        switch (_kind)
        {
            case KpiIconKind.Cash:
                DrawRect(new Rect2(c.X - r * 0.7f, c.Y - r * 0.44f, r * 1.4f, r * 0.88f), col, false, 1.8f);
                DrawCircle(c, r * 0.22f, col);
                DrawLine(new GodotVec2(c.X - r * 0.5f, c.Y), new GodotVec2(c.X - r * 0.38f, c.Y), col, 1.5f);
                DrawLine(new GodotVec2(c.X + r * 0.38f, c.Y), new GodotVec2(c.X + r * 0.5f, c.Y), col, 1.5f);
                break;

            case KpiIconKind.Profit:
                DrawPolyline(new[]
                {
                    new GodotVec2(c.X - r * 0.65f, c.Y + r * 0.42f),
                    new GodotVec2(c.X - r * 0.18f, c.Y + r * 0.05f),
                    new GodotVec2(c.X + r * 0.12f, c.Y + r * 0.22f),
                    new GodotVec2(c.X + r * 0.62f, c.Y - r * 0.42f)
                }, col, 2.2f);
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(c.X + r * 0.65f, c.Y - r * 0.48f),
                    new GodotVec2(c.X + r * 0.30f, c.Y - r * 0.44f),
                    new GodotVec2(c.X + r * 0.60f, c.Y - r * 0.12f)
                }, col);
                break;

            case KpiIconKind.Valuation:
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(c.X, c.Y - r * 0.65f),
                    new GodotVec2(c.X + r * 0.62f, c.Y - r * 0.12f),
                    new GodotVec2(c.X, c.Y + r * 0.65f),
                    new GodotVec2(c.X - r * 0.62f, c.Y - r * 0.12f)
                }, col);
                DrawLine(new GodotVec2(c.X - r * 0.52f, c.Y - r * 0.12f), new GodotVec2(c.X + r * 0.52f, c.Y - r * 0.12f), _palette.CardBg, 1.5f);
                break;

            case KpiIconKind.Fleet:
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(c.X + r * 0.72f, c.Y),
                    new GodotVec2(c.X + r * 0.15f, c.Y - r * 0.16f),
                    new GodotVec2(c.X - r * 0.18f, c.Y - r * 0.68f),
                    new GodotVec2(c.X - r * 0.36f, c.Y - r * 0.68f),
                    new GodotVec2(c.X - r * 0.12f, c.Y - r * 0.15f),
                    new GodotVec2(c.X - r * 0.62f, c.Y - r * 0.12f),
                    new GodotVec2(c.X - r * 0.75f, c.Y - r * 0.36f),
                    new GodotVec2(c.X - r * 0.82f, c.Y - r * 0.36f),
                    new GodotVec2(c.X - r * 0.74f, c.Y),
                    new GodotVec2(c.X - r * 0.82f, c.Y + r * 0.36f),
                    new GodotVec2(c.X - r * 0.75f, c.Y + r * 0.36f),
                    new GodotVec2(c.X - r * 0.62f, c.Y + r * 0.12f),
                    new GodotVec2(c.X - r * 0.12f, c.Y + r * 0.15f),
                    new GodotVec2(c.X - r * 0.36f, c.Y + r * 0.68f),
                    new GodotVec2(c.X - r * 0.18f, c.Y + r * 0.68f),
                    new GodotVec2(c.X + r * 0.15f, c.Y + r * 0.16f)
                }, col);
                break;

            case KpiIconKind.Routes:
                DrawCircle(new GodotVec2(c.X - r * 0.55f, c.Y + r * 0.30f), r * 0.20f, col);
                DrawCircle(new GodotVec2(c.X + r * 0.55f, c.Y - r * 0.30f), r * 0.20f, col);
                DrawArc(c + new GodotVec2(0, r * 0.35f), r * 0.72f, Mathf.Pi * 1.15f, Mathf.Pi * 1.85f, 16, col, 2.0f);
                break;

            case KpiIconKind.Reputation:
                var star = new GodotVec2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = -Mathf.Pi / 2f + i * (Mathf.Tau / 10f);
                    float rr = (i % 2 == 0) ? r * 0.70f : r * 0.31f;
                    star[i] = c + new GodotVec2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
                }
                DrawColoredPolygon(star, col);
                break;

            case KpiIconKind.Fuel:
                DrawColoredPolygon(new[]
                {
                    new GodotVec2(c.X, c.Y - r * 0.68f),
                    new GodotVec2(c.X + r * 0.45f, c.Y + r * 0.05f),
                    new GodotVec2(c.X + r * 0.42f, c.Y + r * 0.42f),
                    new GodotVec2(c.X, c.Y + r * 0.68f),
                    new GodotVec2(c.X - r * 0.42f, c.Y + r * 0.42f),
                    new GodotVec2(c.X - r * 0.45f, c.Y + r * 0.05f)
                }, col);
                DrawArc(c + new GodotVec2(-r * 0.06f, r * 0.16f), r * 0.24f, Mathf.Pi * 0.6f, Mathf.Pi * 1.25f, 8, _palette.CardBg, 1.5f);
                break;

            case KpiIconKind.Hub:
                DrawArc(c, r * 0.68f, 0f, Mathf.Tau, 20, col, 2.0f);
                DrawCircle(c, r * 0.28f, col);
                break;
        }
    }
}

public sealed partial class KpiCardView : PanelContainer
{
    private readonly KpiIconView _icon = new();
    private readonly Label _titleLbl = new();
    private readonly Label _valueLbl = new();
    private readonly Label _subLbl = new();
    private KpiIconKind _kind;
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private Color? _accent;

    public KpiCardView(KpiIconKind kind, string title)
    {
        _kind = kind;
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        CustomMinimumSize = new GodotVec2(120, 0);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 8);
        AddChild(row);

        row.AddChild(_icon);

        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 1);
        row.AddChild(col);

        _titleLbl.Text = title;
        _titleLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _titleLbl.CustomMinimumSize = new GodotVec2(10, 0);
        _titleLbl.AddThemeFontSizeOverride("font_size", 13);
        col.AddChild(_titleLbl);

        _valueLbl.Text = "—";
        _valueLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _valueLbl.CustomMinimumSize = new GodotVec2(10, 0);
        _valueLbl.AddThemeFontSizeOverride("font_size", 19);
        col.AddChild(_valueLbl);

        _subLbl.Visible = false;
        _subLbl.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _subLbl.CustomMinimumSize = new GodotVec2(10, 0);
        _subLbl.AddThemeFontSizeOverride("font_size", 12);
        col.AddChild(_subLbl);
    }

    public void UpdateData(string value, AirlinePalette palette, Color? valueColor = null, string? sub = null)
    {
        _palette = palette;
        _accent = valueColor ?? palette.Accent;
        int bw = palette.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.CardBg, palette.Border, bw, 8, 9, 7));
        _icon.Configure(_kind, palette, _accent, 28f);
        _titleLbl.AddThemeColorOverride("font_color", palette.TextMuted);
        _valueLbl.Text = value;
        _valueLbl.AddThemeColorOverride("font_color", valueColor ?? palette.Text);
        if (!string.IsNullOrEmpty(sub))
        {
            _subLbl.Visible = true;
            _subLbl.Text = sub;
            _subLbl.AddThemeColorOverride("font_color", palette.TextMuted);
        }
        else
        {
            _subLbl.Visible = false;
        }
    }
}

public sealed partial class AircraftSilhouetteView : Control
{
    private AircraftCategory _category = AircraftCategory.PasilloUnico;
    private string _code = "A223";
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private Color? _accent;

    public void Configure(AircraftModelSpec spec, AirlinePalette palette, Color? accent = null)
    {
        _category = spec.Category;
        _code = spec.Code;
        _palette = palette;
        _accent = accent;
        CustomMinimumSize = new GodotVec2(108, 44);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 24f || h < 16f) return;

        // Sutil placa de fondo para legibilidad en todas las paletas
        Color plate = _palette.IsLight
            ? new Color(0.08f, 0.24f, 0.42f, 0.08f)
            : new Color(1f, 1f, 1f, 0.05f);
        DrawRect(new Rect2(0, 0, w, h), plate, true);

        // Línea de horizonte sutil
        float horizonY = h * 0.72f;
        DrawLine(new GodotVec2(6, horizonY), new GodotVec2(w - 6, horizonY),
            new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.35f), 1f);

        Color bodyCol = _palette.Text;
        Color stripeCol = _accent ?? (_category switch
        {
            AircraftCategory.Regional => _palette.Profit,
            AircraftCategory.PasilloUnico => _palette.Accent,
            AircraftCategory.DoblePasillo => _palette.HubGold,
            AircraftCategory.Carguero => _palette.Warn,
            _ => _palette.Accent
        });
        Color windowCol = _palette.IsLight ? new Color("#1E3A5F") : _palette.Bg;
        float cy = h * 0.50f;
        float len = w * 0.80f;
        float x0 = (w - len) * 0.5f;
        float x1 = x0 + len;

        bool isTurboprop = _code.StartsWith("AT", StringComparison.OrdinalIgnoreCase);
        bool isA380 = string.Equals(_code, "A388", StringComparison.OrdinalIgnoreCase);

        if (_category == AircraftCategory.Regional && isTurboprop)
        {
            // Turbohélice de ala alta (ATR 72)
            float fuseH = h * 0.19f;
            var fuse = new[]
            {
                new GodotVec2(x0 + len * 0.08f, cy - fuseH * 0.25f),
                new GodotVec2(x0 + len * 0.22f, cy - fuseH * 0.65f),
                new GodotVec2(x1 - len * 0.12f, cy - fuseH * 0.58f),
                new GodotVec2(x1 - len * 0.02f, cy + fuseH * 0.08f),
                new GodotVec2(x1 - len * 0.12f, cy + fuseH * 0.52f),
                new GodotVec2(x0 + len * 0.18f, cy + fuseH * 0.52f),
                new GodotVec2(x0 + len * 0.05f, cy + fuseH * 0.20f)
            };
            DrawColoredPolygon(fuse, bodyCol);
            // Cola en T
            DrawColoredPolygon(new[]
            {
                new GodotVec2(x0 + len * 0.06f, cy - fuseH * 0.25f),
                new GodotVec2(x0 + len * 0.01f, cy - h * 0.36f),
                new GodotVec2(x0 + len * 0.11f, cy - h * 0.36f),
                new GodotVec2(x0 + len * 0.18f, cy - fuseH * 0.48f)
            }, stripeCol);
            DrawLine(new GodotVec2(x0 - 2f, cy - h * 0.36f), new GodotVec2(x0 + len * 0.14f, cy - h * 0.36f), bodyCol, 2.2f);
            // Ala alta + góndola de hélice
            DrawLine(new GodotVec2(x0 + len * 0.36f, cy - fuseH * 0.62f), new GodotVec2(x0 + len * 0.68f, cy - fuseH * 0.58f), stripeCol, 3.0f);
            float propX = x0 + len * 0.58f;
            DrawLine(new GodotVec2(propX, cy - fuseH * 0.90f), new GodotVec2(propX, cy + fuseH * 0.45f), stripeCol, 2.0f);
            // Ventanillas
            for (float px = x0 + len * 0.28f; px < x1 - len * 0.18f; px += 7f)
                DrawRect(new Rect2(px, cy - 2f, 3.2f, 2.5f), windowCol, true);
        }
        else
        {
            // Fuselaje a reacción según categoría
            float fuseH = _category switch
            {
                AircraftCategory.Regional => h * 0.18f,
                AircraftCategory.PasilloUnico => h * 0.21f,
                AircraftCategory.DoblePasillo => isA380 ? h * 0.30f : h * 0.26f,
                AircraftCategory.Carguero => h * 0.25f,
                _ => h * 0.21f
            };
            float noseLift = isA380 ? -fuseH * 0.12f : 0f;
            var fuse = new[]
            {
                new GodotVec2(x0 + len * 0.06f, cy - fuseH * 0.22f),
                new GodotVec2(x0 + len * 0.22f, cy - fuseH * 0.52f),
                new GodotVec2(x1 - len * 0.14f, cy - fuseH * 0.55f + noseLift),
                new GodotVec2(x1 - len * 0.03f, cy - fuseH * 0.12f),
                new GodotVec2(x1, cy + fuseH * 0.12f),
                new GodotVec2(x1 - len * 0.09f, cy + fuseH * 0.48f),
                new GodotVec2(x0 + len * 0.20f, cy + fuseH * 0.48f),
                new GodotVec2(x0 + len * 0.06f, cy + fuseH * 0.14f)
            };
            DrawColoredPolygon(fuse, bodyCol);

            // Deriva vertical
            float tailTop = cy - h * (isA380 ? 0.44f : 0.39f);
            DrawColoredPolygon(new[]
            {
                new GodotVec2(x0 + len * 0.06f, cy - fuseH * 0.20f),
                new GodotVec2(x0 + len * 0.01f, tailTop),
                new GodotVec2(x0 + len * 0.11f, tailTop),
                new GodotVec2(x0 + len * 0.21f, cy - fuseH * 0.50f)
            }, stripeCol);

            // Franja corporativa / puerta de carga
            DrawLine(
                new GodotVec2(x0 + len * 0.16f, cy + fuseH * 0.14f),
                new GodotVec2(x1 - len * 0.08f, cy + fuseH * 0.14f),
                stripeCol, _category == AircraftCategory.Carguero ? 3.2f : 2.0f);

            // Parabrisas de cabina
            DrawColoredPolygon(new[]
            {
                new GodotVec2(x1 - len * 0.11f, cy - fuseH * 0.32f),
                new GodotVec2(x1 - len * 0.04f, cy - fuseH * 0.16f),
                new GodotVec2(x1 - len * 0.10f, cy - fuseH * 0.10f)
            }, windowCol);

            if (_category == AircraftCategory.Carguero)
            {
                // Línea de puerta nasal / compuerta lateral de carga (sin ventanillas de pasajeros)
                DrawRect(new Rect2(x0 + len * 0.29f, cy - fuseH * 0.36f, len * 0.12f, fuseH * 0.46f), windowCol, false, 1.4f);
                DrawLine(new GodotVec2(x1 - len * 0.16f, cy - fuseH * 0.48f), new GodotVec2(x1 - len * 0.16f, cy + fuseH * 0.42f), windowCol, 1.2f);
            }
            else
            {
                // Ventanillas de pasajeros
                for (float px = x0 + len * 0.26f; px < x1 - len * 0.16f; px += 6.2f)
                    DrawRect(new Rect2(px, cy - fuseH * 0.16f, 2.8f, 2.2f), windowCol, true);
                if (isA380)
                {
                    for (float px = x0 + len * 0.30f; px < x1 - len * 0.19f; px += 6.2f)
                        DrawRect(new Rect2(px, cy - fuseH * 0.40f, 2.6f, 2.0f), windowCol, true);
                }
            }

            // Ala y motores
            float wingX = x0 + len * 0.46f;
            float wingY = cy + fuseH * 0.26f;
            DrawColoredPolygon(new[]
            {
                new GodotVec2(wingX - len * 0.06f, wingY - 1.5f),
                new GodotVec2(wingX + len * 0.14f, wingY - 1.0f),
                new GodotVec2(wingX + len * 0.04f, wingY + h * 0.15f),
                new GodotVec2(wingX - len * 0.12f, wingY + h * 0.15f)
            }, bodyCol.Darkened(_palette.IsLight ? 0.18f : 0.25f));

            // Turbinas
            float engY = wingY + h * 0.10f;
            DrawRect(new Rect2(wingX + len * 0.02f, engY - 2f, 9f, 4.5f), stripeCol, true);
            if (isA380)
            {
                DrawRect(new Rect2(wingX - len * 0.08f, engY - 1f, 8f, 4.0f), stripeCol, true);
            }
        }
    }
}

public sealed partial class MetricBar : Control
{
    private string _label = "";
    private string _valueText = "";
    private float _ratio;
    private Color _fillCol = Colors.Cyan;
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;

    public MetricBar()
    {
        CustomMinimumSize = new GodotVec2(10, 22);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void Configure(string label, string valueText, float ratio, Color fillCol, AirlinePalette palette)
    {
        _label = label;
        _valueText = valueText;
        _ratio = Mathf.Clamp(ratio, 0f, 1f);
        _fillCol = fillCol;
        _palette = palette;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 40f || h < 10f) return;
        Font? font = ThemeDB.FallbackFont;
        float barY = h - 7f;
        float barH = 6f;

        if (font != null)
        {
            DrawString(font, new GodotVec2(0, h - 10f), _label, HorizontalAlignment.Left, w * 0.62f, 12, _palette.TextMuted);
            DrawString(font, new GodotVec2(0, h - 10f), _valueText, HorizontalAlignment.Right, w, 12, _palette.Text);
        }

        Color track = _palette.IsLight
            ? new Color(0.08f, 0.16f, 0.25f, 0.16f)
            : new Color(1f, 1f, 1f, 0.14f);
        DrawRect(new Rect2(0, barY, w, barH), track, true);
        if (_ratio > 0.01f)
            DrawRect(new Rect2(0, barY, w * _ratio, barH), _fillCol, true);
    }
}

public sealed partial class AirlineLogoView : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;

    public void ApplyPalette(AirlinePalette palette)
    {
        _palette = palette;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 40f || h < 40f) return;
        GodotVec2 c = new(w * 0.5f, h * 0.5f);
        float r = Math.Min(w, h) * 0.42f;

        // Halo y globo
        DrawCircle(c, r * 1.12f, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.14f));
        DrawCircle(c, r, _palette.OceanTop);
        DrawArc(c, r, 0f, Mathf.Tau, 40, _palette.Accent, 2.5f);

        // Meridianos y paralelos estilizados
        Color grid = new(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.35f);
        DrawLine(new GodotVec2(c.X - r, c.Y), new GodotVec2(c.X + r, c.Y), grid, 1.2f);
        DrawLine(new GodotVec2(c.X, c.Y - r), new GodotVec2(c.X, c.Y + r), grid, 1.2f);
        DrawArc(c, r * 0.72f, -0.55f, Mathf.Pi + 0.55f, 24, grid, 1.2f);

        // Alas laterales doradas / acento
        DrawColoredPolygon(new[]
        {
            new GodotVec2(c.X - r * 1.65f, c.Y - r * 0.12f),
            new GodotVec2(c.X - r * 0.90f, c.Y - r * 0.24f),
            new GodotVec2(c.X - r * 0.96f, c.Y + r * 0.04f),
            new GodotVec2(c.X - r * 1.48f, c.Y + r * 0.08f)
        }, _palette.HubGold);
        DrawColoredPolygon(new[]
        {
            new GodotVec2(c.X + r * 1.65f, c.Y - r * 0.12f),
            new GodotVec2(c.X + r * 0.90f, c.Y - r * 0.24f),
            new GodotVec2(c.X + r * 0.96f, c.Y + r * 0.04f),
            new GodotVec2(c.X + r * 1.48f, c.Y + r * 0.08f)
        }, _palette.HubGold);

        // Arco de vuelo y avión ascendiendo
        var arcPts = new GodotVec2[20];
        for (int i = 0; i < 20; i++)
        {
            float t = i / 19f;
            float x = Mathf.Lerp(c.X - r * 0.85f, c.X + r * 0.78f, t);
            float y = Mathf.Lerp(c.Y + r * 0.58f, c.Y - r * 0.45f, t) - Mathf.Sin(t * Mathf.Pi) * r * 0.28f;
            arcPts[i] = new GodotVec2(x, y);
        }
        DrawPolyline(arcPts, _palette.HubGold, 3.0f);

        GodotVec2 tip = arcPts[^1];
        GodotVec2 prev = arcPts[^3];
        float ang = (tip - prev).Angle();
        var planeLocal = new[]
        {
            new GodotVec2(14f, 0f),
            new GodotVec2(2f, -3.5f),
            new GodotVec2(-4f, -13f),
            new GodotVec2(-7f, -13f),
            new GodotVec2(-3f, -3f),
            new GodotVec2(-12f, -2.5f),
            new GodotVec2(-15f, -7f),
            new GodotVec2(-16.5f, -7f),
            new GodotVec2(-14f, 0f),
            new GodotVec2(-16.5f, 7f),
            new GodotVec2(-15f, 7f),
            new GodotVec2(-12f, 2.5f),
            new GodotVec2(-3f, 3f),
            new GodotVec2(-7f, 13f),
            new GodotVec2(-4f, 13f),
            new GodotVec2(2f, 3.5f)
        };
        var planeWorld = new GodotVec2[planeLocal.Length];
        for (int i = 0; i < planeLocal.Length; i++)
            planeWorld[i] = tip + planeLocal[i].Rotated(ang);
        DrawColoredPolygon(planeWorld, _palette.Text);
    }
}

public sealed partial class BadgeEmblemView : Control
{
    private bool _victory;
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;

    public void Configure(bool victory, AirlinePalette palette)
    {
        _victory = victory;
        _palette = palette;
        CustomMinimumSize = new GodotVec2(76, 76);
        QueueRedraw();
    }

    public override void _Draw()
    {
        GodotVec2 c = Size * 0.5f;
        float r = Math.Min(Size.X, Size.Y) * 0.42f;
        Color col = _victory ? _palette.Profit : _palette.Loss;
        DrawCircle(c, r, new Color(col.R, col.G, col.B, 0.20f));
        DrawArc(c, r, 0f, Mathf.Tau, 32, col, 3.0f);
        if (_victory)
        {
            var star = new GodotVec2[10];
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.Pi / 2f + i * (Mathf.Tau / 10f);
                float rr = (i % 2 == 0) ? r * 0.62f : r * 0.28f;
                star[i] = c + new GodotVec2(Mathf.Cos(a) * rr, Mathf.Sin(a) * rr);
            }
            DrawColoredPolygon(star, _palette.HubGold);
        }
        else
        {
            DrawLine(c + new GodotVec2(-r * 0.36f, -r * 0.36f), c + new GodotVec2(r * 0.36f, r * 0.36f), col, 4.5f);
            DrawLine(c + new GodotVec2(-r * 0.36f, r * 0.36f), c + new GodotVec2(r * 0.36f, -r * 0.36f), col, 4.5f);
        }
    }
}
