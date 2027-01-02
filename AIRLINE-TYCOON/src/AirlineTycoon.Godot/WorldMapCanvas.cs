using System;
using System.Collections.Generic;
using System.Linq;
using AirlineTycoon.Simulation;
using Godot;
using GodotVec2 = global::Godot.Vector2;

namespace AirlineTycoon.GodotUi;

public sealed partial class WorldMapCanvas : Control
{
    private AirlinePalette _palette = GameTheme.EjecutivoNocturno;
    private AirlineSnapshot? _snapshot;
    private string? _selectedOrigin;
    private string? _selectedDest;
    private int? _selectedRouteId;
    private RoutePreview? _routePreview;
    private string? _hoveredIcao;
    private string? _detailIcao;
    private GodotVec2 _mousePos;
    private double _toastTimer;

    private double _zoom = 1.0;
    private GodotVec2 _pan = GodotVec2.Zero;
    private bool _dragging;
    private bool _dragMoved;
    private GodotVec2 _dragStart;

    private bool _showDayNight = true;
    private bool _showRivals = true;
    private bool _showLabels = true;
    private bool _reducedMotion;
    private float _pulseTime;

    // Controles flotantes del mapa
    private PanelContainer _toolbarCard = null!;
    private Label _zoomBadge = null!;
    private PanelContainer _legendCard = null!;
    private HFlowContainer _legendFlow = null!;
    private PanelContainer _detailCard = null!;
    private Label _detailTitle = null!;
    private Label _detailSub = null!;
    private Label _detailSpecs = null!;
    private MetricBar _detailPaxBar = null!;
    private MetricBar _detailBizBar = null!;
    private MetricBar _detailCargoBar = null!;
    private Label _detailStatus = null!;
    private Button _detailHubBtn = null!;
    private PanelContainer _tooltipCard = null!;
    private Label _tooltipTitle = null!;
    private Label _tooltipBody = null!;
    private PanelContainer _previewCard = null!;
    private Label _previewTitle = null!;
    private Label _previewBody = null!;
    private Label _previewProfit = null!;
    private Label _previewWarn = null!;
    private Button _previewOpenBtn = null!;
    private PanelContainer _toastCard = null!;
    private Label _toastLbl = null!;

    public event Action<string>? AirportClicked;
    public event Action<string>? SetOriginRequested;
    public event Action<string>? SetDestRequested;
    public event Action<string>? OpenHubRequested;
    public event Action<string, string>? OpenRouteRequested;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        ClipContents = true;
        BuildOverlays();
        ApplyPalette(_palette);
    }

    private void BuildOverlays()
    {
        // Barra de herramientas flotante superior izquierda
        _toolbarCard = new PanelContainer();
        _toolbarCard.Position = new GodotVec2(10, 10);
        var tb = new HFlowContainer();
        tb.AddThemeConstantOverride("h_separation", 6);
        tb.AddThemeConstantOverride("v_separation", 4);
        _toolbarCard.AddChild(tb);

        var zOut = MakeMapButton(" − ", () => ZoomAround(Size * 0.5f, 1.0 / 1.25));
        _zoomBadge = new Label { Text = "100%", VerticalAlignment = VerticalAlignment.Center };
        _zoomBadge.AddThemeFontSizeOverride("font_size", 14);
        var zIn = MakeMapButton(" + ", () => ZoomAround(Size * 0.5f, 1.25));
        var zReset = MakeMapButton("Reset", ResetView);
        tb.AddChild(zOut);
        tb.AddChild(_zoomBadge);
        tb.AddChild(zIn);
        tb.AddChild(zReset);

        var dayNightCb = new CheckBox { Text = "Día/Noche", ButtonPressed = _showDayNight, FocusMode = FocusModeEnum.None };
        dayNightCb.Toggled += pressed => { _showDayNight = pressed; QueueRedraw(); };
        var rivalsCb = new CheckBox { Text = "Rivales", ButtonPressed = _showRivals, FocusMode = FocusModeEnum.None };
        rivalsCb.Toggled += pressed => { _showRivals = pressed; QueueRedraw(); };
        var labelsCb = new CheckBox { Text = "Etiquetas", ButtonPressed = _showLabels, FocusMode = FocusModeEnum.None };
        labelsCb.Toggled += pressed => { _showLabels = pressed; QueueRedraw(); };
        tb.AddChild(dayNightCb);
        tb.AddChild(rivalsCb);
        tb.AddChild(labelsCb);
        AddChild(_toolbarCard);

        // Leyenda compacta inferior izquierda
        _legendCard = new PanelContainer();
        _legendCard.SetAnchorsPreset(LayoutPreset.BottomLeft);
        _legendCard.GrowVertical = GrowDirection.Begin;
        _legendCard.OffsetLeft = 10;
        _legendCard.OffsetBottom = -10;
        _legendFlow = new HFlowContainer();
        _legendFlow.AddThemeConstantOverride("h_separation", 10);
        _legendFlow.AddThemeConstantOverride("v_separation", 2);
        _legendCard.AddChild(_legendFlow);
        AddChild(_legendCard);

        // Tarjeta flotante de detalle del aeropuerto (inferior derecha)
        _detailCard = new PanelContainer { Visible = false, CustomMinimumSize = new GodotVec2(270, 0) };
        _detailCard.SetAnchorsPreset(LayoutPreset.BottomRight);
        _detailCard.GrowHorizontal = GrowDirection.Begin;
        _detailCard.GrowVertical = GrowDirection.Begin;
        _detailCard.OffsetRight = -10;
        _detailCard.OffsetBottom = -10;

        var dBox = new VBoxContainer();
        dBox.AddThemeConstantOverride("separation", 4);
        _detailCard.AddChild(dBox);

        var dHead = new HBoxContainer();
        _detailTitle = new Label { SizeFlagsHorizontal = SizeFlags.ExpandFill, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _detailTitle.AddThemeFontSizeOverride("font_size", 16);
        var closeBtn = MakeMapButton("✕", () => { _detailIcao = null; _detailCard.Visible = false; QueueRedraw(); });
        dHead.AddChild(_detailTitle);
        dHead.AddChild(closeBtn);
        dBox.AddChild(dHead);

        _detailSub = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _detailSub.AddThemeFontSizeOverride("font_size", 13);
        dBox.AddChild(_detailSub);

        _detailSpecs = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _detailSpecs.AddThemeFontSizeOverride("font_size", 13);
        dBox.AddChild(_detailSpecs);

        _detailPaxBar = new MetricBar();
        _detailBizBar = new MetricBar();
        _detailCargoBar = new MetricBar();
        dBox.AddChild(_detailPaxBar);
        dBox.AddChild(_detailBizBar);
        dBox.AddChild(_detailCargoBar);

        _detailStatus = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _detailStatus.AddThemeFontSizeOverride("font_size", 12);
        dBox.AddChild(_detailStatus);

        var dBtns = new HFlowContainer();
        dBtns.AddThemeConstantOverride("h_separation", 6);
        dBtns.AddThemeConstantOverride("v_separation", 4);
        var setO = MakeMapButton("Origen", () => { if (_detailIcao != null) SetOriginRequested?.Invoke(_detailIcao); });
        var setD = MakeMapButton("Destino", () => { if (_detailIcao != null) SetDestRequested?.Invoke(_detailIcao); });
        _detailHubBtn = MakeMapButton("Abrir Hub", () => { if (_detailIcao != null) OpenHubRequested?.Invoke(_detailIcao); });
        dBtns.AddChild(setO);
        dBtns.AddChild(setD);
        dBtns.AddChild(_detailHubBtn);
        dBox.AddChild(dBtns);
        AddChild(_detailCard);

        // Tooltip al pasar el ratón
        _tooltipCard = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        var ttBox = new VBoxContainer();
        ttBox.AddThemeConstantOverride("separation", 2);
        _tooltipTitle = new Label();
        _tooltipTitle.AddThemeFontSizeOverride("font_size", 14);
        _tooltipBody = new Label();
        _tooltipBody.AddThemeFontSizeOverride("font_size", 12);
        ttBox.AddChild(_tooltipTitle);
        ttBox.AddChild(_tooltipBody);
        _tooltipCard.AddChild(ttBox);
        AddChild(_tooltipCard);

        // Tarjeta de vista previa de ruta (superior derecha)
        _previewCard = new PanelContainer { Visible = false, CustomMinimumSize = new GodotVec2(265, 0) };
        _previewCard.SetAnchorsPreset(LayoutPreset.TopRight);
        _previewCard.GrowHorizontal = GrowDirection.Begin;
        _previewCard.OffsetRight = -10;
        _previewCard.OffsetTop = 10;
        var pvBox = new VBoxContainer();
        pvBox.AddThemeConstantOverride("separation", 3);
        _previewTitle = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _previewTitle.AddThemeFontSizeOverride("font_size", 14);
        _previewBody = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _previewBody.AddThemeFontSizeOverride("font_size", 12);
        _previewProfit = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _previewProfit.AddThemeFontSizeOverride("font_size", 14);
        _previewWarn = new Label { Visible = false, AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new GodotVec2(10, 0) };
        _previewWarn.AddThemeFontSizeOverride("font_size", 12);
        _previewOpenBtn = MakeMapButton("+ Abrir Ruta", () =>
        {
            if (_routePreview != null && _routePreview.Valid)
                OpenRouteRequested?.Invoke(_routePreview.OriginIcao, _routePreview.DestIcao);
        });
        pvBox.AddChild(_previewTitle);
        pvBox.AddChild(_previewBody);
        pvBox.AddChild(_previewProfit);
        pvBox.AddChild(_previewWarn);
        pvBox.AddChild(_previewOpenBtn);
        _previewCard.AddChild(pvBox);
        AddChild(_previewCard);

        // Toast flotante de retroalimentación inmediata (superior centro)
        _toastCard = new PanelContainer { Visible = false, MouseFilter = MouseFilterEnum.Ignore };
        _toastCard.SetAnchorsPreset(LayoutPreset.CenterTop);
        _toastCard.GrowHorizontal = GrowDirection.Both;
        _toastCard.OffsetTop = 58;
        _toastLbl = new Label { HorizontalAlignment = HorizontalAlignment.Center };
        _toastLbl.AddThemeFontSizeOverride("font_size", 14);
        _toastCard.AddChild(_toastLbl);
        AddChild(_toastCard);
    }

    private static Button MakeMapButton(string text, Action onClick)
    {
        var b = new Button { Text = text, FocusMode = FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", 13);
        b.Pressed += onClick;
        return b;
    }

    public void ApplyPalette(AirlinePalette palette)
    {
        _palette = palette;
        if (_toolbarCard != null)
        {
            int bw = palette.Id == AirlinePaletteId.AltoContraste ? 2 : 1;
            Color cardBg = new(palette.Surface.R, palette.Surface.G, palette.Surface.B, 0.90f);
            _toolbarCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(cardBg, palette.Border, bw, 8, 8, 5));
            _legendCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(cardBg, palette.Border, bw, 8, 8, 4));
            _detailCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(new Color(palette.Surface.R, palette.Surface.G, palette.Surface.B, 0.95f), palette.Accent, Math.Max(1, bw), 8, 10, 8));
            _tooltipCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.TooltipBg, palette.Accent, 2, 6, 8, 6));
            _previewCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(new Color(palette.Surface.R, palette.Surface.G, palette.Surface.B, 0.94f), palette.Accent, Math.Max(1, bw), 8, 10, 8));
            _toastCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.TooltipBg, palette.Accent, 2, 8, 14, 7));
            _zoomBadge.AddThemeColorOverride("font_color", palette.Accent);
            RebuildLegend();
            RefreshDetailCard();
            RefreshPreviewCard();
        }
        QueueRedraw();
    }

    private void RebuildLegend()
    {
        foreach (Node ch in _legendFlow.GetChildren()) ch.QueueFree();
        AddLegendItem("Muy rentable", _palette.ProfitStrong);
        AddLegendItem("Rentable", _palette.Profit);
        AddLegendItem("Límite", _palette.Warn);
        AddLegendItem("Pérdidas", _palette.Loss);
        AddLegendItem("Hub propio", _palette.HubGold);
        AddLegendItem("Megahub", _palette.Accent);
    }

    private void AddLegendItem(string text, Color color)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        var swatch = new ColorRect { Color = color, CustomMinimumSize = new GodotVec2(11, 11), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        var lbl = new Label { Text = text };
        lbl.AddThemeFontSizeOverride("font_size", 12);
        lbl.AddThemeColorOverride("font_color", _palette.Text);
        row.AddChild(swatch);
        row.AddChild(lbl);
        _legendFlow.AddChild(row);
    }

    public void SetSelection(string? origin, string? dest, int? selectedRouteId = null)
    {
        _selectedOrigin = origin;
        _selectedDest = dest;
        _selectedRouteId = selectedRouteId;
        if (!string.IsNullOrEmpty(dest) && _detailIcao == null)
        {
            _detailIcao = dest;
        }
        RefreshDetailCard();
        RefreshPreviewCard();
        QueueRedraw();
    }

    public void SetRoutePreview(RoutePreview? preview)
    {
        _routePreview = preview;
        RefreshPreviewCard();
        QueueRedraw();
    }

    public void ShowToast(string message, bool accepted)
    {
        if (_toastCard == null) return;
        Color col = accepted ? _palette.Profit : _palette.Loss;
        _toastCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(_palette.TooltipBg, col, 2, 8, 14, 7));
        _toastLbl.Text = (accepted ? "✓ " : "⚠ ") + message;
        _toastLbl.AddThemeColorOverride("font_color", col);
        _toastCard.Visible = true;
        _toastCard.Modulate = Colors.White;
        _toastTimer = 4.5;
    }

    private void RefreshPreviewCard()
    {
        if (_previewCard == null) return;
        if (_routePreview == null || string.IsNullOrEmpty(_routePreview.OriginIcao) || string.IsNullOrEmpty(_routePreview.DestIcao))
        {
            _previewCard.Visible = false;
            return;
        }
        if (!_routePreview.Valid && _routePreview.OriginIcao == _routePreview.DestIcao)
        {
            _previewCard.Visible = false;
            return;
        }
        if (!_routePreview.Valid && _routePreview.InvalidReason != null && _routePreview.InvalidReason.Contains("ya está abierta"))
        {
            _previewCard.Visible = false;
            return;
        }

        var o = WorldCatalog.FindAirport(_routePreview.OriginIcao);
        var d = WorldCatalog.FindAirport(_routePreview.DestIcao);
        _previewCard.Visible = true;
        _previewTitle.Text = $"Vista previa: {o?.Iata ?? _routePreview.OriginIcao} → {d?.Iata ?? _routePreview.DestIcao}";
        _previewTitle.AddThemeColorOverride("font_color", _palette.Accent);

        if (!_routePreview.Valid)
        {
            _previewBody.Text = _routePreview.InvalidReason ?? "Ruta no válida.";
            _previewProfit.Visible = false;
            _previewWarn.Visible = false;
            _previewOpenBtn.Disabled = true;
            return;
        }

        _previewBody.Text =
            $"Distancia: {_routePreview.DistanceKm:0} km · Pista mín: {_routePreview.MinRunwayMeters:N0} m\n" +
            $"Demanda est.: {_routePreview.EstimatedDemandIndex:0.0}/2.5 · Tarifa ref.: ${_routePreview.SuggestedEconomyPriceUsd:0}\n" +
            $"Flota elegible: {_routePreview.EligibleFleetCount} ({_routePreview.FreeEligibleFleetCount} libre(s))";
        _previewBody.AddThemeColorOverride("font_color", _palette.Text);

        Color tierCol = TierColor(_routePreview.ProjectedTier);
        string semText = _routePreview.ProjectedTier switch
        {
            RouteVisualTier.MuyRentable => "● Muy rentable",
            RouteVisualTier.Rentable => "● Rentable",
            RouteVisualTier.Limite => "● Margen límite",
            RouteVisualTier.Perdidas => "● Proy. pérdidas",
            _ => "● Sin proyección"
        };
        _previewProfit.Visible = true;
        _previewProfit.Text = $"{semText}: {_routePreview.ProjectedDailyProfitUsd / 1000.0:+0;-0;0}K/día";
        _previewProfit.AddThemeColorOverride("font_color", tierCol);
        _previewCard.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(new Color(_palette.Surface.R, _palette.Surface.G, _palette.Surface.B, 0.94f), tierCol, 2, 8, 10, 8));

        if (!string.IsNullOrEmpty(_routePreview.FitWarning))
        {
            _previewWarn.Visible = true;
            _previewWarn.Text = $"⚠ {_routePreview.FitWarning}";
            _previewWarn.AddThemeColorOverride("font_color", _palette.Warn);
        }
        else
        {
            _previewWarn.Visible = false;
        }
        _previewOpenBtn.Disabled = false;
    }

    private Color TierColor(RouteVisualTier tier) => tier switch
    {
        RouteVisualTier.MuyRentable => _palette.ProfitStrong,
        RouteVisualTier.Rentable => _palette.Profit,
        RouteVisualTier.Limite => _palette.Warn,
        RouteVisualTier.Perdidas => _palette.Loss,
        _ => _palette.NeutralRoute
    };

    public void ShowAirportDetail(string icao)
    {
        _detailIcao = icao;
        RefreshDetailCard();
        QueueRedraw();
    }

    public void UpdateSnapshot(AirlineSnapshot snap)
    {
        _snapshot = snap;
        RefreshDetailCard();
        QueueRedraw();
    }

    public void ResetView()
    {
        _zoom = 1.0;
        _pan = GodotVec2.Zero;
        UpdateZoomBadge();
        QueueRedraw();
    }

    private void ZoomAround(GodotVec2 pivot, double factor)
    {
        double prevZoom = _zoom;
        double nextZoom = Math.Clamp(_zoom * factor, 0.9, 5.5);
        if (Math.Abs(nextZoom - prevZoom) < 0.0001) return;

        // Mantener el punto del mapa bajo el cursor fijo
        GodotVec2 center = Size * 0.5f;
        GodotVec2 rel = pivot - center - _pan;
        float ratio = (float)(nextZoom / prevZoom);
        _pan -= rel * (ratio - 1f);
        _zoom = nextZoom;
        ClampPan();
        UpdateZoomBadge();
        QueueRedraw();
    }

    private void ClampPan()
    {
        float maxX = Math.Max(120f, Size.X * (float)_zoom * 0.48f);
        float maxY = Math.Max(100f, Size.Y * (float)_zoom * 0.45f);
        _pan = new GodotVec2(Mathf.Clamp(_pan.X, -maxX, maxX), Mathf.Clamp(_pan.Y, -maxY, maxY));
    }

    private void UpdateZoomBadge()
    {
        if (_zoomBadge != null) _zoomBadge.Text = $"{Math.Round(_zoom * 100.0):0}%";
    }

    public void SetReducedMotion(bool enabled)
    {
        _reducedMotion = enabled;
        if (_reducedMotion) _pulseTime = 0f;
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (!_reducedMotion) _pulseTime += (float)delta;
        if (_toastTimer > 0)
        {
            _toastTimer -= delta;
            if (_toastTimer <= 0)
                _toastCard.Visible = false;
            else if (_toastTimer < 1.0)
                _toastCard.Modulate = new Color(1f, 1f, 1f, (float)_toastTimer);
        }
        if (_snapshot != null && !_snapshot.Paused)
            QueueRedraw();
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb)
        {
            if (mb.ButtonIndex == MouseButton.WheelUp && mb.Pressed)
            {
                ZoomAround(mb.Position, 1.18);
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.WheelDown && mb.Pressed)
            {
                ZoomAround(mb.Position, 1.0 / 1.18);
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && mb.Pressed)
            {
                if (mb.DoubleClick)
                {
                    ResetView();
                }
                else
                {
                    _dragging = true;
                    _dragMoved = false;
                    _dragStart = mb.Position;
                }
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
            {
                if (_dragging && !_dragMoved)
                {
                    TryPickAirport(mb.Position);
                }
                _dragging = false;
                AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Right)
            {
                _dragging = mb.Pressed;
                _dragMoved = true;
                AcceptEvent();
            }
        }
        else if (@event is InputEventMouseMotion mm)
        {
            _mousePos = mm.Position;
            if (_dragging)
            {
                if (mm.Position.DistanceTo(_dragStart) > 4f) _dragMoved = true;
                _pan += mm.Relative;
                ClampPan();
                QueueRedraw();
                AcceptEvent();
            }
            else
            {
                UpdateHover(mm.Position);
            }
        }
    }

    private void UpdateHover(GodotVec2 pos)
    {
        string? hit = FindAirportAt(pos, 18f);
        if (hit != _hoveredIcao)
        {
            _hoveredIcao = hit;
            QueueRedraw();
        }
        if (hit != null)
        {
            var apt = WorldCatalog.FindAirport(hit);
            if (apt != null)
            {
                _tooltipTitle.Text = $"{apt.Iata} / {apt.Icao} — {apt.City}";
                _tooltipTitle.AddThemeColorOverride("font_color", _palette.Accent);
                string tags = "";
                if (_snapshot != null && _snapshot.Hubs.Contains(apt.Icao)) tags += " ★ Hub propio";
                if (apt.IsMegaHub) tags += " ◆ Megahub";
                bool closed = _snapshot?.Events.Any(e => e.ClosedAirportIcao == apt.Icao) == true;
                if (closed) tags += " ⚠ CERRADO";
                var rivalHub = _snapshot?.Rivals.FirstOrDefault(r => r.HubIcao == apt.Icao);
                if (rivalHub != null) tags += $"\nHub rival: {rivalHub.Name}";
                _tooltipBody.Text =
                    $"{apt.Name} ({apt.Country}){tags}\n" +
                    $"Pista: {apt.RunwayMeters:N0} m · Slots: {apt.TotalSlots} · Tasa: ${apt.LandingFeeUsd:N0}\n" +
                    $"Demanda Pax: {apt.PaxDemandIndex:0.0} · Ejec: {apt.BusinessRatio * 100:0}% · Carga: {apt.CargoDemandIndex:0.0}";
                _tooltipBody.AddThemeColorOverride("font_color", _palette.Text);
                _tooltipCard.Visible = true;
                float tx = Math.Min(pos.X + 18f, Math.Max(10f, Size.X - 310f));
                float ty = Math.Min(pos.Y + 14f, Math.Max(10f, Size.Y - 125f));
                _tooltipCard.Position = new GodotVec2(tx, ty);
                return;
            }
        }
        _tooltipCard.Visible = false;
    }

    private string? FindAirportAt(GodotVec2 pos, float maxDist)
    {
        WorldAirport? best = null;
        float bestD = maxDist;
        foreach (var a in WorldCatalog.Airports)
        {
            float d = Project(a.LonDeg, a.LatDeg).DistanceTo(pos);
            if (d < bestD) { bestD = d; best = a; }
        }
        return best?.Icao;
    }

    private bool TryPickAirport(GodotVec2 pos)
    {
        string? hit = FindAirportAt(pos, 18f);
        if (hit != null)
        {
            _detailIcao = hit;
            RefreshDetailCard();
            AirportClicked?.Invoke(hit);
            QueueRedraw();
            return true;
        }
        return false;
    }

    private void RefreshDetailCard()
    {
        if (_detailCard == null) return;
        if (string.IsNullOrEmpty(_detailIcao))
        {
            _detailCard.Visible = false;
            return;
        }
        var apt = WorldCatalog.FindAirport(_detailIcao);
        if (apt == null)
        {
            _detailCard.Visible = false;
            return;
        }

        _detailCard.Visible = true;
        _detailTitle.Text = $"{apt.Iata} · {apt.City}";
        _detailTitle.AddThemeColorOverride("font_color", _palette.Accent);
        _detailSub.Text = $"{apt.Icao} — {apt.Name}, {apt.Country}";
        _detailSub.AddThemeColorOverride("font_color", _palette.TextMuted);
        _detailSpecs.Text = $"Pista {apt.RunwayMeters:N0} m · {apt.TotalSlots} slots · Tasa ${apt.LandingFeeUsd:N0}";
        _detailSpecs.AddThemeColorOverride("font_color", _palette.Text);

        _detailPaxBar.Configure("Demanda Pax", $"{apt.PaxDemandIndex:0.0} / 2.5", (float)(apt.PaxDemandIndex / 2.5), _palette.Accent, _palette);
        _detailBizBar.Configure("Clase Ejecutiva", $"{apt.BusinessRatio * 100:0}%", (float)(apt.BusinessRatio / 0.45), _palette.HubGold, _palette);
        _detailCargoBar.Configure("Demanda Carga", $"{apt.CargoDemandIndex:0.0} / 2.7", (float)(apt.CargoDemandIndex / 2.7), _palette.Warn, _palette);

        bool isHub = _snapshot?.Hubs.Contains(apt.Icao) == true;
        bool isClosed = _snapshot?.Events.Any(e => e.ClosedAirportIcao == apt.Icao) == true;
        int ownRoutes = _snapshot?.Routes.Count(r => r.OriginIcao == apt.Icao || r.DestIcao == apt.Icao) ?? 0;
        var rivalHub = _snapshot?.Rivals.FirstOrDefault(r => r.HubIcao == apt.Icao);

        string status = isHub ? $"★ Hub propio ({ownRoutes} rutas)" : $"Rutas propias: {ownRoutes}";
        if (rivalHub != null) status += $" · Hub rival: {rivalHub.Name}";
        if (isClosed) status += " · ⚠ CERRADO POR EVENTO";
        _detailStatus.Text = status;
        _detailStatus.AddThemeColorOverride("font_color", isClosed ? _palette.Loss : isHub ? _palette.HubGold : _palette.TextMuted);

        _detailHubBtn.Visible = !isHub;
        _detailHubBtn.Text = "Hub ($28M)";
    }

    private GodotVec2 Project(double lon, double lat)
    {
        var p = GeoMath.ProjectMiller(lon, lat);
        float w = Math.Max(120f, Size.X);
        float h = Math.Max(120f, Size.Y);
        // Preservar relación de aspecto aproximada del mapa Miller para evitar distorsión extrema
        float mapW = w;
        float mapH = h;
        float x = (p.X - 0.5f) * mapW * (float)_zoom + (w * 0.5f) + _pan.X;
        float y = (p.Y - 0.5f) * mapH * (float)_zoom + (h * 0.5f) + _pan.Y;
        return new GodotVec2(x, y);
    }

    public override void _Draw()
    {
        if (Size.X < 20f || Size.Y < 20f) return;
        Font? font = ThemeDB.FallbackFont;

        // 1. Degradado vertical de océano
        const int bands = 18;
        float bh = Size.Y / bands;
        for (int i = 0; i < bands; i++)
        {
            float t = i / (float)(bands - 1);
            Color c = _palette.OceanTop.Lerp(_palette.OceanBottom, t);
            DrawRect(new Rect2(0, i * bh, Size.X, bh + 1f), c, true);
        }

        // 2. Cuadrícula lat/lon con Ecuador y etiquetas discretas
        for (int lon = -150; lon <= 180; lon += 30)
        {
            var a = Project(lon, GeoMath.MaxLatDeg);
            var b = Project(lon, GeoMath.MinLatDeg);
            if (a.X < -40 || a.X > Size.X + 40) continue;
            bool isPrime = lon == 0;
            Color gc = isPrime ? new Color(_palette.GridLine.R, _palette.GridLine.G, _palette.GridLine.B, _palette.GridLine.A * 1.6f) : _palette.GridLine;
            DrawLine(a, b, gc, isPrime ? 1.4f : 1f);
            if (font != null && lon > -180 && lon < 180)
            {
                string lbl = lon == 0 ? "0°" : lon > 0 ? $"{lon}°E" : $"{-lon}°W";
                DrawString(font, new GodotVec2(a.X + 3f, Size.Y - 40f), lbl, HorizontalAlignment.Left, 48f, 10, new Color(_palette.TextMuted.R, _palette.TextMuted.G, _palette.TextMuted.B, 0.55f));
            }
        }
        foreach (int lat in new[] { -45, -23, 0, 23, 45, 60 })
        {
            var a = Project(-180, lat);
            var b = Project(180, lat);
            if (a.Y < -20 || a.Y > Size.Y + 20) continue;
            bool isEq = lat == 0;
            Color gc = isEq
                ? new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, _palette.IsLight ? 0.30f : 0.24f)
                : _palette.GridLine;
            DrawLine(new GodotVec2(Math.Max(0, a.X), a.Y), new GodotVec2(Math.Min(Size.X, b.X), b.Y), gc, isEq ? 1.5f : 1f);
            if (font != null && (isEq || _zoom >= 1.3))
            {
                string lbl = lat == 0 ? "Ecuador" : lat > 0 ? $"{lat}°N" : $"{-lat}°S";
                DrawString(font, new GodotVec2(10f, a.Y - 3f), lbl, HorizontalAlignment.Left, 70f, 10, new Color(_palette.TextMuted.R, _palette.TextMuted.G, _palette.TextMuted.B, 0.62f));
            }
        }

        // 3. Continentes procedurales (sombra costera + relleno + contorno nítido)
        Color shelfCol = new(_palette.Coastline.R, _palette.Coastline.G, _palette.Coastline.B, _palette.IsLight ? 0.22f : 0.14f);
        foreach (var cont in GeoMath.Continents)
        {
            var pts = new GodotVec2[cont.Points.Count];
            for (int i = 0; i < cont.Points.Count; i++)
                pts[i] = Project(cont.Points[i].LonDeg, cont.Points[i].LatDeg);

            var borderPts = new GodotVec2[pts.Length + 1];
            Array.Copy(pts, borderPts, pts.Length);
            borderPts[^1] = pts[0];

            DrawPolyline(borderPts, shelfCol, 4.5f);
            DrawColoredPolygon(pts, _palette.Land);
            DrawPolyline(borderPts, _palette.Coastline, _palette.Id == AirlinePaletteId.AltoContraste ? 1.8f : 1.25f);
        }

        // 4. Terminador día/noche opcional
        if (_showDayNight && _snapshot != null)
        {
            DrawDayNightTerminator(_snapshot.ElapsedDays);
        }

        if (_snapshot == null) return;

        // 5. Rutas de rivales (tenues por aerolínea)
        if (_showRivals)
        {
            for (int ri = 0; ri < _snapshot.Rivals.Count; ri++)
            {
                var rival = _snapshot.Rivals[ri];
                Color rCol = _palette.RivalColors[ri % _palette.RivalColors.Length];
                foreach (var pair in rival.RoutePairs)
                {
                    var parts = pair.Split('-');
                    if (parts.Length != 2) continue;
                    var o = WorldCatalog.FindAirport(parts[0]);
                    var d = WorldCatalog.FindAirport(parts[1]);
                    if (o == null || d == null) continue;
                    var segs = GeoMath.SampleGreatCircle(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 22);
                    foreach (var seg in segs)
                    {
                        var sp = seg.Select(gp => Project(gp.LonDeg, gp.LatDeg)).ToArray();
                        DrawPolyline(sp, rCol, 1.35f);
                    }
                }
            }
        }

        // 6. Rutas propias (geodésicas curvos + flechas + resaltado)
        Color casingCol = _palette.IsLight
            ? new Color(1f, 1f, 1f, 0.72f)
            : new Color(0f, 0f, 0f, 0.65f);
        float pulse = _reducedMotion ? 0.5f : 0.5f + 0.5f * Mathf.Sin(_pulseTime * 4.0f);

        foreach (var r in _snapshot.Routes)
        {
            var o = WorldCatalog.FindAirport(r.OriginIcao);
            var d = WorldCatalog.FindAirport(r.DestIcao);
            if (o == null || d == null) continue;

            var assigned = _snapshot.Fleet.Where(f => f.AssignedRouteId == r.Id).ToList();
            var tier = GeoMath.ClassifyRouteTier(r, assigned.Count);
            bool isSelected = (_selectedRouteId.HasValue && _selectedRouteId.Value == r.Id) ||
                              ((_selectedOrigin == r.OriginIcao && _selectedDest == r.DestIcao) ||
                               (_selectedOrigin == r.DestIcao && _selectedDest == r.OriginIcao));

            Color lineCol = tier switch
            {
                RouteVisualTier.MuyRentable => _palette.ProfitStrong,
                RouteVisualTier.Rentable => _palette.Profit,
                RouteVisualTier.Limite => _palette.Warn,
                RouteVisualTier.Perdidas => _palette.Loss,
                _ => _palette.NeutralRoute
            };
            float width = GeoMath.RouteLineWidth(r.LastLoadFactor, isSelected);
            var segs = GeoMath.SampleGreatCircle(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 30);

            foreach (var seg in segs)
            {
                var pts = seg.Select(gp => Project(gp.LonDeg, gp.LatDeg)).ToArray();
                if (isSelected)
                {
                    DrawPolyline(pts, new Color(_palette.Accent.R, _palette.Accent.G, _palette.Accent.B, 0.28f + 0.22f * pulse), width + 6f);
                }
                DrawPolyline(pts, casingCol, width + 2.0f);
                DrawPolyline(pts, lineCol, width);

                // Flecha de dirección en el punto medio del tramo
                if (pts.Length >= 6)
                {
                    int mid = pts.Length / 2;
                    DrawDirectionChevron(pts[mid - 1], pts[mid], lineCol, isSelected ? 7.5f : 5.5f);
                }
            }

            // Etiqueta en el punto medio para la ruta seleccionada o marcador '$' rojo para rutas con pérdidas
            if (isSelected && font != null)
            {
                var (midGeo, _) = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 0.5);
                GodotVec2 mp = Project(midGeo.LonDeg, midGeo.LatDeg);
                string txt = $"{o.Iata}–{d.Iata} · {r.DistanceKm:0}km · {r.DailyProfitUsd / 1000.0:+0;-0;0}K/d";
                DrawLabelPill(font, mp + new GodotVec2(0, -14f), txt, _palette.Accent, 12, center: true);
            }
            if (r.DailyProfitUsd < 0 && font != null)
            {
                var (midGeo, _) = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 0.5);
                GodotVec2 mp = Project(midGeo.LonDeg, midGeo.LatDeg);
                GodotVec2 badgePos = mp + new GodotVec2(0f, isSelected ? 14f : 0f);
                DrawAlertBadge(font, badgePos, "$", _palette.Loss, casingCol, 9.5f);
            }

            // Aviones animados con estela y silueta rotada según rumbo
            foreach (var ac in assigned)
            {
                double t = ac.Outbound ? ac.FlightProgress : 1.0 - ac.FlightProgress;
                double tTrail = Math.Clamp(ac.Outbound ? t - 0.08 : t + 0.08, 0.0, 1.0);
                var (curGeo, nextGeo) = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, t);
                var (trailGeo, _) = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, tTrail);

                GodotVec2 curPt = Project(curGeo.LonDeg, curGeo.LatDeg);
                GodotVec2 nxtPt = Project(nextGeo.LonDeg, nextGeo.LatDeg);
                GodotVec2 trailPt = Project(trailGeo.LonDeg, trailGeo.LatDeg);
                if (!ac.Outbound)
                {
                    var back = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, Math.Clamp(t - 0.02, 0.0, 1.0));
                    nxtPt = Project(back.Point.LonDeg, back.Point.LatDeg);
                }

                // Evitar dibujar estela cruzando toda la pantalla en salto ±180°
                if (curPt.DistanceTo(trailPt) < Size.X * 0.35f)
                {
                    DrawLine(trailPt, curPt, new Color(_palette.Text.R, _palette.Text.G, _palette.Text.B, 0.45f), 2.2f);
                }

                if (curPt.DistanceTo(nxtPt) < Size.X * 0.35f)
                {
                    float ang = (nxtPt - curPt).Angle();
                    var spec = WorldCatalog.FindModel(ac.ModelCode);
                    Color planeCol = spec?.Category == AircraftCategory.Carguero ? _palette.Warn : _palette.Text;
                    float scale = spec?.Category == AircraftCategory.DoblePasillo ? 1.18f : spec?.Category == AircraftCategory.Regional ? 0.85f : 1.0f;
                    DrawMapAircraft(curPt, ang, planeCol, casingCol, scale);

                    // Indicador ámbar de mantenimiento junto al avión cuando condición < 65%
                    if (ac.ConditionPercent < 65.0)
                    {
                        GodotVec2 warnPos = curPt + new GodotVec2(11f, -9f);
                        DrawCircle(warnPos, 5.2f, casingCol);
                        DrawCircle(warnPos, 3.8f, _palette.Warn);
                        if (font != null)
                        {
                            DrawString(font, warnPos + new GodotVec2(-2.2f, 3.0f), "!", HorizontalAlignment.Left, -1, 9, GameTheme.ContrastTextOn(_palette.Warn, _palette));
                        }
                    }
                }
            }
        }

        // Previsualización de par origen–destino seleccionado si aún no tiene ruta abierta
        if (!string.IsNullOrEmpty(_selectedOrigin) && !string.IsNullOrEmpty(_selectedDest) && _selectedOrigin != _selectedDest)
        {
            bool exists = _snapshot.Routes.Any(r =>
                (r.OriginIcao == _selectedOrigin && r.DestIcao == _selectedDest) ||
                (r.OriginIcao == _selectedDest && r.DestIcao == _selectedOrigin));
            if (!exists)
            {
                var o = WorldCatalog.FindAirport(_selectedOrigin);
                var d = WorldCatalog.FindAirport(_selectedDest);
                if (o != null && d != null)
                {
                    var segs = GeoMath.SampleGreatCircle(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 28);
                    Color prevCol = _routePreview != null && _routePreview.Valid
                        ? TierColor(_routePreview.ProjectedTier)
                        : _palette.Accent;
                    foreach (var seg in segs)
                    {
                        for (int i = 0; i < seg.Count - 1; i += 2)
                        {
                            DrawLine(Project(seg[i].LonDeg, seg[i].LatDeg), Project(seg[i + 1].LonDeg, seg[i + 1].LatDeg), casingCol, 4.4f);
                            DrawLine(Project(seg[i].LonDeg, seg[i].LatDeg), Project(seg[i + 1].LonDeg, seg[i + 1].LatDeg), prevCol, 2.4f);
                        }
                    }
                    if (font != null && _routePreview != null && _routePreview.Valid)
                    {
                        var (midGeo, _) = GeoMath.SampleGreatCircleAt(o.LonDeg, o.LatDeg, d.LonDeg, d.LatDeg, 0.5);
                        GodotVec2 mp = Project(midGeo.LonDeg, midGeo.LatDeg);
                        string pTxt = $"{o.Iata}→{d.Iata} · {_routePreview.DistanceKm:0}km · Proy. {_routePreview.ProjectedDailyProfitUsd / 1000.0:+0;-0;0}K/d";
                        DrawLabelPill(font, mp + new GodotVec2(0, -14f), pTxt, prevCol, 12, center: true);
                    }
                }
            }
        }

        // 7. Aeropuertos (ordenados para dibujar hubs y seleccionados encima)
        var orderedAirports = WorldCatalog.Airports
            .Select(a => new
            {
                Airport = a,
                IsHub = _snapshot.Hubs.Contains(a.Icao),
                IsOrigin = a.Icao == _selectedOrigin,
                IsDest = a.Icao == _selectedDest,
                IsHover = a.Icao == _hoveredIcao,
                IsClosed = _snapshot.Events.Any(e => e.ClosedAirportIcao == a.Icao)
            })
            .OrderBy(x => x.IsHub ? 4 : (x.IsOrigin || x.IsDest || x.IsHover) ? 3 : x.Airport.IsMegaHub ? 2 : 1)
            .ToList();

        foreach (var item in orderedAirports)
        {
            var a = item.Airport;
            GodotVec2 pt = Project(a.LonDeg, a.LatDeg);
            if (pt.X < -24 || pt.X > Size.X + 24 || pt.Y < -24 || pt.Y > Size.Y + 24) continue;

            float r = item.IsHub ? 7.2f : a.IsMegaHub ? 5.2f : 3.8f;
            if (item.IsHover) r += 1.6f;

            if (item.IsClosed)
            {
                DrawArc(pt, r + 5f, 0f, Mathf.Tau, 20, _palette.Loss, 2.4f);
                DrawLine(pt + new GodotVec2(-6, -6), pt + new GodotVec2(6, 6), _palette.Loss, 2.4f);
                DrawLine(pt + new GodotVec2(-6, 6), pt + new GodotVec2(6, -6), _palette.Loss, 2.4f);
                if (font != null)
                {
                    DrawAlertBadge(font, pt + new GodotVec2(0f, -(r + 14f)), "!", _palette.Loss, casingCol, 9.5f);
                }
            }

            if (item.IsHub)
            {
                DrawArc(pt, r + 5.0f + pulse * 1.5f, 0f, Mathf.Tau, 24, _palette.HubGold, 2.2f);
                DrawArc(pt, r + 2.5f, 0f, Mathf.Tau, 24, casingCol, 2.0f);
                DrawCircle(pt, r, _palette.HubGold);
                DrawCircle(pt, r * 0.42f, casingCol);
            }
            else if (a.IsMegaHub)
            {
                DrawCircle(pt, r + 1.5f, casingCol);
                DrawCircle(pt, r, _palette.Accent);
            }
            else
            {
                DrawCircle(pt, r + 1.3f, casingCol);
                DrawCircle(pt, r, _palette.TextMuted);
            }

            if (item.IsOrigin || item.IsDest)
            {
                Color selCol = item.IsOrigin ? _palette.Accent : _palette.HubGold;
                DrawArc(pt, r + 7.5f, 0f, Mathf.Tau, 24, selCol, 2.5f);
            }
            else if (item.IsHover)
            {
                DrawArc(pt, r + 6.0f, 0f, Mathf.Tau, 20, _palette.Text, 1.8f);
            }
        }

        // 8. Etiquetas sin solapamiento (por prioridad y escaladas con zoom)
        if (_showLabels && font != null)
        {
            int lblFont = Mathf.Clamp(Mathf.RoundToInt(11f + (float)((_zoom - 1.0) * 1.8)), 11, 16);
            var candidates = orderedAirports
                .AsEnumerable()
                .Reverse()
                .Where(x => x.IsHub || x.IsOrigin || x.IsDest || x.IsHover || x.Airport.IsMegaHub || _zoom >= 1.35)
                .Select(x =>
                {
                    GodotVec2 pt = Project(x.Airport.LonDeg, x.Airport.LatDeg);
                    string txt = (_zoom >= 2.0 || x.IsHub || x.IsHover) ? $"{x.Airport.Iata} {x.Airport.City}" : x.Airport.Iata;
                    GodotVec2 sz = font.GetStringSize(txt, HorizontalAlignment.Left, -1, lblFont);
                    GodotVec2 pos = pt + new GodotVec2(10f, -lblFont * 0.45f);
                    var box = new LabelBox(pos.X - 3f, pos.Y - 2f, sz.X + 8f, sz.Y + 4f);
                    return (Item: x, Pos: pos, Text: txt, Box: box);
                })
                .Where(c => c.Box.X > -20 && c.Box.X < Size.X && c.Box.Y > 40 && c.Box.Y < Size.Y - 36)
                .ToList();

            var accepted = GeoMath.ResolveNonOverlappingLabels(candidates.Select(c => c.Box).ToList(), padding: 2f);
            foreach (int idx in accepted)
            {
                var c = candidates[idx];
                Color col = c.Item.IsHub ? _palette.HubGold : c.Item.IsOrigin ? _palette.Accent : c.Item.IsDest ? _palette.Warn : c.Item.IsClosed ? _palette.Loss : _palette.Text;
                DrawLabelPill(font, c.Pos + new GodotVec2(0, lblFont * 0.85f), c.Text, col, lblFont, center: false);
            }
        }
    }

    private void DrawDayNightTerminator(double elapsedDays)
    {
        double subLon = GeoMath.SolarSubpointLonDeg(elapsedDays);
        double decl = GeoMath.SolarDeclinationDeg(elapsedDays);

        const int cols = 72;
        const int rows = 28;
        float dLon = 360f / cols;
        float dLat = (float)(GeoMath.MaxLatDeg - GeoMath.MinLatDeg) / rows;

        for (int ix = 0; ix < cols; ix++)
        {
            double lon0 = -180.0 + (ix * dLon);
            double lonMid = lon0 + (dLon * 0.5);
            for (int iy = 0; iy < rows; iy++)
            {
                double lat0 = GeoMath.MaxLatDeg - (iy * dLat);
                double latMid = lat0 - (dLat * 0.5);
                double elev = GeoMath.SolarElevationSin(lonMid, latMid, subLon, decl);
                if (elev >= 0.08) continue;

                float nightAmt = (float)Math.Clamp((0.08 - elev) / 0.28, 0.0, 1.0);
                var p0 = Project(lon0, lat0);
                var p1 = Project(lon0 + dLon, lat0 - dLat);
                if (p1.X < 0 || p0.X > Size.X || p1.Y < 0 || p0.Y > Size.Y) continue;
                Color tint = new(_palette.NightTint.R, _palette.NightTint.G, _palette.NightTint.B, _palette.NightTint.A * nightAmt);
                DrawRect(new Rect2(p0.X, p0.Y, (p1.X - p0.X) + 0.8f, (p1.Y - p0.Y) + 0.8f), tint, true);
            }
        }
    }

    private void DrawDirectionChevron(GodotVec2 from, GodotVec2 to, Color col, float size)
    {
        GodotVec2 dir = (to - from).Normalized();
        if (dir.LengthSquared() < 0.01f) return;
        GodotVec2 perp = new(-dir.Y, dir.X);
        GodotVec2 tip = to + dir * (size * 0.4f);
        DrawColoredPolygon(new[]
        {
            tip,
            tip - dir * size + perp * (size * 0.62f),
            tip - dir * size - perp * (size * 0.62f)
        }, col);
    }

    private void DrawMapAircraft(GodotVec2 pos, float angle, Color fill, Color outline, float scale)
    {
        var shape = new[]
        {
            new GodotVec2(9.5f, 0f),
            new GodotVec2(2.0f, -2.2f),
            new GodotVec2(-2.2f, -8.5f),
            new GodotVec2(-4.4f, -8.5f),
            new GodotVec2(-1.8f, -2.0f),
            new GodotVec2(-7.2f, -1.7f),
            new GodotVec2(-9.0f, -4.5f),
            new GodotVec2(-10.2f, -4.5f),
            new GodotVec2(-8.6f, 0f),
            new GodotVec2(-10.2f, 4.5f),
            new GodotVec2(-9.0f, 4.5f),
            new GodotVec2(-7.2f, 1.7f),
            new GodotVec2(-1.8f, 2.0f),
            new GodotVec2(-4.4f, 8.5f),
            new GodotVec2(-2.2f, 8.5f),
            new GodotVec2(2.0f, 2.2f)
        };
        var world = new GodotVec2[shape.Length];
        for (int i = 0; i < shape.Length; i++)
            world[i] = pos + (shape[i] * scale).Rotated(angle);

        var outlinePts = new GodotVec2[shape.Length + 1];
        Array.Copy(world, outlinePts, world.Length);
        outlinePts[^1] = world[0];
        DrawColoredPolygon(world, fill);
        DrawPolyline(outlinePts, outline, 1.3f);
    }

    private void DrawAlertBadge(Font font, GodotVec2 center, string glyph, Color fill, Color outline, float radius)
    {
        DrawCircle(center, radius + 1.5f, outline);
        DrawCircle(center, radius, fill);
        Color fg = GameTheme.ContrastTextOn(fill, _palette);
        GodotVec2 sz = font.GetStringSize(glyph, HorizontalAlignment.Left, -1, 11);
        DrawString(font, new GodotVec2(center.X - sz.X * 0.5f, center.Y + sz.Y * 0.30f), glyph, HorizontalAlignment.Left, -1, 11, fg);
    }

    private void DrawLabelPill(Font font, GodotVec2 baselinePos, string text, Color textColor, int fontSize, bool center)
    {
        GodotVec2 sz = font.GetStringSize(text, HorizontalAlignment.Left, -1, fontSize);
        float x = center ? baselinePos.X - (sz.X * 0.5f) : baselinePos.X;
        Rect2 rect = new(x - 4f, baselinePos.Y - sz.Y + 1f, sz.X + 8f, sz.Y + 3f);
        DrawRect(rect, _palette.TooltipBg, true);
        DrawRect(rect, new Color(_palette.Border.R, _palette.Border.G, _palette.Border.B, 0.55f), false, 1f);
        DrawString(font, new GodotVec2(x, baselinePos.Y), text, HorizontalAlignment.Left, -1, fontSize, textColor);
    }
}
