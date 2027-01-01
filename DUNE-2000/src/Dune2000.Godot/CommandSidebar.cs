using System;
using System.Collections.Generic;
using System.Linq;
using Dune2000.Simulation;
using Godot;
using GodotVec2 = Godot.Vector2;
using SimVec2 = Dune2000.Simulation.SimVec2;

namespace Dune2000.GodotUi;

public sealed partial class MinimapControl : Control
{
    public DuneSession? Session { get; set; }
    public BattlefieldCanvas? Canvas { get; set; }
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];

    private Image? _image;
    private ImageTexture? _texture;
    private double _refreshTimer;
    private int _lastW;
    private int _lastH;
    private readonly Random _noiseRng = new(2000);

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(10, 175);
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
    }

    public override void _Process(double delta)
    {
        _refreshTimer -= delta;
        if (_refreshTimer <= 0.0)
        {
            _refreshTimer = 0.20;
            RebuildTexture();
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (Session == null || Canvas == null) return;
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            JumpCamera(mb.Position);
            AcceptEvent();
        }
        else if (@event is InputEventMouseMotion mm && (mm.ButtonMask & MouseButtonMask.Left) != 0)
        {
            JumpCamera(mm.Position);
            AcceptEvent();
        }
    }

    private void JumpCamera(GodotVec2 localPos)
    {
        if (Session == null || Canvas == null || Size.X <= 1 || Size.Y <= 1) return;
        var rect = GetFittedMapRect();
        if (!rect.HasPoint(localPos)) return;
        float u = Math.Clamp((localPos.X - rect.Position.X) / Math.Max(1f, rect.Size.X), 0f, 1f);
        float v = Math.Clamp((localPos.Y - rect.Position.Y) / Math.Max(1f, rect.Size.Y), 0f, 1f);
        Canvas.CenterOnWorld(new SimVec2(u * Session.Width, v * Session.Height));
    }

    private Rect2 GetFittedMapRect()
    {
        if (Session == null) return new Rect2(GodotVec2.Zero, Size);
        float mapAspect = Session.Width / (float)Math.Max(1, Session.Height);
        float boxAspect = Size.X / Math.Max(1f, Size.Y);
        float w = Size.X;
        float h = Size.Y;
        if (boxAspect > mapAspect)
        {
            w = h * mapAspect;
        }
        else
        {
            h = w / mapAspect;
        }
        return new Rect2((Size.X - w) * 0.5f, (Size.Y - h) * 0.5f, w, h);
    }

    private void RebuildTexture()
    {
        if (Session == null) return;
        if (_image == null || _lastW != Session.Width || _lastH != Session.Height)
        {
            _lastW = Session.Width;
            _lastH = Session.Height;
            _image = Image.CreateEmpty(_lastW, _lastH, false, Image.Format.Rgba8);
            _texture = ImageTexture.CreateFromImage(_image);
        }

        bool radarOnline = Session.PlayerFaction.RadarOnline;
        if (!radarOnline)
        {
            for (int y = 0; y < _lastH; y++)
            {
                for (int x = 0; x < _lastW; x++)
                {
                    float g = 0.08f + ((float)_noiseRng.NextDouble() * 0.24f);
                    _image.SetPixel(x, y, new Color(g, g * 0.85f, g * 0.6f, 1f));
                }
            }
            _texture!.Update(_image);
            return;
        }

        for (int y = 0; y < _lastH; y++)
        {
            for (int x = 0; x < _lastW; x++)
            {
                var cell = Session.Tiles[x, y];
                if (cell.Fog == FogState.Unexplored)
                {
                    _image.SetPixel(x, y, Palette.FogUnexplored);
                    continue;
                }

                Color col = cell.Terrain switch
                {
                    TerrainType.Sand => Palette.SandLight,
                    TerrainType.Dunes => Palette.DuneShade,
                    TerrainType.Rock => Palette.RockBase,
                    TerrainType.Concrete => Palette.ConcreteBase,
                    TerrainType.Cliff => Palette.CliffBase,
                    TerrainType.SpiceLight => Palette.SpiceLight,
                    TerrainType.SpiceRich => Palette.SpiceRich,
                    _ => Palette.SandDark
                };

                if (cell.Fog == FogState.Explored)
                {
                    col = col.Darkened(0.45f);
                }
                _image.SetPixel(x, y, col);
            }
        }

        foreach (var b in Session.Buildings)
        {
            if (!b.IsAlive) continue;
            if (b.Team != TeamId.Player && Session.GetTile(b.TileX, b.TileY).Fog == FogState.Unexplored) continue;
            var c = GameTheme.GetHouseColor(b.House);
            for (int dy = 0; dy < b.Height; dy++)
            {
                for (int dx = 0; dx < b.Width; dx++)
                {
                    if (Session.InBounds(b.TileX + dx, b.TileY + dy))
                        _image.SetPixel(b.TileX + dx, b.TileY + dy, c);
                }
            }
        }

        foreach (var u in Session.Units)
        {
            if (!u.IsAlive || u.IsCarried) continue;
            if (!Session.IsUnitVisibleToTeam(u, TeamId.Player)) continue;
            int ux = Math.Clamp((int)u.Position.X, 0, _lastW - 1);
            int uy = Math.Clamp((int)u.Position.Y, 0, _lastH - 1);
            _image.SetPixel(ux, uy, u.Type == UnitType.Harvester ? Colors.Yellow : GameTheme.GetHouseAccent(u.House));
        }

        _texture!.Update(_image);
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(GodotVec2.Zero, Size), Palette.BgWindow);
        DrawRect(new Rect2(GodotVec2.Zero, Size), Palette.Border, false, 2.0f);
        if (Session == null || _texture == null) return;

        var rect = GetFittedMapRect();
        DrawTextureRect(_texture, rect, false);

        if (!Session.PlayerFaction.RadarOnline)
        {
            var center = Size * 0.5f;
            float r = Math.Min(Size.X, Size.Y) * 0.22f;
            DrawArc(center, r, 0, Mathf.Tau, 20, Palette.Danger, 2.2f);
            DrawLine(center + new GodotVec2(-r * 0.7f, -r * 0.7f), center + new GodotVec2(r * 0.7f, r * 0.7f), Palette.Danger, 2.6f);
            return;
        }

        foreach (var w in Session.Worms.Where(w => w.State is WormState.Alerted or WormState.Surfacing or WormState.Engulfing))
        {
            var wp = rect.Position + new GodotVec2((float)(w.Position.X / Session.Width) * rect.Size.X,
                                                   (float)(w.Position.Y / Session.Height) * rect.Size.Y);
            DrawArc(wp, 6f, 0, Mathf.Tau, 16, Palette.Warning, 2.0f);
        }

        if (Canvas != null)
        {
            var view = Canvas.GetVisibleWorldRect();
            var vr = new Rect2(
                rect.Position.X + ((view.Position.X / Session.Width) * rect.Size.X),
                rect.Position.Y + ((view.Position.Y / Session.Height) * rect.Size.Y),
                (view.Size.X / Session.Width) * rect.Size.X,
                (view.Size.Y / Session.Height) * rect.Size.Y);
            DrawRect(vr, Colors.White, false, 1.8f);
        }
    }
}

/// <summary>
/// Tarjeta gráfica estilo Westwood (solo imagen + coste/cola) con barrido de radar radial
/// para el progreso de construcción, entrenamiento o recarga de superarma.
/// </summary>
public sealed partial class ProductionTileCard : Control
{
    public Texture2D? IconTexture { get; set; }
    public string BadgeBottomRight { get; set; } = "";
    public int QueueCount { get; set; }
    public bool ShowCountEvenIfOne { get; set; }
    public float Progress { get; set; }
    public bool IsInProgress { get; set; }
    public bool IsReady { get; set; }
    public bool Disabled { get; set; }
    public string SymbolOverlay { get; set; } = "";
    public Color AccentColor { get; set; } = new Color("#F59E0B");
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public Action? OnLeftClick { get; set; }
    public Action? OnRightClick { get; set; }

    private bool _hovered;
    private double _pulseTime;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(82, 74);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => { _hovered = true; QueueRedraw(); };
        MouseExited += () => { _hovered = false; QueueRedraw(); };
    }

    public override void _Process(double delta)
    {
        if (IsInProgress || IsReady)
        {
            _pulseTime += delta;
            QueueRedraw();
        }
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is not InputEventMouseButton mb || !mb.Pressed) return;
        if (mb.ButtonIndex == MouseButton.Left && !Disabled)
        {
            OnLeftClick?.Invoke();
            AcceptEvent();
        }
        else if (mb.ButtonIndex == MouseButton.Right && OnRightClick != null)
        {
            OnRightClick.Invoke();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        var rect = new Rect2(GodotVec2.Zero, Size);
        if (rect.Size.X < 4 || rect.Size.Y < 4) return;

        // Fondo biselado oscuro de alto contraste
        var bg = Disabled ? Palette.BgWindow.Darkened(0.25f) : Palette.BgCard;
        DrawRect(rect, bg);
        DrawLine(rect.Position, new GodotVec2(rect.End.X, rect.Position.Y), bg.Lightened(0.22f), 1.5f);
        DrawLine(rect.Position, new GodotVec2(rect.Position.X, rect.End.Y), bg.Lightened(0.18f), 1.5f);

        // Arte gráfico principal centrado manteniendo proporción
        if (IconTexture != null)
        {
            var padRect = rect.Grow(-5f);
            float tw = Math.Max(1f, IconTexture.GetWidth());
            float th = Math.Max(1f, IconTexture.GetHeight());
            float scale = Math.Min(padRect.Size.X / tw, padRect.Size.Y / th);
            var drawSize = new GodotVec2(tw * scale, th * scale);
            var drawPos = padRect.Position + ((padRect.Size - drawSize) * 0.5f);
            var tint = Disabled ? new Color(0.55f, 0.55f, 0.55f, 0.65f) : Colors.White;
            DrawTextureRect(IconTexture, new Rect2(drawPos, drawSize), false, tint);
        }

        // Emblema vectorial opcional (confirmar/vaciar carrito CHOAM)
        if (!string.IsNullOrEmpty(SymbolOverlay))
        {
            var c = rect.GetCenter();
            if (SymbolOverlay == "send")
            {
                DrawColoredPolygon(new[]
                {
                    c + new GodotVec2(-11, -2),
                    c + new GodotVec2(3, -12),
                    c + new GodotVec2(14, -2),
                    c + new GodotVec2(7, -2),
                    c + new GodotVec2(7, 12),
                    c + new GodotVec2(-5, 12),
                    c + new GodotVec2(-5, -2)
                }, Palette.Success);
            }
            else if (SymbolOverlay == "clear")
            {
                DrawLine(c + new GodotVec2(-10, -10), c + new GodotVec2(10, 10), Palette.Danger, 3.6f);
                DrawLine(c + new GodotVec2(10, -10), c + new GodotVec2(-10, 10), Palette.Danger, 3.6f);
            }
        }

        // Barrido de RADAR RADIAL para construcción / entrenamiento / recarga
        if (IsInProgress)
        {
            DrawRadarSweepOverlay(rect, Math.Clamp(Progress, 0f, 1f));
        }

        // Indicador visual de obra/superarma LISTA (borde y diamante pulsante sin texto largo)
        float readyPulse = 0.55f + (0.45f * MathF.Abs(MathF.Sin((float)_pulseTime * 5.2f)));
        if (IsReady)
        {
            var readyCol = Palette.Success.Lerp(Palette.Warning, readyPulse);
            DrawRect(rect.Grow(-1.5f), readyCol, false, 3.2f);
            var d = rect.Position + new GodotVec2(11, 11);
            DrawColoredPolygon(new[]
            {
                d + new GodotVec2(0, -7),
                d + new GodotVec2(7, 0),
                d + new GodotVec2(0, 7),
                d + new GodotVec2(-7, 0)
            }, readyCol);
        }
        else
        {
            var border = _hovered && !Disabled ? Palette.Accent : Palette.Border;
            DrawRect(rect.Grow(-0.8f), border, false, _hovered && !Disabled ? 2.4f : 1.5f);
        }

        // Badge pequeño de coste en esquina inferior derecha
        if (!string.IsNullOrEmpty(BadgeBottomRight))
        {
            var font = ThemeDB.FallbackFont;
            const int fSize = 11;
            var ts = font.GetStringSize(BadgeBottomRight, HorizontalAlignment.Left, -1, fSize);
            var br = new Rect2(rect.End.X - ts.X - 8, rect.End.Y - 16, ts.X + 6, 14);
            DrawRect(br, new Color(0f, 0f, 0f, 0.78f));
            DrawString(font, new GodotVec2(br.Position.X + 3, br.End.Y - 3), BadgeBottomRight, HorizontalAlignment.Left, -1, fSize, Palette.Warning);
        }

        // Badge contador de cola en esquina superior derecha
        if (QueueCount > 1 || (ShowCountEvenIfOne && QueueCount == 1))
        {
            string qText = QueueCount.ToString();
            var font = ThemeDB.FallbackFont;
            const int fSize = 12;
            var ts = font.GetStringSize(qText, HorizontalAlignment.Left, -1, fSize);
            var qr = new Rect2(rect.End.X - ts.X - 10, rect.Position.Y + 3, ts.X + 7, 16);
            DrawRect(qr, AccentColor);
            DrawRect(qr, Colors.Black, false, 1.0f);
            DrawString(font, new GodotVec2(qr.Position.X + 3.5f, qr.End.Y - 3), qText, HorizontalAlignment.Left, -1, fSize, Colors.Black);
        }
    }

    private void DrawRadarSweepOverlay(Rect2 rect, float progress)
    {
        var center = rect.GetCenter();
        float radius = rect.Size.Length() * 0.56f;
        float ringR = Math.Min(rect.Size.X, rect.Size.Y) * 0.44f;

        float startAngle = -Mathf.Pi * 0.5f;
        float sweepAngle = startAngle + (progress * Mathf.Tau);
        float endAngle = startAngle + Mathf.Tau;

        // 1. Sector oscuro restante (lo que aún falta por construir/cargar)
        if (progress < 0.995f)
        {
            DrawWedge(center, radius, sweepAngle, endAngle, new Color(0f, 0f, 0f, 0.62f), 28);
        }

        // 2. Anillos concéntricos y cruz sutil de radar
        var gridCol = new Color(Palette.Success.R, Palette.Success.G, Palette.Success.B, 0.35f);
        DrawArc(center, ringR * 0.48f, 0, Mathf.Tau, 24, gridCol, 1.0f);
        DrawArc(center, ringR * 0.92f, 0, Mathf.Tau, 30, gridCol, 1.1f);
        DrawLine(center + new GodotVec2(-ringR, 0), center + new GodotVec2(ringR, 0), gridCol, 0.9f);
        DrawLine(center + new GodotVec2(0, -ringR), center + new GodotVec2(0, ringR), gridCol, 0.9f);

        // 3. Estela fosforescente detrás del brazo del radar
        float trailStart = Math.Max(startAngle, sweepAngle - 0.58f);
        if (sweepAngle - trailStart > 0.02f)
        {
            DrawWedge(center, ringR * 0.95f, trailStart, sweepAngle,
                new Color(Palette.Success.R, Palette.Success.G, Palette.Success.B, 0.32f), 14);
        }

        // 4. Brazo luminoso de barrido y punto brillante en la punta
        var tip = center + new GodotVec2(MathF.Cos(sweepAngle), MathF.Sin(sweepAngle)) * (ringR * 0.96f);
        DrawLine(center, tip, Palette.Success.Lightened(0.25f), 2.5f);
        DrawCircle(center, 3.0f, Palette.Success);
        DrawCircle(tip, 3.2f, Colors.White);

        // 5. Arco completado brillante en el perímetro del radar
        if (progress > 0.01f)
        {
            DrawArc(center, ringR * 0.96f, startAngle, sweepAngle, Math.Max(6, (int)(progress * 32)), Palette.Success, 2.2f);
        }
    }

    private void DrawWedge(GodotVec2 center, float radius, float a0, float a1, Color color, int segments)
    {
        if (a1 - a0 < 0.01f) return;
        var pts = new GodotVec2[segments + 2];
        pts[0] = center;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float a = a0 + ((a1 - a0) * t);
            pts[i + 1] = center + new GodotVec2(MathF.Cos(a), MathF.Sin(a)) * radius;
        }
        DrawColoredPolygon(pts, color);
    }
}

/// <summary>
/// Botón puramente gráfico con icono vectorial para órdenes rápidas (sin texto).
/// </summary>
public sealed partial class QuickIconButton : Control
{
    public string Kind { get; set; } = "stop";
    public GamePalette Palette { get; set; } = GameTheme.Palettes[0];
    public Action? OnClick { get; set; }

    private bool _hovered;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(38, 36);
        SizeFlagsHorizontal = SizeFlags.ExpandFill;
        MouseFilter = MouseFilterEnum.Stop;
        FocusMode = FocusModeEnum.None;
        MouseEntered += () => { _hovered = true; QueueRedraw(); };
        MouseExited += () => { _hovered = false; QueueRedraw(); };
    }

    public override void _GuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left)
        {
            OnClick?.Invoke();
            AcceptEvent();
        }
    }

    public override void _Draw()
    {
        var rect = new Rect2(GodotVec2.Zero, Size);
        var bg = _hovered ? Palette.BgCard.Lightened(0.14f) : Palette.BgCard;
        DrawRect(rect, bg);
        DrawRect(rect.Grow(-0.8f), _hovered ? Palette.Accent : Palette.Border, false, _hovered ? 2.0f : 1.3f);

        var c = rect.GetCenter();
        float r = Math.Min(rect.Size.X, rect.Size.Y) * 0.30f;

        switch (Kind)
        {
            case "stop":
                DrawRect(new Rect2(c - new GodotVec2(r * 0.85f, r * 0.85f), new GodotVec2(r * 1.7f, r * 1.7f)), Palette.Danger);
                break;

            case "deploy":
                DrawRect(new Rect2(c - new GodotVec2(r * 0.45f, r * 0.45f), new GodotVec2(r * 0.9f, r * 0.9f)), Palette.Accent);
                DrawLine(c + new GodotVec2(-r, -r), c + new GodotVec2(-r * 0.55f, -r * 0.55f), Palette.Warning, 2.2f);
                DrawLine(c + new GodotVec2(r, -r), c + new GodotVec2(r * 0.55f, -r * 0.55f), Palette.Warning, 2.2f);
                DrawLine(c + new GodotVec2(-r, r), c + new GodotVec2(-r * 0.55f, r * 0.55f), Palette.Warning, 2.2f);
                DrawLine(c + new GodotVec2(r, r), c + new GodotVec2(r * 0.55f, r * 0.55f), Palette.Warning, 2.2f);
                break;

            case "selfdestruct":
                DrawCircle(c, r * 0.72f, Palette.Danger);
                for (int i = 0; i < 8; i++)
                {
                    float a = i * (Mathf.Tau / 8f);
                    var dir = new GodotVec2(MathF.Cos(a), MathF.Sin(a));
                    DrawLine(c + dir * (r * 0.65f), c + dir * (r * 1.25f), Palette.Warning, 2.0f);
                }
                DrawCircle(c, r * 0.32f, Colors.Yellow);
                break;

            case "repair":
                DrawRect(new Rect2(c.X - (r * 0.32f), c.Y - r, r * 0.64f, r * 2f), Palette.Success);
                DrawRect(new Rect2(c.X - r, c.Y - (r * 0.32f), r * 2f, r * 0.64f), Palette.Success);
                break;

            case "sell":
                DrawArc(c, r * 0.95f, 0, Mathf.Tau, 18, Palette.Warning, 2.0f);
                DrawString(ThemeDB.FallbackFont, c + new GodotVec2(-5, 6), "$", HorizontalAlignment.Left, -1, 16, Palette.Warning);
                break;

            case "base":
                DrawArc(c, r * 0.9f, 0, Mathf.Tau, 20, Palette.Accent, 2.0f);
                DrawLine(c + new GodotVec2(-r * 1.2f, 0), c + new GodotVec2(r * 1.2f, 0), Palette.Accent, 1.6f);
                DrawLine(c + new GodotVec2(0, -r * 1.2f), c + new GodotVec2(0, r * 1.2f), Palette.Accent, 1.6f);
                DrawCircle(c, 2.5f, Palette.Success);
                break;
        }
    }
}

public sealed partial class CommandSidebar : PanelContainer
{
    public DuneSession? Session { get; set; }
    public BattlefieldCanvas? Canvas { get; set; }
    public Action<string>? OnStatusMessage { get; set; }
    public Action<GameEventKind>? OnAudioTrigger { get; set; }

    public MinimapControl Minimap { get; private set; } = null!;
    private Label _solarisLabel = null!;
    private ProgressBar _siloBar = null!;
    private Label _powerLabel = null!;
    private ProgressBar _powerBar = null!;
    private Label _advisorLabel = null!;
    private Label _selectionLabel = null!;

    private Button _tabBuild = null!;
    private Button _tabUnits = null!;
    private Button _tabSpecial = null!;
    private GridContainer _buildGrid = null!;
    private GridContainer _unitGrid = null!;
    private GridContainer _specialGrid = null!;
    private readonly List<QuickIconButton> _quickButtons = new();
    private readonly List<(BuildingType Type, ProductionTileCard Card)> _buildingCards = new();
    private readonly List<(UnitType Type, ProductionTileCard Card)> _unitCards = new();
    private readonly List<(UnitType Type, ProductionTileCard Card)> _starportCards = new();
    private ProductionTileCard? _palaceCard;
    private ProductionTileCard? _airstrikeCard;
    private ProductionTileCard? _starportSendCard;
    private ProductionTileCard? _starportClearCard;

    private int _activeTab;
    private GamePalette _palette = GameTheme.Palettes[0];
    private double _refreshTimer;
    private int _lastBuiltButtonsHash;
    private string _lastPaletteId = "";

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(320, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var root = new VBoxContainer();
        root.AddThemeConstantOverride("separation", 6);
        AddChild(root);

        // Minimap
        Minimap = new MinimapControl();
        root.AddChild(Minimap);

        // Economy & Power
        _solarisLabel = MakeWrapLabel("Solaris: 0 / 0");
        root.AddChild(_solarisLabel);
        _siloBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new GodotVec2(10, 9) };
        root.AddChild(_siloBar);

        _powerLabel = MakeWrapLabel("Energía: 0 / 0");
        root.AddChild(_powerLabel);
        _powerBar = new ProgressBar { ShowPercentage = false, CustomMinimumSize = new GodotVec2(10, 9) };
        root.AddChild(_powerBar);

        // Advisor banner
        var advisorBox = new PanelContainer();
        _advisorLabel = MakeWrapLabel("Siguiente paso...");
        _advisorLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        advisorBox.AddChild(_advisorLabel);
        root.AddChild(advisorBox);

        // Pure vector icon quick orders (no text clutter, full Spanish tooltips)
        var quickGrid = new GridContainer { Columns = 6 };
        quickGrid.AddThemeConstantOverride("h_separation", 4);
        quickGrid.AddThemeConstantOverride("v_separation", 4);
        AddQuickIcon(quickGrid, "stop", "Detener unidad seleccionada (K)", () => TriggerQuickOrder("stop"));
        AddQuickIcon(quickGrid, "deploy", "Desplegar MCV en Patio de Construcción (E)", () => TriggerQuickOrder("deploy"));
        AddQuickIcon(quickGrid, "selfdestruct", "Autodestruir Devastator (X)", () => TriggerQuickOrder("selfdestruct"));
        AddQuickIcon(quickGrid, "repair", "Reparar edificio seleccionado", () => TriggerQuickOrder("repair"));
        AddQuickIcon(quickGrid, "sell", "Vender edificio seleccionado (+50 % Solaris)", () => TriggerQuickOrder("sell"));
        AddQuickIcon(quickGrid, "base", "Centrar cámara en tu base (H)", () => Canvas?.CenterOnPlayerBase());
        root.AddChild(quickGrid);

        // Selection summary
        _selectionLabel = MakeWrapLabel("Selección: ninguna");
        _selectionLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        root.AddChild(_selectionLabel);

        // Pure graphical tabs (icon + tooltip)
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 4);
        _tabBuild = MakeTabButton("Edificios — Construcción y defensas", 0);
        _tabUnits = MakeTabButton("Unidades — Infantería y vehículos", 1);
        _tabSpecial = MakeTabButton("Puerto CHOAM y Superarmas", 2);
        tabs.AddChild(_tabBuild);
        tabs.AddChild(_tabUnits);
        tabs.AddChild(_tabSpecial);
        root.AddChild(tabs);

        // Scroll area (NO horizontal scroll)
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        root.AddChild(scroll);

        var content = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        content.AddThemeConstantOverride("separation", 6);
        scroll.AddChild(content);

        _buildGrid = MakeIconGrid();
        _unitGrid = MakeIconGrid();
        _unitGrid.Visible = false;
        _specialGrid = MakeIconGrid();
        _specialGrid.Visible = false;

        content.AddChild(_buildGrid);
        content.AddChild(_unitGrid);
        content.AddChild(_specialGrid);

        Resized += UpdateGridColumns;
        UpdateTabHighlight();
    }

    private void AddQuickIcon(GridContainer parent, string kind, string tooltip, Action onClick)
    {
        var btn = new QuickIconButton
        {
            Kind = kind,
            TooltipText = tooltip,
            Palette = _palette,
            OnClick = onClick
        };
        _quickButtons.Add(btn);
        parent.AddChild(btn);
    }

    private static GridContainer MakeIconGrid()
    {
        var g = new GridContainer { Columns = 3, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        g.AddThemeConstantOverride("h_separation", 6);
        g.AddThemeConstantOverride("v_separation", 6);
        return g;
    }

    private void UpdateGridColumns()
    {
        int cols = Size.X >= 270f ? 3 : 2;
        if (_buildGrid != null) _buildGrid.Columns = cols;
        if (_unitGrid != null) _unitGrid.Columns = cols;
        if (_specialGrid != null) _specialGrid.Columns = cols;
    }

    public void Bind(DuneSession session, BattlefieldCanvas canvas)
    {
        Session = session;
        Canvas = canvas;
        Minimap.Session = session;
        Minimap.Canvas = canvas;
        _lastBuiltButtonsHash = -1;
        RefreshImmediate();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        Minimap.Palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(palette.BgPanel, palette.Border, 2, 0, 8));
        _advisorLabel.AddThemeColorOverride("font_color", palette.Accent);
        _selectionLabel.AddThemeColorOverride("font_color", palette.TextMuted);
        foreach (var q in _quickButtons)
        {
            q.Palette = palette;
            q.QueueRedraw();
        }
        if (_lastPaletteId != palette.Id)
        {
            _lastPaletteId = palette.Id;
            _lastBuiltButtonsHash = -1;
        }
        UpdateTabHighlight();
    }

    public void TriggerQuickOrder(string kind)
    {
        if (Session == null || Canvas == null) return;
        var selected = Session.GetSelectedPlayerUnits();
        CommandResult? res = null;

        switch (kind)
        {
            case "stop":
                Session.IssueStopOrder(selected.Select(u => u.Id));
                OnStatusMessage?.Invoke("Órdenes detenidas.");
                break;
            case "deploy":
                var mcv = selected.FirstOrDefault(u => u.Type == UnitType.Mcv)
                          ?? Session.Units.FirstOrDefault(u => u.Team == TeamId.Player && u.IsAlive && u.Type == UnitType.Mcv);
                res = mcv != null ? Session.DeployMcv(mcv.Id, TeamId.Player) : new CommandResult(false, "No hay MCV disponible.");
                break;
            case "selfdestruct":
                var dev = selected.FirstOrDefault(u => HouseCatalog.UnitsByType[u.Type].CanSelfDestruct);
                res = dev != null ? Session.TriggerSelfDestruct(dev.Id) : new CommandResult(false, "Selecciona un Devastator.");
                break;
            case "repair":
                res = Canvas.SelectedBuildingId != 0
                    ? Session.ToggleRepairBuilding(Canvas.SelectedBuildingId, TeamId.Player)
                    : new CommandResult(false, "Selecciona un edificio para reparar.");
                break;
            case "sell":
                if (Canvas.SelectedBuildingId != 0)
                {
                    res = Session.SellBuilding(Canvas.SelectedBuildingId, TeamId.Player);
                    if (res.Success) Canvas.SelectedBuildingId = 0;
                }
                else
                {
                    res = new CommandResult(false, "Selecciona un edificio para vender.");
                }
                break;
        }

        if (res != null)
        {
            OnStatusMessage?.Invoke(res.Message);
            OnAudioTrigger?.Invoke(res.Success ? GameEventKind.BuildingPlaced : GameEventKind.ErrorAlert);
        }
        RefreshImmediate();
    }

    public override void _Process(double delta)
    {
        // Actualización fluida del barrido radial de radar sin reconstruir la cuadrícula
        if (Session != null)
        {
            UpdateLiveRadarProgress();
        }

        _refreshTimer -= delta;
        if (_refreshTimer <= 0.0)
        {
            _refreshTimer = 0.22;
            RefreshImmediate();
        }
    }

    public void RefreshImmediate()
    {
        if (Session == null) return;
        var f = Session.PlayerFaction;

        _solarisLabel.Text = $"Solaris: {(int)f.Solaris} / {f.SiloCapacity}";
        _siloBar.MaxValue = Math.Max(1, f.SiloCapacity);
        _siloBar.Value = Math.Clamp(f.Solaris, 0, f.SiloCapacity);

        string powerTag = f.HasLowPower ? " ⚠ DÉFICIT" : " OK";
        _powerLabel.Text = $"Energía: {f.PowerProduced} / {f.PowerConsumed}{powerTag}";
        _powerLabel.Modulate = f.HasLowPower ? new Color("#FCA5A5") : Colors.White;
        _powerBar.MaxValue = Math.Max(1, Math.Max(f.PowerProduced, f.PowerConsumed));
        _powerBar.Value = f.PowerProduced;

        _advisorLabel.Text = Session.GetNextRecommendedStep();

        var sel = Session.GetSelectedPlayerUnits();
        if (sel.Count > 0)
        {
            _selectionLabel.Text = sel.Count == 1
                ? $"{HouseCatalog.UnitsByType[sel[0].Type].Name} ({(int)sel[0].Hp}/{(int)sel[0].MaxHp} HP)"
                : $"{sel.Count} unidades seleccionadas";
        }
        else if (Canvas != null && Canvas.SelectedBuildingId != 0)
        {
            var b = Session.GetBuilding(Canvas.SelectedBuildingId);
            if (b != null)
            {
                string cond = b.OnFullConcrete ? "losa OK" : "sin losa (erosión)";
                _selectionLabel.Text = $"{HouseCatalog.BuildingsByType[b.Type].ShortName} ({(int)b.Hp}/{(int)b.MaxHp}) · {cond}";
            }
            else
            {
                _selectionLabel.Text = "Selección: ninguna";
            }
        }
        else
        {
            _selectionLabel.Text = "Selección: ninguna";
        }

        // Iconos en pestañas
        if (Canvas != null)
        {
            _tabBuild.Icon = Canvas.Atlas.GetBuildingTexture(BuildingType.ConstructionYard, f.House, _palette);
            _tabUnits.Icon = Canvas.Atlas.GetUnitIcon(UnitType.CombatTank, f.House, _palette);
            _tabSpecial.Icon = Canvas.Atlas.GetBuildingTexture(BuildingType.Starport, f.House, _palette);
        }

        var owned = Session.GetOwnedBuildingTypes(TeamId.Player);
        int palHash = _palette.Id.GetHashCode();
        int hash = owned.Sum(o => (int)o * 31) ^
                   ((int)f.House * 16384) ^
                   palHash;
        if (hash != _lastBuiltButtonsHash)
        {
            _lastBuiltButtonsHash = hash;
            RebuildLists(owned);
        }

        UpdateLiveRadarProgress();
    }

    private void UpdateLiveRadarProgress()
    {
        if (Session == null) return;
        var f = Session.PlayerFaction;

        // 1. Edificios (barrido radial de obra activa + listo pulsante)
        foreach (var (type, card) in _buildingCards)
        {
            bool isReady = f.ReadyBuilding == type;
            bool isBuilding = f.ActiveBuilding != null && f.ActiveBuilding.BuildingType == type;
            card.IsReady = isReady;
            card.IsInProgress = isBuilding;
            card.Progress = isBuilding && f.ActiveBuilding != null && f.ActiveBuilding.TotalTime > 0
                ? (float)Math.Clamp(f.ActiveBuilding.Progress / f.ActiveBuilding.TotalTime, 0.0, 1.0)
                : 0f;
            card.Disabled = false;
            card.QueueRedraw();
        }

        // 2. Unidades (barrido radial sobre la primera unidad de cada cola + contador)
        var allQueues = new[] { f.InfantryQueue, f.LightQueue, f.HeavyQueue, f.HighTechQueue };
        foreach (var (type, card) in _unitCards)
        {
            int count = 0;
            bool activeFront = false;
            float prog = 0f;
            foreach (var q in allQueues)
            {
                for (int i = 0; i < q.Count; i++)
                {
                    if (q[i].UnitType == type)
                    {
                        count++;
                        if (i == 0 && !activeFront && q[i].TotalTime > 0)
                        {
                            activeFront = true;
                            prog = (float)Math.Clamp(q[i].Progress / q[i].TotalTime, 0.0, 1.0);
                        }
                    }
                }
            }
            card.QueueCount = count;
            card.IsInProgress = activeFront;
            card.Progress = prog;
            card.QueueRedraw();
        }

        // 3. Superarma Palacio
        if (_palaceCard != null)
        {
            _palaceCard.IsReady = f.PalaceReady;
            _palaceCard.IsInProgress = !f.PalaceReady;
            _palaceCard.Progress = (float)Math.Clamp(f.PalaceCharge / Math.Max(1.0, f.PalaceChargeTime), 0.0, 1.0);
            _palaceCard.Disabled = !f.PalaceReady;
            _palaceCard.QueueRedraw();
        }

        // 4. Ataque aéreo Ornitópteros (Atreides)
        if (_airstrikeCard != null)
        {
            _airstrikeCard.IsReady = f.AirstrikeReady;
            _airstrikeCard.IsInProgress = !f.AirstrikeReady;
            _airstrikeCard.Progress = (float)Math.Clamp(f.AirstrikeCharge / Math.Max(1.0, f.AirstrikeChargeTime), 0.0, 1.0);
            _airstrikeCard.Disabled = !f.AirstrikeReady;
            _airstrikeCard.QueueRedraw();
        }

        // 5. Carrito CHOAM Starport
        if (_starportSendCard != null)
        {
            int total = f.StarportCart.Sum(Session.GetStarportPrice);
            _starportSendCard.BadgeBottomRight = f.StarportCart.Count > 0 ? $"${total}" : "";
            _starportSendCard.QueueCount = f.StarportCart.Count;
            _starportSendCard.ShowCountEvenIfOne = true;
            _starportSendCard.IsReady = f.StarportCart.Count > 0 && f.Solaris >= total && f.StarportCooldown <= 0.0;
            _starportSendCard.IsInProgress = f.StarportCooldown > 0.0;
            _starportSendCard.Progress = f.StarportCooldown > 0.0
                ? (float)Math.Clamp(1.0 - (f.StarportCooldown / 45.0), 0.0, 1.0)
                : 0f;
            _starportSendCard.Disabled = f.StarportCart.Count == 0 || f.StarportCooldown > 0.0;
            _starportSendCard.QueueRedraw();
        }

        if (_starportClearCard != null)
        {
            _starportClearCard.Disabled = f.StarportCart.Count == 0;
            _starportClearCard.QueueRedraw();
        }

        foreach (var (ut, card) in _starportCards)
        {
            int inCart = f.StarportCart.Count(x => x == ut);
            card.QueueCount = inCart;
            card.ShowCountEvenIfOne = true;
            card.BadgeBottomRight = $"${Session.GetStarportPrice(ut)}";
            card.QueueRedraw();
        }
    }

    private void RebuildLists(HashSet<BuildingType> owned)
    {
        if (Session == null) return;
        ClearChildren(_buildGrid);
        ClearChildren(_unitGrid);
        ClearChildren(_specialGrid);
        _buildingCards.Clear();
        _unitCards.Clear();
        _starportCards.Clear();
        _palaceCard = null;
        _airstrikeCard = null;
        _starportSendCard = null;
        _starportClearCard = null;

        var f = Session.PlayerFaction;
        var accent = GameTheme.GetHouseAccent(f.House);

        // Edificios: tarjetas gráficas puras con barrido de radar y clic derecho para cancelar
        foreach (var def in HouseCatalog.Buildings)
        {
            if (def.Type == BuildingType.ConstructionYard) continue;
            if (!HouseCatalog.CanBuildBuilding(def.Type, owned)) continue;

            var bt = def.Type;
            string powerStr = def.PowerDelta == 0 ? "0E" : (def.PowerDelta > 0 ? $"+{def.PowerDelta}E" : $"{def.PowerDelta}E");
            var card = new ProductionTileCard
            {
                IconTexture = Canvas?.Atlas.GetBuildingTexture(bt, f.House, _palette),
                BadgeBottomRight = $"${def.Cost}",
                TooltipText = $"{def.Name} — {def.Cost} Solaris ({powerStr})\n{def.RoleHint}\nClic izq.: construir/colocar · Clic der.: cancelar.",
                AccentColor = accent,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    if (f.ReadyBuilding == bt)
                    {
                        if (Canvas != null) Canvas.PendingPlacement = bt;
                        OnStatusMessage?.Invoke($"Coloca {def.Name} sobre roca.");
                        return;
                    }
                    var r = Session.StartBuildingConstruction(TeamId.Player, bt);
                    OnStatusMessage?.Invoke(r.Message);
                    OnAudioTrigger?.Invoke(r.Success ? GameEventKind.WeaponFire : GameEventKind.ErrorAlert);
                },
                OnRightClick = () =>
                {
                    if (f.ReadyBuilding == bt || (f.ActiveBuilding != null && f.ActiveBuilding.BuildingType == bt))
                    {
                        var r = Session.CancelBuildingConstruction(TeamId.Player);
                        if (Canvas != null && Canvas.PendingPlacement == bt) Canvas.PendingPlacement = null;
                        OnStatusMessage?.Invoke(r.Message);
                    }
                }
            };
            _buildingCards.Add((bt, card));
            _buildGrid.AddChild(card);
        }

        // Unidades: tarjetas gráficas puras con barrido radial de entrenamiento
        foreach (var def in HouseCatalog.Units)
        {
            if (!HouseCatalog.CanBuildUnit(def.Type, f.House, owned)) continue;
            var ut = def.Type;
            var card = new ProductionTileCard
            {
                IconTexture = Canvas?.Atlas.GetUnitIcon(ut, f.House, _palette),
                BadgeBottomRight = $"${def.Cost}",
                TooltipText = $"{def.Name} — {def.Cost} Solaris\n{def.RoleHint}",
                AccentColor = accent,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    var r = Session.QueueUnit(TeamId.Player, ut);
                    OnStatusMessage?.Invoke(r.Message);
                    OnAudioTrigger?.Invoke(r.Success ? GameEventKind.WeaponFire : GameEventKind.ErrorAlert);
                }
            };
            _unitCards.Add((ut, card));
            _unitGrid.AddChild(card);
        }

        // Pestaña especial: Superarmas y Puerto CHOAM (solo iconos gráficos)
        var houseDef = HouseCatalog.HousesById[f.House];
        if (owned.Contains(BuildingType.Palace))
        {
            _palaceCard = new ProductionTileCard
            {
                IconTexture = Canvas?.Atlas.GetBuildingTexture(BuildingType.Palace, f.House, _palette),
                TooltipText = $"{houseDef.SuperweaponLabel} (Palacio)\nClic en el mapa cuando esté listo.",
                AccentColor = accent,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    if (!f.PalaceReady) return;
                    if (Canvas != null) Canvas.PendingSuperweapon = houseDef.PalaceWeapon;
                    OnStatusMessage?.Invoke($"Selecciona el blanco para {houseDef.SuperweaponLabel}.");
                }
            };
            _specialGrid.AddChild(_palaceCard);
        }

        if (f.House == HouseId.Atreides && owned.Contains(BuildingType.HighTechFactory))
        {
            _airstrikeCard = new ProductionTileCard
            {
                IconTexture = Canvas?.Atlas.GetUnitIcon(UnitType.Ornithopter, f.House, _palette),
                TooltipText = "Ataque aéreo Ornitóptero Atreides.\nClic en el mapa cuando esté listo.",
                AccentColor = accent,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    if (!f.AirstrikeReady) return;
                    if (Canvas != null) Canvas.PendingSuperweapon = SuperweaponType.OrnithopterAirstrike;
                    OnStatusMessage?.Invoke("Selecciona objetivo para los Ornitópteros.");
                }
            };
            _specialGrid.AddChild(_airstrikeCard);
        }

        if (owned.Contains(BuildingType.Starport))
        {
            _starportSendCard = new ProductionTileCard
            {
                IconTexture = Canvas?.Atlas.GetBuildingTexture(BuildingType.Starport, f.House, _palette),
                SymbolOverlay = "send",
                TooltipText = "Confirmar pedido CHOAM (entrega aérea por Carryall).",
                AccentColor = _palette.Success,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    var r = Session.PlaceStarportOrder(TeamId.Player);
                    OnStatusMessage?.Invoke(r.Message);
                    OnAudioTrigger?.Invoke(r.Success ? GameEventKind.SuperweaponLaunched : GameEventKind.ErrorAlert);
                }
            };
            _specialGrid.AddChild(_starportSendCard);

            _starportClearCard = new ProductionTileCard
            {
                SymbolOverlay = "clear",
                TooltipText = "Vaciar carrito CHOAM.",
                AccentColor = _palette.Danger,
                Palette = _palette,
                OnLeftClick = () =>
                {
                    Session.ClearStarportCart(TeamId.Player);
                    OnStatusMessage?.Invoke("Carrito CHOAM vaciado.");
                }
            };
            _specialGrid.AddChild(_starportClearCard);

            foreach (var uDef in HouseCatalog.GetStarportCatalog(f.House))
            {
                var ut = uDef.Type;
                var card = new ProductionTileCard
                {
                    IconTexture = Canvas?.Atlas.GetUnitIcon(ut, f.House, _palette),
                    BadgeBottomRight = $"${Session.GetStarportPrice(ut)}",
                    TooltipText = $"CHOAM: +1 {uDef.Name}\n{uDef.RoleHint}",
                    AccentColor = _palette.Warning,
                    Palette = _palette,
                    ShowCountEvenIfOne = true,
                    OnLeftClick = () =>
                    {
                        var r = Session.AddToStarportCart(TeamId.Player, ut);
                        OnStatusMessage?.Invoke(r.Message);
                    }
                };
                _starportCards.Add((ut, card));
                _specialGrid.AddChild(card);
            }
        }

        UpdateGridColumns();
    }

    private Button MakeTabButton(string tooltip, int tabIndex)
    {
        var btn = new Button
        {
            Text = "",
            TooltipText = tooltip,
            ExpandIcon = true,
            IconAlignment = HorizontalAlignment.Center,
            FocusMode = FocusModeEnum.None,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            CustomMinimumSize = new GodotVec2(10, 40)
        };
        btn.AddThemeConstantOverride("icon_max_width", 28);
        btn.Pressed += () =>
        {
            _activeTab = tabIndex;
            _buildGrid.Visible = _activeTab == 0;
            _unitGrid.Visible = _activeTab == 1;
            _specialGrid.Visible = _activeTab == 2;
            UpdateTabHighlight();
        };
        return btn;
    }

    private void UpdateTabHighlight()
    {
        if (_tabBuild == null) return;
        var tabs = new[] { _tabBuild, _tabUnits, _tabSpecial };
        for (int i = 0; i < tabs.Length; i++)
        {
            bool active = i == _activeTab;
            tabs[i].AddThemeStyleboxOverride("normal",
                GameTheme.MakePanelStyle(active ? _palette.BgCard.Lightened(0.14f) : _palette.BgWindow,
                                         active ? _palette.Accent : _palette.Border,
                                         active ? 2 : 1, 4, 4));
        }
    }

    private static Label MakeWrapLabel(string text) => new()
    {
        Text = text,
        AutowrapMode = TextServer.AutowrapMode.WordSmart,
        CustomMinimumSize = new GodotVec2(10, 0),
        SizeFlagsHorizontal = SizeFlags.ExpandFill
    };

    private static void ClearChildren(Node node)
    {
        foreach (Node ch in node.GetChildren())
        {
            node.RemoveChild(ch);
            ch.QueueFree();
        }
    }
}
