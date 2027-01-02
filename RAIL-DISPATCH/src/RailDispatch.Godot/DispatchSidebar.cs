using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using RailDispatch.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RailDispatch.GodotUi;

public sealed partial class DispatchSidebar : PanelContainer
{
    public Action<string>? OnStatusMessage { get; set; }
    public Action<GameEventKind>? OnAudioTrigger { get; set; }

    private RailSession? _session;
    private GamePalette _palette = GameTheme.Palettes[0];

    private Label _creditsLbl = null!;
    private Label _puncLbl = null!;
    private Label _delivLbl = null!;
    private Label _collLbl = null!;
    private Label _scoreLbl = null!;
    private Button _brakeBtn = null!;
    private Label _hintLbl = null!;
    private VBoxContainer _timetableBox = null!;
    private VBoxContainer _upgradesBox = null!;
    private readonly List<Button> _upgradeButtons = new();
    private double _refreshTimer;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(270, 0);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto
        };
        AddChild(scroll);

        var vb = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        vb.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(vb);

        // KPI header
        vb.AddChild(MakeSectionTitle("PANEL DE CONTROL"));
        var kpiGrid = new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        kpiGrid.AddThemeConstantOverride("h_separation", 6);
        kpiGrid.AddThemeConstantOverride("v_separation", 4);
        vb.AddChild(kpiGrid);

        _creditsLbl = MakeKpiCell(kpiGrid, "Créditos", "$0");
        _puncLbl = MakeKpiCell(kpiGrid, "Puntualidad", "100%");
        _delivLbl = MakeKpiCell(kpiGrid, "Entregados", "0/0");
        _collLbl = MakeKpiCell(kpiGrid, "Colisiones", "0/3");
        _scoreLbl = MakeKpiCell(kpiGrid, "Puntos", "0");
        // Spacer cell to keep balanced grid
        kpiGrid.AddChild(new Control());

        // Emergency Brake button
        _brakeBtn = new Button
        {
            Text = "🛑 FRENO EMERG. (Espacio)",
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 42),
            ClipText = true
        };
        _brakeBtn.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        _brakeBtn.Pressed += () =>
        {
            if (_session == null) return;
            _session.ToggleEmergencyBrake();
            OnAudioTrigger?.Invoke(_session.EmergencyBrakeActive ? GameEventKind.EmergencyBrake : GameEventKind.Click);
            RefreshImmediate();
        };
        vb.AddChild(_brakeBtn);

        // Advisor Hint box
        var hintPanel = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _hintLbl = new Label
        {
            Text = "Listo para despachar.",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _hintLbl.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        hintPanel.AddChild(_hintLbl);
        vb.AddChild(hintPanel);

        // Upgrades shop
        vb.AddChild(MakeSectionTitle("MEJORAS DE RED"));
        _upgradesBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _upgradesBox.AddThemeConstantOverride("separation", 5);
        vb.AddChild(_upgradesBox);

        // Upcoming & active timetable cards
        vb.AddChild(MakeSectionTitle("HORARIOS / TRENES"));
        _timetableBox = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _timetableBox.AddThemeConstantOverride("separation", 5);
        vb.AddChild(_timetableBox);
    }

    public void Bind(RailSession session)
    {
        _session = session;
        RefreshImmediate();
    }

    public void ApplyPalette(GamePalette p)
    {
        _palette = p;
        AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgPanel, p.Border, 1, 0, 8));
        RefreshImmediate();
    }

    public override void _Process(double delta)
    {
        if (_session == null) return;
        _refreshTimer += delta;
        if (_refreshTimer >= 0.25)
        {
            _refreshTimer = 0;
            RefreshImmediate();
        }
    }

    public void RefreshImmediate()
    {
        if (_session == null) return;

        _creditsLbl.Text = $"${_session.Credits}";
        _puncLbl.Text = $"{_session.PunctualityPercent}%";
        _delivLbl.Text = _session.Mode == GameMode.Campaign
            ? $"{_session.DeliveredCount}/{_session.Network.TargetDeliveries}"
            : $"{_session.DeliveredCount} (∞)";
        _collLbl.Text = $"{_session.CollisionCount}/{_session.Network.MaxCollisions}";
        _scoreLbl.Text = $"{_session.Score}";

        _collLbl.AddThemeColorOverride("font_color", _session.CollisionCount > 0 ? _palette.Danger : _palette.Success);
        _puncLbl.AddThemeColorOverride("font_color", _session.PunctualityPercent >= 85 ? _palette.Success : (_session.PunctualityPercent >= 60 ? _palette.Warning : _palette.Danger));

        if (_session.EmergencyBrakeActive)
        {
            _brakeBtn.Text = "▶ REANUDAR TRÁFICO (Espacio)";
            _brakeBtn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(_palette.Danger, _palette.TextPrimary, 2, 5, 6));
        }
        else
        {
            _brakeBtn.Text = "🛑 FRENO EMERG. (Espacio)";
            _brakeBtn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(_palette.BgCard, _palette.Danger, 1, 5, 6));
        }

        _hintLbl.Text = _session.GetNextHint();

        // Refresh upgrade buttons
        ClearChildren(_upgradesBox);
        _upgradeButtons.Clear();
        foreach (var offer in _session.GetAvailableUpgrades())
        {
            var captured = offer;
            bool affordable = offer.Available && _session.Credits >= offer.Cost;
            string btnText = offer.Applied
                ? $"✓ {offer.ShortLabel}"
                : $"{offer.ShortLabel} · ${offer.Cost}";

            var btn = new Button
            {
                Text = btnText,
                TooltipText = offer.Description,
                Disabled = !affordable,
                FocusMode = FocusModeEnum.None,
                SizeFlagsHorizontal = SizeFlags.ExpandFill,
                CustomMinimumSize = new GodotVec2(10, 34),
                ClipText = true
            };
            btn.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
            if (affordable)
            {
                btn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(_palette.BgHeader, _palette.Accent, 1, 5, 5));
            }
            btn.Pressed += () =>
            {
                if (_session == null) return;
                if (_session.PurchaseUpgrade(captured.Kind, captured.TargetId))
                {
                    OnAudioTrigger?.Invoke(GameEventKind.UpgradePurchased);
                }
                else
                {
                    OnAudioTrigger?.Invoke(GameEventKind.ErrorAlert);
                }
                RefreshImmediate();
            };
            _upgradesBox.AddChild(btn);
            _upgradeButtons.Add(btn);
        }

        // Refresh timetable cards (active trains first, then next 5 upcoming)
        ClearChildren(_timetableBox);
        foreach (var tr in _session.Trains.Take(5))
        {
            string stateTag = tr.State switch
            {
                TrainState.StoppedAtSignal => "SEÑAL",
                TrainState.EmergencyStopped => "FRENO",
                TrainState.DwellingAtStation => "ANDÉN",
                TrainState.Collided => "CHOQUE",
                _ => $"{tr.Speed:0} km/h"
            };
            double rem = tr.ScheduledArrivalTime - _session.ElapsedSeconds;
            string eta = rem >= 0 ? $"ETA {rem:0}s" : $"Retr. {-rem:0}s";
            string dest = _session.GetNode(tr.ExitPortalId)?.Name ?? "Salida";
            AddTimetableCard(tr.Type, tr.Callsign, $"→ {dest} · {eta}", stateTag, active: true);
        }

        foreach (var up in _session.UpcomingTimetable.Take(4))
        {
            double inSec = Math.Max(0, up.SpawnTime - _session.ElapsedSeconds);
            string orig = _session.GetNode(up.EntryPortalId)?.Name ?? "Entrada";
            AddTimetableCard(up.Type, up.Callsign, $"{orig} · en {inSec:0}s", "PRÓX.", active: false);
        }
    }

    private void AddTimetableCard(TrainType type, string callsign, string detail, string badge, bool active)
    {
        Color accent = GameTheme.GetTrainColor(type);
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        card.AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(active ? _palette.BgCard : _palette.BgWindow, accent, active ? 2 : 1, 5, 5));

        var row = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        row.AddThemeConstantOverride("separation", 6);
        card.AddChild(row);

        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 0);
        row.AddChild(left);

        var title = new Label
        {
            Text = $"{callsign} · {TrainSpec.Catalog[type].ShortCode}",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        title.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        title.AddThemeColorOverride("font_color", active ? _palette.TextPrimary : _palette.TextMuted);
        left.AddChild(title);

        var sub = new Label
        {
            Text = detail,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new GodotVec2(10, 0)
        };
        sub.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 3);
        sub.AddThemeColorOverride("font_color", _palette.TextMuted);
        left.AddChild(sub);

        var pill = new Label
        {
            Text = badge,
            VerticalAlignment = VerticalAlignment.Center
        };
        pill.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 2);
        pill.AddThemeColorOverride("font_color", badge is "SEÑAL" or "FRENO" or "CHOQUE" ? _palette.Danger : accent.Lightened(0.25f));
        row.AddChild(pill);

        _timetableBox.AddChild(card);
    }

    private Label MakeKpiCell(GridContainer grid, string label, string value)
    {
        var box = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var vb = new VBoxContainer();
        vb.AddThemeConstantOverride("separation", 0);
        box.AddChild(vb);

        var l = new Label { Text = label };
        l.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 3);
        l.AddThemeColorOverride("font_color", _palette.TextMuted);
        vb.AddChild(l);

        var v = new Label { Text = value };
        v.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize);
        vb.AddChild(v);

        grid.AddChild(box);
        return v;
    }

    private static Label MakeSectionTitle(string text)
    {
        var lbl = new Label { Text = text };
        lbl.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        return lbl;
    }

    private static void ClearChildren(Node parent)
    {
        foreach (var child in parent.GetChildren())
        {
            parent.RemoveChild(child);
            child.QueueFree();
        }
    }
}
