using System;
using Godot;
using RobotsWars.Simulation;
using GodotVec2 = Godot.Vector2;

namespace RobotsWars.GodotUi;

public partial class ChassisHudPanel : PanelContainer
{
    private RobotsSession? _session;
    private GamePalette _palette = GameTheme.CyberCyan;

    private ChassisDiagramControl _chassisDiagram = null!;
    private Label _hullLabel = null!;
    private Label _shieldLabel = null!;
    private ProgressBar _heatBar = null!;
    private Label _heatLabel = null!;
    private ProgressBar _dashBar = null!;
    private Label _dashLabel = null!;
    private Label _weaponLabel = null!;
    private Label _empLabel = null!;
    private OptionButton _paceSelector = null!;
    private SectorMinimapControl _minimap = null!;
    private Label _sectorLabel = null!;

    public Action<PaceMode>? OnPaceChanged { get; set; }
    public Action<WeaponKind>? OnWeaponSelected { get; set; }

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(260, 0);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(scroll);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(root);

        var title = new Label { Text = "CHASIS TÁCTICO", HorizontalAlignment = HorizontalAlignment.Center };
        title.AddThemeFontSizeOverride("font_size", 14);
        root.AddChild(title);

        _chassisDiagram = new ChassisDiagramControl { CustomMinimumSize = new GodotVec2(0, 128) };
        root.AddChild(_chassisDiagram);

        _hullLabel = new Label { Text = "Casco: 3 / 3" };
        _shieldLabel = new Label { Text = "Escudo: ACTIVO" };
        root.AddChild(_hullLabel);
        root.AddChild(_shieldLabel);

        root.AddChild(new HSeparator());

        // Calor del arma
        _heatLabel = new Label { Text = "Calor del arma: 0%" };
        _heatBar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new GodotVec2(0, 14) };
        root.AddChild(_heatLabel);
        root.AddChild(_heatBar);

        // Cooldown de Dash
        _dashLabel = new Label { Text = "Impulso (Shift): LISTO" };
        _dashBar = new ProgressBar { MinValue = 0, MaxValue = 100, ShowPercentage = false, CustomMinimumSize = new GodotVec2(0, 12) };
        root.AddChild(_dashLabel);
        root.AddChild(_dashBar);

        root.AddChild(new HSeparator());

        // Armamento
        _weaponLabel = new Label { Text = "Arma: Plasma [1]" };
        _empLabel = new Label { Text = "Cargas EMP [4]: 1" };
        root.AddChild(_weaponLabel);
        root.AddChild(_empLabel);

        var weaponGrid = new GridContainer { Columns = 2 };
        weaponGrid.AddThemeConstantOverride("h_separation", 4);
        weaponGrid.AddThemeConstantOverride("v_separation", 4);
        AddWeaponButton(weaponGrid, "1 Plasma", WeaponKind.Plasma);
        AddWeaponButton(weaponGrid, "2 Láser", WeaponKind.LaserPerforante);
        AddWeaponButton(weaponGrid, "3 Dispersión", WeaponKind.Dispersion);
        AddWeaponButton(weaponGrid, "4 EMP", WeaponKind.PulsoEmp);
        root.AddChild(weaponGrid);

        root.AddChild(new HSeparator());

        // Selector de ritmo
        root.AddChild(new Label { Text = "Ritmo de combate:" });
        _paceSelector = new OptionButton();
        _paceSelector.AddItem("Deliberado");
        _paceSelector.AddItem("Normal");
        _paceSelector.AddItem("Intenso");
        _paceSelector.Selected = 1;
        _paceSelector.ItemSelected += idx =>
        {
            var pace = (PaceMode)(int)idx;
            OnPaceChanged?.Invoke(pace);
        };
        root.AddChild(_paceSelector);

        root.AddChild(new HSeparator());

        // Minimapa del sector
        _sectorLabel = new Label { Text = "MINIMAPA · Sala 1 (0, 0)", HorizontalAlignment = HorizontalAlignment.Center };
        root.AddChild(_sectorLabel);

        _minimap = new SectorMinimapControl { CustomMinimumSize = new GodotVec2(0, 130) };
        root.AddChild(_minimap);
    }

    private void AddWeaponButton(GridContainer grid, string label, WeaponKind weapon)
    {
        var btn = new Button { Text = label, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        btn.AddThemeFontSizeOverride("font_size", 11);
        btn.Pressed += () => OnWeaponSelected?.Invoke(weapon);
        grid.AddChild(btn);
    }

    public void AttachSession(RobotsSession session)
    {
        _session = session;
        _chassisDiagram.AttachSession(session);
        _minimap.AttachSession(session);
        Refresh();
    }

    public void ApplyPalette(GamePalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 10));
        _chassisDiagram?.ApplyPalette(palette);
        _minimap?.ApplyPalette(palette);
    }

    public void SetPaceSelection(PaceMode mode)
    {
        if (_paceSelector != null)
        {
            _paceSelector.Selected = (int)mode;
        }
    }

    public void Refresh()
    {
        if (_session == null)
        {
            return;
        }
        var p = _session.Player;
        _hullLabel.Text = $"Casco: {p.HullHp} / {p.MaxHullHp}";
        if (_session.RulesMode == CombatRulesMode.ClasicoArcade)
        {
            _shieldLabel.Text = "Escudo: DESACTIVADO (Clásico)";
        }
        else if (p.ShieldActive)
        {
            _shieldLabel.Text = "Escudo: ACTIVO";
        }
        else
        {
            _shieldLabel.Text = $"Escudo: recargando {p.ShieldRechargeTimer:0.0}s";
        }

        int heatPct = (int)Math.Round(p.WeaponHeat * 100.0);
        _heatBar.Value = heatPct;
        _heatLabel.Text = p.Overheated ? $"Calor: {heatPct}% (¡SOBRECALENTADO!)" : $"Calor del arma: {heatPct}%";

        double dashReady = p.DashCooldown <= 0 ? 100.0 : (1.0 - p.DashCooldown / Math.Max(0.1, p.DashCooldownDuration)) * 100.0;
        _dashBar.Value = _session.RulesMode == CombatRulesMode.Tactico ? dashReady : 0;
        _dashLabel.Text = _session.RulesMode != CombatRulesMode.Tactico
            ? "Impulso (Shift): solo Táctico"
            : (p.DashCooldown <= 0 ? "Impulso (Shift): LISTO" : $"Impulso: {p.DashCooldown:0.0}s");

        string ammoText = p.WeaponAmmo.TryGetValue(p.ActiveWeapon, out int ammo) ? $" ({ammo})" : string.Empty;
        _weaponLabel.Text = $"Arma: {CombatLabels.WeaponName(p.ActiveWeapon)}{ammoText}";
        _empLabel.Text = $"Cargas EMP [4]: {p.EmpCharges}";

        _sectorLabel.Text = _session.IsBossRoom
            ? $"JEFE · Sala {_session.RoomNumber} ({_session.CurrentRoomCoord.X}, {_session.CurrentRoomCoord.Y})"
            : $"MINIMAPA · Sala {_session.RoomNumber} ({_session.CurrentRoomCoord.X}, {_session.CurrentRoomCoord.Y})";

        _chassisDiagram.QueueRedraw();
        _minimap.QueueRedraw();
    }

    private sealed partial class ChassisDiagramControl : Control
    {
        private RobotsSession? _session;
        private GamePalette _palette = GameTheme.CyberCyan;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            FocusMode = FocusModeEnum.None;
        }

        public void AttachSession(RobotsSession session) => _session = session;
        public void ApplyPalette(GamePalette palette) { _palette = palette; QueueRedraw(); }

        public override void _Draw()
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background, filled: true);
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Border, filled: false, width: 1f);
            if (_session == null)
            {
                return;
            }
            var p = _session.Player;
            var c = Size * 0.5f;
            float s = MathF.Min(Size.X, Size.Y) * 0.36f;

            // Anillo de escudo
            var shieldCol = (_session.RulesMode == CombatRulesMode.Tactico && p.ShieldActive)
                ? _palette.ShieldColor
                : new Color(_palette.Border, 0.45f);
            DrawArc(c, s * 1.18f, 0, Mathf.Tau, 28, shieldCol, p.ShieldActive ? 2.8f : 1.2f);

            // Color del torso según integridad del casco
            float ratio = p.MaxHullHp > 0 ? (float)p.HullHp / p.MaxHullHp : 0f;
            Color hullColor = ratio >= 0.67f ? _palette.GateOpen : (ratio >= 0.34f ? _palette.Warning : _palette.Danger);

            // Silueta paper-doll
            DrawRect(new Rect2(c.X - s * 0.45f, c.Y - s * 0.42f, s * 0.90f, s * 0.72f), hullColor, filled: true);
            DrawCircle(new GodotVec2(c.X, c.Y - s * 0.64f), s * 0.24f, hullColor.Lightened(0.15f));
            DrawRect(new Rect2(c.X - s * 0.75f, c.Y - s * 0.34f, s * 0.24f, s * 0.56f), hullColor.Darkened(0.2f), filled: true);
            DrawRect(new Rect2(c.X + s * 0.51f, c.Y - s * 0.34f, s * 0.24f, s * 0.56f), hullColor.Darkened(0.2f), filled: true);
            DrawRect(new Rect2(c.X - s * 0.38f, c.Y + s * 0.36f, s * 0.28f, s * 0.48f), hullColor.Darkened(0.25f), filled: true);
            DrawRect(new Rect2(c.X + s * 0.10f, c.Y + s * 0.36f, s * 0.28f, s * 0.48f), hullColor.Darkened(0.25f), filled: true);

            // Barras de casco abajo
            int segments = Math.Max(1, p.MaxHullHp);
            float barW = s * 2.1f;
            float segGap = 4f;
            float segW = (barW - segGap * (segments - 1)) / segments;
            float barY = Size.Y - 14f;
            for (int i = 0; i < segments; i++)
            {
                var r = new Rect2(c.X - barW * 0.5f + i * (segW + segGap), barY, segW, 7f);
                DrawRect(r, i < p.HullHp ? hullColor : _palette.SurfaceElevated, filled: true);
            }
        }
    }

    private sealed partial class SectorMinimapControl : Control
    {
        private RobotsSession? _session;
        private GamePalette _palette = GameTheme.CyberCyan;

        public override void _Ready()
        {
            MouseFilter = MouseFilterEnum.Ignore;
            FocusMode = FocusModeEnum.None;
        }

        public void AttachSession(RobotsSession session) => _session = session;
        public void ApplyPalette(GamePalette palette) { _palette = palette; QueueRedraw(); }

        public override void _Draw()
        {
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Background, filled: true);
            DrawRect(new Rect2(GodotVec2.Zero, Size), _palette.Border, filled: false, width: 1f);
            if (_session == null)
            {
                return;
            }

            float cellW = 18f;
            float cellH = 14f;
            float gap = 4f;
            var center = Size * 0.5f;
            var cur = _session.CurrentRoomCoord;

            foreach (var kv in _session.VisitedRooms)
            {
                var coord = kv.Key;
                var rec = kv.Value;
                float rx = center.X + (coord.X - cur.X) * (cellW + gap) - cellW * 0.5f;
                float ry = center.Y + (coord.Y - cur.Y) * (cellH + gap) - cellH * 0.5f;
                var r = new Rect2(rx, ry, cellW, cellH);

                if (r.End.X < 4 || r.Position.X > Size.X - 4 || r.End.Y < 4 || r.Position.Y > Size.Y - 4)
                {
                    continue;
                }

                bool isCurrent = coord == cur;
                Color fill = rec.IsBossRoom
                    ? _palette.EnemyBoss
                    : (rec.Cleared ? _palette.GateOpen.Darkened(0.45f) : _palette.SurfaceElevated);
                Color edge = isCurrent ? _palette.PrimaryAccent : _palette.Border;

                DrawRect(r, fill, filled: true);
                DrawRect(r, edge, filled: false, width: isCurrent ? 2.2f : 1.0f);
                if (isCurrent)
                {
                    DrawCircle(r.GetCenter(), 2.6f, _palette.Warning);
                }
            }
        }
    }
}
