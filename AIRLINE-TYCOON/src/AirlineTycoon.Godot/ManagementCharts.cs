using System;
using System.Collections.Generic;
using System.Linq;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public sealed partial class CashHistoryChart : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private IReadOnlyList<DailyHistoryEntry> _history = Array.Empty<DailyHistoryEntry>();
    private bool _showRevCost;

    public CashHistoryChart(bool showRevCost = false)
    {
        _showRevCost = showRevCost;
        CustomMinimumSize = new GodotVec2(10, 148);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void UpdateData(IReadOnlyList<DailyHistoryEntry> history, AirlinePalette palette)
    {
        _history = history;
        _palette = palette;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 80f || h < 60f) return;
        Font? font = ThemeDB.FallbackFont;

        DrawRect(new Rect2(0, 0, w, h), _palette.CardBg, true);
        DrawRect(new Rect2(0, 0, w, h), _palette.Border, false, 1f);

        float padL = 56f, padR = 12f, padT = 26f, padB = 20f;
        float pw = w - padL - padR;
        float ph = h - padT - padB;
        if (pw < 20f || ph < 20f) return;

        string title = _showRevCost ? "INGRESOS VS GASTOS DIARIOS" : "EVOLUCIÓN DE CAJA ($M)";
        if (font != null)
            DrawString(font, new GodotVec2(10, 17), title, HorizontalAlignment.Left, w - 20f, 12, _palette.TextMuted);

        if (_history.Count < 2)
        {
            if (font != null)
                DrawString(font, new GodotVec2(padL, padT + ph * 0.52f), "Avanza días para ver la curva histórica…", HorizontalAlignment.Left, pw, 13, _palette.TextMuted);
            return;
        }

        // Rango vertical
        double minV = 0, maxV = 1;
        if (_showRevCost)
        {
            maxV = _history.Max(e => Math.Max(e.RevenueUsd, e.CostUsd));
            minV = 0;
            if (maxV < 10_000) maxV = 100_000;
            maxV *= 1.15;
        }
        else
        {
            minV = _history.Min(e => e.CashUsd);
            maxV = _history.Max(e => e.CashUsd);
            if (Math.Abs(maxV - minV) < 1_000_000)
            {
                minV -= 5_000_000;
                maxV += 5_000_000;
            }
            else
            {
                double pad = (maxV - minV) * 0.12;
                minV -= pad;
                maxV += pad;
            }
        }

        float ToY(double v) => padT + ph - (float)((v - minV) / (maxV - minV)) * ph;
        float ToX(int i) => padL + (i / (float)(_history.Count - 1)) * pw;

        // Rejilla horizontal
        Color grid = new(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.25f);
        for (int g = 0; g <= 3; g++)
        {
            double val = minV + ((maxV - minV) * g / 3.0);
            float gy = ToY(val);
            DrawLine(new GodotVec2(padL, gy), new GodotVec2(w - padR, gy), grid, 1f);
            if (font != null)
            {
                string lbl = _showRevCost ? FormatShortUsd(val) : $"${val / 1_000_000.0:0.0}M";
                DrawString(font, new GodotVec2(4, gy + 4f), lbl, HorizontalAlignment.Right, padL - 8f, 11, _palette.TextMuted);
            }
        }

        if (_showRevCost)
        {
            var revPts = new GodotVec2[_history.Count];
            var costPts = new GodotVec2[_history.Count];
            for (int i = 0; i < _history.Count; i++)
            {
                float x = ToX(i);
                revPts[i] = new GodotVec2(x, ToY(_history[i].RevenueUsd));
                costPts[i] = new GodotVec2(x, ToY(_history[i].CostUsd));
            }
            DrawPolyline(costPts, _palette.Loss, 2.2f);
            DrawPolyline(revPts, _palette.Profit, 2.4f);

            // Leyenda compacta derecha arriba
            if (font != null)
            {
                DrawRect(new Rect2(w - 150f, 7f, 10f, 8f), _palette.Profit, true);
                DrawString(font, new GodotVec2(w - 136f, 16f), "Ingr.", HorizontalAlignment.Left, 50f, 11, _palette.Text);
                DrawRect(new Rect2(w - 86f, 7f, 10f, 8f), _palette.Loss, true);
                DrawString(font, new GodotVec2(w - 72f, 16f), "Gasto", HorizontalAlignment.Left, 55f, 11, _palette.Text);
            }
        }
        else
        {
            // Línea base cero si cae dentro del rango
            if (minV < 0 && maxV > 0)
            {
                float zy = ToY(0);
                DrawLine(new GodotVec2(padL, zy), new GodotVec2(w - padR, zy), new Color(_palette.Warn.R, _palette.Warn.G, _palette.Warn.B, 0.55f), 1.3f);
            }

            bool trendingUp = _history[^1].CashUsd >= _history[0].CashUsd;
            Color lineCol = trendingUp ? _palette.Profit : _palette.Loss;
            var pts = new GodotVec2[_history.Count];
            for (int i = 0; i < _history.Count; i++)
                pts[i] = new GodotVec2(ToX(i), ToY(_history[i].CashUsd));

            var fill = new GodotVec2[_history.Count + 2];
            for (int i = 0; i < _history.Count; i++) fill[i] = pts[i];
            fill[^2] = new GodotVec2(pts[^1].X, padT + ph);
            fill[^1] = new GodotVec2(pts[0].X, padT + ph);
            DrawColoredPolygon(fill, new Color(lineCol.R, lineCol.G, lineCol.B, _palette.IsLight ? 0.16f : 0.18f));
            DrawPolyline(pts, lineCol, 2.5f);
            DrawCircle(pts[^1], 4.0f, lineCol);
        }

        // Eje X días
        if (font != null)
        {
            DrawString(font, new GodotVec2(padL, h - 5f), $"D{_history[0].Day:0}", HorizontalAlignment.Left, 60f, 11, _palette.TextMuted);
            DrawString(font, new GodotVec2(w - padR - 55f, h - 5f), $"D{_history[^1].Day:0}", HorizontalAlignment.Right, 55f, 11, _palette.TextMuted);
        }
    }

    private static string FormatShortUsd(double val)
    {
        double abs = Math.Abs(val);
        string sign = val < 0 ? "-" : "";
        if (abs >= 1_000_000) return $"{sign}${abs / 1_000_000.0:0.0}M";
        if (abs >= 1_000) return $"{sign}${abs / 1_000.0:0}K";
        return $"{sign}${abs:0}";
    }
}

public sealed partial class RouteProfitChart : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private IReadOnlyList<AirlineRoute> _routes = Array.Empty<AirlineRoute>();

    public RouteProfitChart()
    {
        CustomMinimumSize = new GodotVec2(10, 120);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void UpdateData(IReadOnlyList<AirlineRoute> routes, AirlinePalette palette)
    {
        _routes = routes.OrderByDescending(r => r.DailyProfitUsd).Take(6).ToArray();
        _palette = palette;
        float h = Math.Max(78f, 32f + (_routes.Count * 22f));
        CustomMinimumSize = new GodotVec2(10, h);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 90f || h < 40f) return;
        Font? font = ThemeDB.FallbackFont;

        DrawRect(new Rect2(0, 0, w, h), _palette.CardBg, true);
        DrawRect(new Rect2(0, 0, w, h), _palette.Border, false, 1f);
        if (font != null)
            DrawString(font, new GodotVec2(10, 17), "RENTABILIDAD POR RUTA (TOP 6)", HorizontalAlignment.Left, w - 20f, 12, _palette.TextMuted);

        if (_routes.Count == 0)
        {
            if (font != null)
                DrawString(font, new GodotVec2(10, h * 0.58f), "Sin rutas activas todavía.", HorizontalAlignment.Left, w - 20f, 13, _palette.TextMuted);
            return;
        }

        double maxAbs = Math.Max(10_000.0, _routes.Max(r => Math.Abs((double)r.DailyProfitUsd)));
        float lblW = 86f;
        float valW = 68f;
        float barAreaX = lblW + 6f;
        float barAreaW = Math.Max(30f, w - lblW - valW - 18f);
        float zeroX = barAreaX + (barAreaW * 0.5f);

        // Si todas son >= 0, arrancamos barras desde la izquierda para mayor lectura
        bool hasNegative = _routes.Any(r => r.DailyProfitUsd < 0);
        if (!hasNegative) zeroX = barAreaX;

        DrawLine(new GodotVec2(zeroX, 24f), new GodotVec2(zeroX, h - 8f), new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.45f), 1f);

        float rowY = 26f;
        for (int i = 0; i < _routes.Count; i++)
        {
            var r = _routes[i];
            var o = WorldCatalog.FindAirport(r.OriginIcao);
            var d = WorldCatalog.FindAirport(r.DestIcao);
            string pair = $"{o?.Iata ?? r.OriginIcao}-{d?.Iata ?? r.DestIcao}";
            float cy = rowY + (i * 22f);

            if (font != null)
                DrawString(font, new GodotVec2(8f, cy + 13f), pair, HorizontalAlignment.Left, lblW, 12, _palette.Text);

            float maxBarW = hasNegative ? barAreaW * 0.5f : barAreaW;
            float bw = (float)(Math.Abs(r.DailyProfitUsd) / maxAbs) * maxBarW;
            bw = Math.Max(r.DailyProfitUsd == 0 ? 1f : 3f, bw);
            Color col = r.DailyProfitUsd > 15_000 ? _palette.Profit : r.DailyProfitUsd >= 0 ? _palette.Warn : _palette.Loss;
            float bx = r.DailyProfitUsd >= 0 ? zeroX : zeroX - bw;
            DrawRect(new Rect2(bx, cy + 3f, bw, 13f), col, true);

            if (font != null)
            {
                string vt = $"{r.DailyProfitUsd / 1000.0:+0;-0;0}K";
                DrawString(font, new GodotVec2(w - valW - 8f, cy + 13f), vt, HorizontalAlignment.Right, valW, 12, col);
            }
        }
    }
}

public sealed partial class ExpenseDonutChart : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private ExpenseBreakdown _expenses = new(0, 0, 0, 0, 0);

    public ExpenseDonutChart()
    {
        CustomMinimumSize = new GodotVec2(10, 148);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void UpdateData(ExpenseBreakdown expenses, AirlinePalette palette)
    {
        _expenses = expenses;
        _palette = palette;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 100f || h < 80f) return;
        Font? font = ThemeDB.FallbackFont;

        DrawRect(new Rect2(0, 0, w, h), _palette.CardBg, true);
        DrawRect(new Rect2(0, 0, w, h), _palette.Border, false, 1f);
        if (font != null)
            DrawString(font, new GodotVec2(10, 17), "DESGLOSE DE GASTOS DIARIOS", HorizontalAlignment.Left, w - 20f, 12, _palette.TextMuted);

        long total = _expenses.TotalUsd;
        float radius = Math.Min(h - 46f, w * 0.34f) * 0.48f;
        radius = Math.Max(26f, radius);
        GodotVec2 center = new(radius + 22f, (h + 18f) * 0.5f);

        if (total <= 0)
        {
            DrawArc(center, radius, 0f, Mathf.Tau, 32, _palette.Border, 14f);
            if (font != null)
                DrawString(font, new GodotVec2(center.X + radius + 18f, center.Y + 4f), "Sin gastos registrados aún", HorizontalAlignment.Left, w - radius - 48f, 12, _palette.TextMuted);
            return;
        }

        var slices = new (string Label, long Val, Color Col)[]
        {
            ("Combustible", _expenses.FuelUsd, _palette.Warn),
            ("Tasas/Trip.", _expenses.LandingAndCrewUsd, _palette.Accent),
            ("Leasing", _expenses.LeasingUsd, _palette.Loss),
            ("Mantenim.", _expenses.MaintenanceUsd, _palette.Profit),
            ("Intereses", _expenses.InterestUsd, _palette.HubGold)
        };

        float startAngle = -Mathf.Pi / 2f;
        foreach (var sl in slices)
        {
            if (sl.Val <= 0) continue;
            float sweep = (float)((sl.Val / (double)total) * Math.Tau);
            DrawArc(center, radius, startAngle, startAngle + sweep, Math.Max(6, (int)(sweep * 14f)), sl.Col, 15f);
            startAngle += sweep;
        }

        // Centro
        if (font != null)
        {
            string totStr = total >= 1_000_000 ? $"${total / 1_000_000.0:0.0}M" : $"${total / 1_000.0:0}K";
            DrawString(font, new GodotVec2(center.X - radius, center.Y + 5f), totStr, HorizontalAlignment.Center, radius * 2f, 12, _palette.Text);
        }

        // Leyenda derecha
        float lx = center.X + radius + 20f;
        float ly = 34f;
        float lw = Math.Max(40f, w - lx - 10f);
        foreach (var sl in slices)
        {
            float pct = (float)((sl.Val * 100.0) / total);
            DrawRect(new Rect2(lx, ly, 10f, 10f), sl.Col, true);
            if (font != null)
            {
                DrawString(font, new GodotVec2(lx + 15f, ly + 10f), $"{sl.Label} ({pct:0}%)", HorizontalAlignment.Left, lw - 15f, 12, _palette.Text);
            }
            ly += 21f;
        }
    }
}

public sealed partial class FuelGaugeView : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private double _spotUsd = 820.0;
    private double _effectiveUsd = 820.0;
    private FuelHedgeContract? _hedge;

    public FuelGaugeView()
    {
        CustomMinimumSize = new GodotVec2(10, 124);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }

    public void UpdateData(double spotUsd, double effectiveUsd, FuelHedgeContract? hedge, AirlinePalette palette)
    {
        _spotUsd = spotUsd;
        _effectiveUsd = effectiveUsd;
        _hedge = hedge;
        _palette = palette;
        QueueRedraw();
    }

    public override void _Draw()
    {
        float w = Size.X;
        float h = Size.Y;
        if (w < 100f || h < 80f) return;
        Font? font = ThemeDB.FallbackFont;

        DrawRect(new Rect2(0, 0, w, h), _palette.CardBg, true);
        DrawRect(new Rect2(0, 0, w, h), _palette.Border, false, 1f);
        if (font != null)
            DrawString(font, new GodotVec2(10, 17), "MEDIDOR JET-A1 Y COBERTURA", HorizontalAlignment.Left, w - 20f, 12, _palette.TextMuted);

        const double minP = 500.0;
        const double maxP = 1800.0;
        float r = Math.Min(h - 46f, w * 0.36f) * 0.85f;
        r = Math.Max(30f, r);
        GodotVec2 center = new(r + 24f, h - 22f);

        // Bandas de riesgo (verde -> ámbar -> rojo)
        DrawArc(center, r, Mathf.Pi, Mathf.Pi + Mathf.Pi * 0.38f, 18, _palette.Profit, 11f);
        DrawArc(center, r, Mathf.Pi + Mathf.Pi * 0.38f, Mathf.Pi + Mathf.Pi * 0.72f, 18, _palette.Warn, 11f);
        DrawArc(center, r, Mathf.Pi + Mathf.Pi * 0.72f, Mathf.Tau, 18, _palette.Loss, 11f);

        // Marcador de cobertura si existe
        if (_hedge != null)
        {
            float ht = (float)Math.Clamp((_hedge.LockedPricePerTonUsd - minP) / (maxP - minP), 0.0, 1.0);
            float hAng = Mathf.Pi + (ht * Mathf.Pi);
            GodotVec2 hp0 = center + new GodotVec2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * (r - 12f);
            GodotVec2 hp1 = center + new GodotVec2(Mathf.Cos(hAng), Mathf.Sin(hAng)) * (r + 12f);
            DrawLine(hp0, hp1, _palette.Profit, 3.0f);
        }

        // Aguja precio spot
        float st = (float)Math.Clamp((_spotUsd - minP) / (maxP - minP), 0.0, 1.0);
        float sAng = Mathf.Pi + (st * Mathf.Pi);
        GodotVec2 tip = center + new GodotVec2(Mathf.Cos(sAng), Mathf.Sin(sAng)) * (r - 4f);
        DrawLine(center, tip, _palette.Text, 2.8f);
        DrawCircle(center, 5.0f, _palette.Accent);

        // Textos derecha
        float tx = center.X + r + 22f;
        float tw = Math.Max(40f, w - tx - 10f);
        if (font != null)
        {
            Color effCol = _effectiveUsd < 900 ? _palette.Profit : _effectiveUsd < 1200 ? _palette.Warn : _palette.Loss;
            DrawString(font, new GodotVec2(tx, 46f), $"Spot: ${_spotUsd:0}/t", HorizontalAlignment.Left, tw, 13, _palette.Text);
            DrawString(font, new GodotVec2(tx, 68f), $"Efectivo: ${_effectiveUsd:0}/t", HorizontalAlignment.Left, tw, 14, effCol);
            string hTxt = _hedge != null
                ? $"Cobertura: ${_hedge.LockedPricePerTonUsd:0}/t ({_hedge.DaysRemaining:0}d)"
                : "Sin cobertura activa";
            DrawString(font, new GodotVec2(tx, 90f), hTxt, HorizontalAlignment.Left, tw, 12, _hedge != null ? _palette.Profit : _palette.TextMuted);
            DrawString(font, new GodotVec2(center.X - r, h - 6f), "$500", HorizontalAlignment.Left, 40f, 10, _palette.TextMuted);
            DrawString(font, new GodotVec2(center.X + r - 38f, h - 6f), "$1800", HorizontalAlignment.Right, 42f, 10, _palette.TextMuted);
        }
    }
}
