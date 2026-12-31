using System;
using System.Collections.Generic;
using System.Linq;
using F1.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;

namespace F1.GodotUi;

/// <summary>
/// Torre vertical compacta de tiempos (20 pilotos) con compuesto, paradas,
/// marca púrpura de vuelta rápida, borde punteado animado y popup 200% al hover.
/// </summary>
public partial class TimingTowerPanel : PanelContainer
{
    private readonly List<TowerRow> _rows = new();
    private VBoxContainer _listBox = null!;
    private Label _headerLabel = null!;
    private F1Palette _palette = GameTheme.BroadcastTv;
    private F1Session? _session;
    private CarState? _selectedCar;
    private bool _reducedMotion;
    private double _refreshAccum;

    public bool ReducedMotion
    {
        get => _reducedMotion;
        set
        {
            _reducedMotion = value;
            foreach (var r in _rows)
            {
                r.DashedBorder.ReducedMotion = value;
            }
        }
    }

    public event Action<CarState>? CarSelected;
    public event Action<CarState, Rect2>? CarHoverStarted;
    public event Action? CarHoverEnded;

    private sealed class TowerRow
    {
        public Button Button = null!;
        public ColorRect TeamBar = null!;
        public Label PosLabel = null!;
        public Label CodeLabel = null!;
        public Label GapLabel = null!;
        public Label TireBadge = null!;
        public Label PitLabel = null!;
        public Label FlBadge = null!;
        public DashedBorderOverlay DashedBorder = null!;
        public CarState? Car;
    }

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(246, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var root = new VBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 4);
        AddChild(root);

        _headerLabel = new Label
        {
            Text = "TORRE DE TIEMPOS · 20 COCHES",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        _headerLabel.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(_headerLabel);
        root.AddChild(new HSeparator());

        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        root.AddChild(scroll);

        _listBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _listBox.AddThemeConstantOverride("separation", 2);
        scroll.AddChild(_listBox);

        for (int i = 0; i < 20; i++)
        {
            var row = CreateRow(i);
            _rows.Add(row);
            _listBox.AddChild(row.Button);
        }

        ApplyPalette(_palette);
    }

    private TowerRow CreateRow(int index)
    {
        var btn = new Button
        {
            CustomMinimumSize = new GodotVec2(0, 29),
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            ClipContents = true,
            FocusMode = FocusModeEnum.None
        };

        var hbox = new HBoxContainer
        {
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None
        };
        hbox.SetAnchorsPreset(LayoutPreset.FullRect);
        hbox.AddThemeConstantOverride("separation", 4);
        btn.AddChild(hbox);

        var bar = new ColorRect
        {
            CustomMinimumSize = new GodotVec2(4, 0),
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None
        };
        hbox.AddChild(bar);

        var pos = MakeCell($"{index + 1}", 22, HorizontalAlignment.Right);
        var code = MakeCell("---", 34, HorizontalAlignment.Left);
        var gap = MakeCell("LÍDER", 64, HorizontalAlignment.Right);
        gap.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var tire = MakeCell("M", 18, HorizontalAlignment.Center);
        var pit = MakeCell("0P", 22, HorizontalAlignment.Center);
        var fl = MakeCell("FL", 20, HorizontalAlignment.Center);

        hbox.AddChild(pos);
        hbox.AddChild(code);
        hbox.AddChild(gap);
        hbox.AddChild(tire);
        hbox.AddChild(pit);
        hbox.AddChild(fl);

        var dashed = new DashedBorderOverlay { ReducedMotion = _reducedMotion };
        btn.AddChild(dashed);

        var row = new TowerRow
        {
            Button = btn,
            TeamBar = bar,
            PosLabel = pos,
            CodeLabel = code,
            GapLabel = gap,
            TireBadge = tire,
            PitLabel = pit,
            FlBadge = fl,
            DashedBorder = dashed
        };

        btn.Pressed += () =>
        {
            if (row.Car != null)
            {
                _selectedCar = row.Car;
                CarSelected?.Invoke(row.Car);
                Refresh();
            }
        };
        btn.MouseEntered += () =>
        {
            if (row.Car != null)
            {
                CarHoverStarted?.Invoke(row.Car, btn.GetGlobalRect());
            }
        };
        btn.MouseExited += () => CarHoverEnded?.Invoke();

        return row;
    }

    private static Label MakeCell(string text, float minW, HorizontalAlignment align)
    {
        var l = new Label
        {
            Text = text,
            CustomMinimumSize = new GodotVec2(minW, 0),
            HorizontalAlignment = align,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = MouseFilterEnum.Ignore,
            FocusMode = FocusModeEnum.None
        };
        l.AddThemeFontSizeOverride("font_size", 11);
        return l;
    }

    public void AttachSession(F1Session? session)
    {
        _session = session;
        _selectedCar = session?.PlayerCar;
        Refresh();
    }

    public void SetSelectedCar(CarState? car)
    {
        _selectedCar = car;
        Refresh();
    }

    public void ApplyPalette(F1Palette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 6));
        _headerLabel?.AddThemeColorOverride("font_color", palette.TextMuted);
        Refresh();
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;
        _refreshAccum += delta;
        if (_refreshAccum >= 0.14)
        {
            _refreshAccum = 0.0;
            Refresh();
        }
    }

    public void Refresh()
    {
        if (_session == null) return;
        var ordered = _session.Cars.OrderBy(c => c.PositionOrder).ToArray();

        for (int i = 0; i < _rows.Count; i++)
        {
            var r = _rows[i];
            if (i >= ordered.Length)
            {
                r.Button.Visible = false;
                r.Car = null;
                continue;
            }

            var car = ordered[i];
            r.Button.Visible = true;
            r.Car = car;
            r.TeamBar.Color = GameTheme.ParseHex(car.PrimaryHex, _palette.PrimaryAccent);

            r.PosLabel.Text = $"{car.PositionOrder}";
            r.CodeLabel.Text = car.Code;
            r.GapLabel.Text = car.InPitLane
                ? "BOX"
                : (car.PositionOrder == 1 ? "LÍDER" : $"+{car.GapToLeaderSec:0.0}s");

            var spec = TireCatalog.Get(car.Compound);
            r.TireBadge.Text = spec.Code;
            r.TireBadge.AddThemeColorOverride("font_color", GameTheme.CompoundColor(car.Compound));

            r.PitLabel.Text = $"{car.PitStops}P";
            r.PitLabel.AddThemeColorOverride("font_color", _palette.TextMuted);

            r.FlBadge.Text = car.HasFastestLap ? "FL" : "";
            r.FlBadge.AddThemeColorOverride("font_color", _palette.PurpleFastest);

            bool isSelected = ReferenceEquals(car, _selectedCar);
            var bg = car.IsPlayer
                ? _palette.SurfaceElevated.Lightened(0.08f)
                : (isSelected ? _palette.SurfaceElevated : _palette.Background);
            var border = isSelected
                ? _palette.SecondaryAccent
                : (car.IsPlayer ? _palette.Warning : _palette.Border);

            r.Button.AddThemeStyleboxOverride("normal", GameTheme.MakeBox(bg, border, 1, 3, 2));
            r.Button.AddThemeStyleboxOverride("hover", GameTheme.MakeBox(bg.Lightened(0.08f), _palette.PrimaryAccent, 1, 3, 2));
            r.PosLabel.AddThemeColorOverride("font_color", car.IsPlayer ? _palette.Warning : _palette.TextMuted);
            r.CodeLabel.AddThemeColorOverride("font_color", car.IsPlayer ? _palette.Warning : _palette.TextPrimary);
            r.GapLabel.AddThemeColorOverride("font_color", car.InPitLane ? _palette.DrsGreen : _palette.TextPrimary);

            r.DashedBorder.Configure(isSelected, _palette.SecondaryAccent);
        }
    }
}
