using System;
using System.Collections.Generic;
using System.Linq;
using Atc.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace Atc.GodotUi;

public enum ChartTab
{
    Iap,
    Star,
    Sid,
    Ad
}

public partial class ChartViewerPanel : PanelContainer
{
    private Label _titleLabel = null!;
    private OptionButton _procSelector = null!;
    private ChartSurface _surface = null!;
    private Button _paperToggle = null!;
    private Button _overlayToggle = null!;

    private AirportDefinition? _airport;
    private ChartTab _tab = ChartTab.Iap;
    private ProcedureDefinition? _activeProcedure;
    private bool _paperMode;
    private bool _overlayActive;
    private RadarPalette _palette = RadarTheme.MilitaryP31;

    public event Action<string?>? HoverFixChanged;
    public event Action<string?>? OverlayProcedureChanged;
    public event Action? CloseRequested;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(320, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        AddChild(root);

        var header = new HBoxContainer();
        root.AddChild(header);

        _titleLabel = new Label
        {
            Text = "CARTILLAS EFB · SOLO SIMULACIÓN",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        header.AddChild(_titleLabel);

        var closeBtn = new Button { Text = "✕" };
        closeBtn.Pressed += () => CloseRequested?.Invoke();
        header.AddChild(closeBtn);

        var tabs = new HBoxContainer();
        root.AddChild(tabs);
        AddTabButton(tabs, "IAP", ChartTab.Iap);
        AddTabButton(tabs, "STAR", ChartTab.Star);
        AddTabButton(tabs, "SID", ChartTab.Sid);
        AddTabButton(tabs, "AD", ChartTab.Ad);

        var actions = new HBoxContainer();
        root.AddChild(actions);

        _procSelector = new OptionButton { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _procSelector.ItemSelected += OnProcedureSelected;
        actions.AddChild(_procSelector);

        _paperToggle = new Button { Text = "Papel", ToggleMode = true };
        _paperToggle.Toggled += pressed =>
        {
            _paperMode = pressed;
            _surface.PaperMode = pressed;
            _surface.QueueRedraw();
        };
        actions.AddChild(_paperToggle);

        _overlayToggle = new Button { Text = "Overlay", ToggleMode = true };
        _overlayToggle.Toggled += pressed =>
        {
            _overlayActive = pressed;
            OverlayProcedureChanged?.Invoke(_overlayActive ? _activeProcedure?.Id : null);
        };
        actions.AddChild(_overlayToggle);

        _surface = new ChartSurface
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _surface.HoverFixChanged += id => HoverFixChanged?.Invoke(id);
        root.AddChild(_surface);

        var footer = new Label
        {
            Text = "SOLO SIMULACIÓN · NO APTO PARA NAVEGACIÓN REAL",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        footer.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(footer);
    }

    public void BindAirport(AirportDefinition airport)
    {
        _airport = airport;
        _titleLabel.Text = $"EFB · {airport.Icao} ({airport.City})";
        RefreshProcedures();
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 8));
        _surface.Palette = palette;
        _surface.QueueRedraw();
    }

    private void AddTabButton(HBoxContainer parent, string text, ChartTab tab)
    {
        var btn = new Button
        {
            Text = text,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        btn.Pressed += () =>
        {
            _tab = tab;
            RefreshProcedures();
        };
        parent.AddChild(btn);
    }

    private void RefreshProcedures()
    {
        _procSelector.Clear();
        _activeProcedure = null;

        if (_airport == null)
        {
            return;
        }

        IReadOnlyList<ProcedureDefinition> list = _tab switch
        {
            ChartTab.Iap => _airport.Approaches,
            ChartTab.Star => _airport.Stars,
            ChartTab.Sid => _airport.Sids,
            _ => Array.Empty<ProcedureDefinition>()
        };

        if (_tab == ChartTab.Ad)
        {
            _procSelector.AddItem($"Diagrama {_airport.Icao} · Pistas");
            _procSelector.Disabled = true;
        }
        else
        {
            _procSelector.Disabled = false;
            foreach (var proc in list)
            {
                _procSelector.AddItem($"{proc.Id} — {proc.Name}");
            }
            if (list.Count > 0)
            {
                _activeProcedure = list[0];
            }
        }

        _surface.Bind(_airport, _tab, _activeProcedure);
        if (_overlayActive)
        {
            OverlayProcedureChanged?.Invoke(_activeProcedure?.Id);
        }
    }

    private void OnProcedureSelected(long index)
    {
        if (_airport == null)
        {
            return;
        }

        IReadOnlyList<ProcedureDefinition> list = _tab switch
        {
            ChartTab.Iap => _airport.Approaches,
            ChartTab.Star => _airport.Stars,
            ChartTab.Sid => _airport.Sids,
            _ => Array.Empty<ProcedureDefinition>()
        };

        if (index >= 0 && index < list.Count)
        {
            _activeProcedure = list[(int)index];
            _surface.Bind(_airport, _tab, _activeProcedure);
            if (_overlayActive)
            {
                OverlayProcedureChanged?.Invoke(_activeProcedure.Id);
            }
        }
    }

    private sealed partial class ChartSurface : Control
    {
        private AirportDefinition? _airport;
        private ChartTab _tab;
        private ProcedureDefinition? _procedure;
        private readonly List<(string FixId, GodotVec2 Pos)> _hitFixes = new();

        public RadarPalette Palette { get; set; } = RadarTheme.MilitaryP31;
        public bool PaperMode { get; set; }
        public event Action<string?>? HoverFixChanged;

        public void Bind(AirportDefinition airport, ChartTab tab, ProcedureDefinition? procedure)
        {
            _airport = airport;
            _tab = tab;
            _procedure = procedure;
            QueueRedraw();
        }

        public override void _GuiInput(InputEvent @event)
        {
            if (@event is InputEventMouseMotion mm)
            {
                string? found = null;
                foreach (var (id, pos) in _hitFixes)
                {
                    if (mm.Position.DistanceTo(pos) < 18f)
                    {
                        found = id;
                        break;
                    }
                }
                HoverFixChanged?.Invoke(found);
            }
        }

        public override void _Draw()
        {
            _hitFixes.Clear();
            var bg = PaperMode ? Palette.ChartPaperBg : Palette.RadarBackground;
            var ink = PaperMode ? Palette.ChartPaperInk : Palette.TextPrimary;
            var muted = PaperMode ? new Color("#475569") : Palette.TextMuted;
            var accent = PaperMode ? new Color("#0369A1") : Palette.Selected;
            var warn = PaperMode ? new Color("#B91C1C") : Palette.Critical;

            DrawRect(new Rect2(GodotVec2.Zero, Size), bg);
            if (_airport == null)
            {
                return;
            }

            var font = ThemeDB.FallbackFont;
            var proj = _airport.CreateProjection();

            // Briefing Strip
            var stripRect = new Rect2(8, 8, Size.X - 16, 62);
            DrawRect(stripRect, PaperMode ? new Color("#E5E0D3") : Palette.SurfaceElevated);
            DrawRect(stripRect, muted with { A = 0.6f }, false, 1.0f);

            string title = _procedure != null ? $"{_airport.Icao} · {_procedure.Name}" : $"{_airport.Icao} · DIAGRAMA DE AEROPUERTO";
            DrawString(font, new GodotVec2(16, 28), title, HorizontalAlignment.Left, -1, 13, ink);
            DrawString(font, new GodotVec2(16, 46), $"ELEV {_airport.ElevationFeet:0} ft  |  TA {_airport.TransitionAltitudeFeet:0} ft  |  VAR {_airport.MagneticVariation:+0.0;-0.0}°", HorizontalAlignment.Left, -1, 11, muted);

            if (_tab == ChartTab.Iap && _procedure != null)
            {
                var rwy = _airport.FindRunway(_procedure.Runways.FirstOrDefault());
                if (rwy?.Ils != null)
                {
                    DrawString(font, new GodotVec2(16, 62), $"LOC {rwy.Ils.Ident} {rwy.Ils.FrequencyMhz:0.00} ({rwy.Ils.Category}) · CRS {rwy.HeadingMag:000}° · GS {rwy.Ils.GlideslopeDeg:0.0}° · DA {rwy.Ils.DaFeet:0} ft", HorizontalAlignment.Left, -1, 10, accent);
                }
            }
            else
            {
                var vors = _airport.Fixes.Where(f => f.IsVor).Take(5).Select(f => $"{f.Id} {f.Frequency}");
                DrawString(font, new GodotVec2(16, 62), $"VOR/DME: {string.Join(" · ", vors)}", HorizontalAlignment.Left, -1, 10, accent);
            }

            // Plan View área
            float profileHeight = _tab == ChartTab.Iap ? Math.Max(140f, Size.Y * 0.28f) : 0f;
            var planRect = new Rect2(8, 78, Size.X - 16, Size.Y - 86 - profileHeight);
            DrawRect(planRect, bg.Darkened(PaperMode ? 0.02f : -0.02f));
            DrawRect(planRect, muted with { A = 0.45f }, false, 1.0f);

            var planCenter = planRect.GetCenter();
            float pxPerNm = (float)(Math.Min(planRect.Size.X, planRect.Size.Y) * 0.42 / Math.Max(10.0, _airport.RadarRangeNm));
            if (_tab == ChartTab.Ad)
            {
                pxPerNm *= 5.0f;
            }

            GodotVec2 ToPlan(Atc.Simulation.Vector2 nm) => planCenter + new GodotVec2((float)nm.X, (float)nm.Y) * pxPerNm;

            // MSA circle 25 NM en esquina superior derecha del Plan View
            if (_tab != ChartTab.Ad)
            {
                var msaCenter = new GodotVec2(planRect.End.X - 58, planRect.Position.Y + 58);
                DrawArc(msaCenter, 42f, 0, Mathf.Tau, 48, muted, 1.2f);
                DrawString(font, msaCenter + new GodotVec2(-24, -46), "MSA 25NM", HorizontalAlignment.Left, -1, 9, muted);
                foreach (var s in _airport.MsaSectors)
                {
                    float a1 = Mathf.DegToRad((float)s.FromBearing);
                    var dir1 = new GodotVec2(Mathf.Sin(a1), -Mathf.Cos(a1));
                    DrawLine(msaCenter, msaCenter + dir1 * 42f, muted with { A = 0.6f }, 1.0f);
                    float mid = Mathf.DegToRad((float)((s.FromBearing + s.ToBearing) * 0.5));
                    var labelPt = msaCenter + new GodotVec2(Mathf.Sin(mid), -Mathf.Cos(mid)) * 24f + new GodotVec2(-14, 4);
                    DrawString(font, labelPt, $"{s.MinAltitudeFeet / 100:000}", HorizontalAlignment.Left, -1, 10, ink);
                }
            }

            // Zonas de exclusión en cartilla
            foreach (var z in _airport.ExclusionZones)
            {
                if (z.Center is { Length: 2 } && z.RadiusNm is > 0)
                {
                    var c = ToPlan(proj.ToLocalNm(new GeoCoordinate(z.Center[0], z.Center[1])));
                    DrawCircle(c, (float)(z.RadiusNm.Value * pxPerNm), warn with { A = 0.14f });
                    DrawArc(c, (float)(z.RadiusNm.Value * pxPerNm), 0, Mathf.Tau, 32, warn with { A = 0.7f }, 1.0f);
                }
                else if (z.Polygon is { Length: >= 3 })
                {
                    var pts = z.Polygon.Select(p => ToPlan(proj.ToLocalNm(new GeoCoordinate(p[0], p[1])))).ToArray();
                    DrawColoredPolygon(pts, warn with { A = 0.14f });
                    for (int i = 0; i < pts.Length; i++)
                    {
                        DrawLine(pts[i], pts[(i + 1) % pts.Length], warn with { A = 0.7f }, 1.0f);
                    }
                }
            }

            // Pistas
            foreach (var rwy in _airport.Runways)
            {
                var thr = proj.ToLocalNm(rwy.ThresholdCoordinate);
                double trueHdg = proj.MagneticToTrue(rwy.HeadingMag);
                var end = thr + Atc.Simulation.Vector2.FromHeading(trueHdg, rwy.LengthNm);
                DrawLine(ToPlan(thr), ToPlan(end), ink, _tab == ChartTab.Ad ? 4.0f : 2.5f);
                if (rwy.Ils != null && _tab is ChartTab.Iap or ChartTab.Ad)
                {
                    var farL = ToPlan(thr - Atc.Simulation.Vector2.FromHeading(trueHdg - 3.0, 9.0));
                    var farR = ToPlan(thr - Atc.Simulation.Vector2.FromHeading(trueHdg + 3.0, 9.0));
                    DrawColoredPolygon(new[] { ToPlan(thr), farL, ToPlan(thr - Atc.Simulation.Vector2.FromHeading(trueHdg, 9.0)) }, accent with { A = 0.22f });
                    DrawLine(ToPlan(thr), farL, accent with { A = 0.6f }, 1.0f);
                    DrawLine(ToPlan(thr), farR, accent with { A = 0.6f }, 1.0f);
                }
                if (_tab == ChartTab.Ad)
                {
                    string ilsTxt = rwy.Ils != null ? $" · {rwy.Ils.Ident} {rwy.Ils.FrequencyMhz:0.00}" : "";
                    DrawString(font, ToPlan(thr) + new GodotVec2(6, 4), $"RWY {rwy.Id} ({rwy.LengthFeet:0} ft){ilsTxt}", HorizontalAlignment.Left, -1, 10, ink);
                }
            }

            // Balizas VOR en el Plan View de la cartilla
            foreach (var vor in _airport.Fixes.Where(f => f.IsVor))
            {
                var pt = ToPlan(proj.ToLocalNm(vor.Coordinate));
                if (!planRect.HasPoint(pt))
                {
                    continue;
                }
                _hitFixes.Add((vor.Id, pt));
                DrawArc(pt, 5.0f, 0, Mathf.Tau, 6, accent with { A = 0.85f }, 1.2f);
                DrawString(font, pt + new GodotVec2(7, 4), $"{vor.Id} {vor.Frequency}", HorizontalAlignment.Left, -1, 9, accent with { A = 0.85f });
            }

            // Procedimiento activo (Plan View)
            if (_procedure != null)
            {
                GodotVec2? prev = null;
                foreach (var leg in _procedure.Legs)
                {
                    var fix = _airport.FindFix(leg.FixId);
                    if (fix == null)
                    {
                        continue;
                    }
                    var pt = ToPlan(proj.ToLocalNm(fix.Coordinate));
                    _hitFixes.Add((fix.Id, pt));
                    if (prev.HasValue)
                    {
                        DrawLine(prev.Value, pt, accent, 2.2f);
                    }
                    DrawCircle(pt, 4f, accent);
                    string altTxt = leg.AltitudeFeet.HasValue ? FormatConstraint(leg) : "";
                    string spdTxt = leg.MaxSpeedKnots.HasValue ? $" MAX {leg.MaxSpeedKnots:0}KT" : "";
                    DrawString(font, pt + new GodotVec2(7, -4), $"{fix.Id} {altTxt}{spdTxt}", HorizontalAlignment.Left, -1, 11, ink);
                    prev = pt;
                }
            }

            // Profile View para cartillas IAP
            if (_tab == ChartTab.Iap && _procedure != null)
            {
                var profRect = new Rect2(8, planRect.End.Y + 6, Size.X - 16, profileHeight - 6);
                DrawRect(profRect, PaperMode ? new Color("#ECE8DC") : Palette.SurfaceElevated);
                DrawRect(profRect, muted with { A = 0.5f }, false, 1.0f);
                DrawString(font, profRect.Position + new GodotVec2(10, 16), "PERFIL VERTICAL (corte lateral)", HorizontalAlignment.Left, -1, 11, muted);

                var fixLegs = _procedure.Legs.Where(l => !string.IsNullOrWhiteSpace(l.FixId)).ToArray();
                if (fixLegs.Length >= 2)
                {
                    double maxAlt = Math.Max(_airport.ElevationFeet + 5000, fixLegs.Max(l => l.AltitudeFeet ?? _airport.ElevationFeet));
                    double minAlt = _airport.ElevationFeet;
                    float x0 = profRect.Position.X + 40;
                    float x1 = profRect.End.X - 40;
                    float yBot = profRect.End.Y - 26;
                    float yTop = profRect.Position.Y + 34;

                    GodotVec2? prev = null;
                    for (int i = 0; i < fixLegs.Length; i++)
                    {
                        float t = (float)i / (fixLegs.Length - 1);
                        double alt = fixLegs[i].AltitudeFeet ?? minAlt;
                        float norm = (float)Math.Clamp((alt - minAlt) / Math.Max(1.0, maxAlt - minAlt), 0.0, 1.0);
                        var pt = new GodotVec2(Mathf.Lerp(x0, x1, t), Mathf.Lerp(yBot, yTop, norm));
                        if (prev.HasValue)
                        {
                            DrawLine(prev.Value, pt, accent, 2.2f);
                        }
                        DrawCircle(pt, 3.5f, accent);
                        // Cruz de Malta en el penúltimo fix (FAF)
                        if (i == fixLegs.Length - 2)
                        {
                            DrawString(font, pt + new GodotVec2(-6, -8), "✠", HorizontalAlignment.Left, -1, 14, warn);
                        }
                        DrawString(font, new GodotVec2(pt.X - 18, yBot + 16), fixLegs[i].FixId ?? "", HorizontalAlignment.Left, -1, 10, ink);
                        DrawString(font, pt + new GodotVec2(-16, 14), FormatConstraint(fixLegs[i]), HorizontalAlignment.Left, -1, 10, muted);
                        prev = pt;
                    }
                    DrawLine(new GodotVec2(x0, yBot), new GodotVec2(x1, yBot), muted, 1.2f);
                }
            }
        }

        private static string FormatConstraint(ProcedureLeg leg)
        {
            if (!leg.AltitudeFeet.HasValue)
            {
                return "";
            }
            string alt = $"{leg.AltitudeFeet.Value:0}";
            return leg.AltitudeConstraint switch
            {
                "At" => $"={alt}",
                "AtOrAbove" => $"≥{alt}",
                "AtOrBelow" => $"≤{alt}",
                "Between" when leg.AltitudeMaxFeet.HasValue => $"{alt}-{leg.AltitudeMaxFeet.Value:0}",
                _ => alt
            };
        }
    }
}
