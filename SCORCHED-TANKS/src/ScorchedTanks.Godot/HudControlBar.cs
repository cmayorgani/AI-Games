using System;
using Godot;
using ScorchedTanks.Simulation;
using GodotVec2 = Godot.Vector2;

namespace ScorchedTanks.GodotUi;

public sealed partial class HudControlBar : PanelContainer
{
    private Label _playerBadge = null!;
    private Label _hpCreditsLabel = null!;
    private Label _angleLabel = null!;
    private HSlider _angleSlider = null!;
    private Label _powerLabel = null!;
    private HSlider _powerSlider = null!;
    private Label _windLabel = null!;
    private OptionButton _weaponOption = null!;
    private Button _shieldBtn = null!;
    private Button _teleportBtn = null!;
    private Button _fireBtn = null!;

    private ScorchedSession? _session;
    private GamePalette _palette = GameTheme.Palettes[0];
    private bool _syncingUi;

    public Action<float, float>? OnAimEdited { get; set; }
    public Action<WeaponId>? OnWeaponSelected { get; set; }
    public Action? OnFirePressed { get; set; }
    public Action? OnShieldPressed { get; set; }
    public Action? OnTeleportPressed { get; set; }
    public Action<float>? OnMoveTankPressed { get; set; }

    public override void _Ready()
    {
        var flow = new HFlowContainer();
        flow.AddThemeConstantOverride("h_separation", 8);
        flow.AddThemeConstantOverride("v_separation", 6);
        AddChild(flow);

        // Active player badge
        var playerBox = new VBoxContainer();
        playerBox.AddThemeConstantOverride("separation", 1);
        _playerBadge = new Label { Text = "● Jugador 1" };
        _playerBadge.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize);
        _hpCreditsLabel = new Label { Text = "HP 100 · $240 · Comb 48" };
        _hpCreditsLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize - 1);
        playerBox.AddChild(_playerBadge);
        playerBox.AddChild(_hpCreditsLabel);
        flow.AddChild(playerBox);

        // Angle controls
        var angleBox = new HBoxContainer();
        angleBox.AddThemeConstantOverride("separation", 4);
        angleBox.AddChild(MakeSmallButton("-", () => StepAim(-2f, 0f)));
        _angleLabel = new Label { Text = "Áng 42°", CustomMinimumSize = new GodotVec2(66, 0) };
        _angleLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        _angleSlider = new HSlider
        {
            MinValue = 0,
            MaxValue = 180,
            Step = 1,
            Value = 42,
            CustomMinimumSize = new GodotVec2(95, 22),
            FocusMode = FocusModeEnum.None
        };
        _angleSlider.ValueChanged += v =>
        {
            if (_syncingUi) return;
            OnAimEdited?.Invoke((float)v, (float)_powerSlider.Value);
        };
        angleBox.AddChild(_angleLabel);
        angleBox.AddChild(_angleSlider);
        angleBox.AddChild(MakeSmallButton("+", () => StepAim(2f, 0f)));
        flow.AddChild(angleBox);

        // Power controls
        var powerBox = new HBoxContainer();
        powerBox.AddThemeConstantOverride("separation", 4);
        powerBox.AddChild(MakeSmallButton("-", () => StepAim(0f, -2f)));
        _powerLabel = new Label { Text = "Pot 56%", CustomMinimumSize = new GodotVec2(64, 0) };
        _powerLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        _powerSlider = new HSlider
        {
            MinValue = SimulationConstants.MinPower,
            MaxValue = SimulationConstants.MaxPower,
            Step = 1,
            Value = 56,
            CustomMinimumSize = new GodotVec2(95, 22),
            FocusMode = FocusModeEnum.None
        };
        _powerSlider.ValueChanged += v =>
        {
            if (_syncingUi) return;
            OnAimEdited?.Invoke((float)_angleSlider.Value, (float)v);
        };
        powerBox.AddChild(_powerLabel);
        powerBox.AddChild(_powerSlider);
        powerBox.AddChild(MakeSmallButton("+", () => StepAim(0f, 2f)));
        flow.AddChild(powerBox);

        // Subtle tank move buttons
        var moveBox = new HBoxContainer();
        moveBox.AddThemeConstantOverride("separation", 3);
        moveBox.AddChild(MakeSmallButton("◀", () => OnMoveTankPressed?.Invoke(-8f)));
        moveBox.AddChild(MakeSmallButton("▶", () => OnMoveTankPressed?.Invoke(8f)));
        flow.AddChild(moveBox);

        // Wind readout
        _windLabel = new Label
        {
            Text = "Viento: → 0.0",
            VerticalAlignment = VerticalAlignment.Center,
            CustomMinimumSize = new GodotVec2(105, 0)
        };
        _windLabel.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        flow.AddChild(_windLabel);

        // Weapon dropdown
        _weaponOption = new OptionButton
        {
            ClipText = true,
            CustomMinimumSize = new GodotVec2(185, 34),
            FocusMode = FocusModeEnum.None
        };
        _weaponOption.ItemSelected += idx =>
        {
            if (_syncingUi || _session == null) return;
            int id = _weaponOption.GetItemId((int)idx);
            OnWeaponSelected?.Invoke((WeaponId)id);
        };
        flow.AddChild(_weaponOption);

        // Quick utility buttons
        _shieldBtn = MakeActionButton("Escudo (0)", () => OnShieldPressed?.Invoke());
        _teleportBtn = MakeActionButton("Telep. (0)", () => OnTeleportPressed?.Invoke());
        flow.AddChild(_shieldBtn);
        flow.AddChild(_teleportBtn);

        // Prominent FIRE button
        _fireBtn = new Button
        {
            Text = "FUEGO (Espacio)",
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(148, 36)
        };
        _fireBtn.AddThemeFontSizeOverride("font_size", GameTheme.BaseFontSize - 1);
        _fireBtn.Pressed += () => OnFirePressed?.Invoke();
        flow.AddChild(_fireBtn);
    }

    public void Bind(ScorchedSession session)
    {
        _session = session;
        Refresh();
    }

    public void ApplyPalette(GamePalette p)
    {
        _palette = p;
        AddThemeStyleboxOverride("panel", GameTheme.MakePanelStyle(p.BgHeader, p.Border, p.HighContrastMode ? 2 : 1, 0, 8));
        _fireBtn.AddThemeStyleboxOverride("normal", GameTheme.MakePanelStyle(p.Danger, p.TextPrimary, 2, 6, 8));
        _fireBtn.AddThemeStyleboxOverride("hover", GameTheme.MakePanelStyle(p.Danger.Lightened(0.18f), p.Accent, 2, 6, 8));
        _fireBtn.AddThemeColorOverride("font_color", new Color("#FFFFFF"));
        _windLabel.AddThemeColorOverride("font_color", p.Accent);
        Refresh();
    }

    public void Refresh()
    {
        if (_session == null) return;
        _syncingUi = true;
        var tank = _session.ActiveTank;
        bool humanAiming = _session.Phase == TurnPhase.Aiming && !tank.IsAi && tank.Alive;

        _playerBadge.Text = $"{GameTheme.GetEmblemGlyph(tank.Emblem)} {tank.Name}" + (tank.IsAi ? " (IA)" : "");
        _playerBadge.AddThemeColorOverride("font_color",
            _palette.HighContrastMode ? new Color("#FFFFFF") : new Color(tank.ColorHex).Lightened(0.25f));
        _hpCreditsLabel.Text = $"HP {tank.Hp}/{tank.MaxHp}"
                               + (tank.ShieldHp > 0 ? $" · Esc {tank.ShieldHp}" : "")
                               + $" · Par {tank.ParachuteCount} · ${tank.Credits} · C {tank.Fuel:0}";

        _angleSlider.Value = Math.Round(tank.AngleDeg);
        _angleLabel.Text = $"Áng {Math.Round(tank.AngleDeg):0}°";
        _powerSlider.Value = Math.Round(tank.Power);
        _powerLabel.Text = $"Pot {Math.Round(tank.Power):0}%";

        string arrow = _session.Wind > 0.2f ? "→" : _session.Wind < -0.2f ? "←" : "·";
        _windLabel.Text = $"Viento {arrow} {Math.Abs(_session.Wind):0.0}";

        // Rebuild weapon selector items for active tank
        _weaponOption.Clear();
        int selectedIndex = 0;
        int itemIdx = 0;
        foreach (var w in WeaponCatalog.Weapons)
        {
            if (w.Category == WeaponCategory.Utility) continue;
            int ammo = tank.GetAmmo(w.Id);
            if (!w.Unlimited && ammo <= 0) continue;
            string text = w.Unlimited ? $"{w.Name} (∞)" : $"{w.Name} (×{ammo})";
            _weaponOption.AddItem(text, (int)w.Id);
            if (w.Id == tank.SelectedWeapon) selectedIndex = itemIdx;
            itemIdx++;
        }
        if (_weaponOption.ItemCount > 0) _weaponOption.Selected = selectedIndex;

        int shieldQty = tank.GetAmmo(WeaponId.DeflectorShield);
        int teleQty = tank.GetAmmo(WeaponId.Teleport);
        _shieldBtn.Text = $"Escudo ({shieldQty})";
        _shieldBtn.Disabled = !humanAiming || shieldQty <= 0;
        _teleportBtn.Text = _session.TeleportTargetMode ? "Clic mapa..." : $"Telep. ({teleQty})";
        _teleportBtn.Disabled = !humanAiming || teleQty <= 0;

        _angleSlider.Editable = humanAiming;
        _powerSlider.Editable = humanAiming;
        _weaponOption.Disabled = !humanAiming;
        _fireBtn.Disabled = !humanAiming;

        _syncingUi = false;
    }

    private void StepAim(float dAngle, float dPower)
    {
        if (_session == null || _session.Phase != TurnPhase.Aiming || _session.ActiveTank.IsAi) return;
        float a = Math.Clamp((float)_angleSlider.Value + dAngle, 0f, 180f);
        float p = Math.Clamp((float)_powerSlider.Value + dPower, SimulationConstants.MinPower, SimulationConstants.MaxPower);
        OnAimEdited?.Invoke(a, p);
    }

    private static Button MakeSmallButton(string label, Action onClick)
    {
        var btn = new Button
        {
            Text = label,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(28, 28)
        };
        btn.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        btn.Pressed += onClick;
        return btn;
    }

    private static Button MakeActionButton(string label, Action onClick)
    {
        var btn = new Button
        {
            Text = label,
            FocusMode = FocusModeEnum.None,
            CustomMinimumSize = new GodotVec2(98, 34)
        };
        btn.AddThemeFontSizeOverride("font_size", GameTheme.SmallFontSize);
        btn.Pressed += onClick;
        return btn;
    }
}
