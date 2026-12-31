using System;
using System.Collections.Generic;
using Godot;
using Pinball.Simulation;
using GodotVec2 = Godot.Vector2;

namespace Pinball.GodotUi;

/// <summary>
/// Panel lateral derecho Dot-Matrix Display (DMD) con marcador gigante,
/// multiplicador, luces A-I-G, banco de 4 Drop Targets, Ball Save, avisos de Tilt
/// y barra de carga del émbolo (Plunger).
/// </summary>
public partial class DmdPanel : PanelContainer
{
    private PinballPalette _palette = GameTheme.NeonArcade1985;
    private PanelContainer _dmdScreen = null!;
    private Label _dmdTitle = null!;
    private Label _dmdSub = null!;
    private Label _scoreValue = null!;
    private Label _highScoreValue = null!;
    private Label _ballValue = null!;
    private Label _multValue = null!;
    private Label _ballSaveLabel = null!;
    private Label _kickbackLabel = null!;
    private ProgressBar _plungerBar = null!;
    private readonly List<PanelContainer> _laneBoxes = new();
    private readonly List<Label> _laneLabels = new();
    private readonly List<PanelContainer> _targetBoxes = new();
    private readonly List<PanelContainer> _tiltPips = new();

    public event Action<bool>? LaunchButtonStateChanged;
    public event Action? NudgeButtonPressed;

    public override void _Ready()
    {
        CustomMinimumSize = new GodotVec2(310f, 0f);
        SizeFlagsVertical = SizeFlags.ExpandFill;

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };
        AddChild(scroll);

        var root = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        root.AddThemeConstantOverride("separation", 10);
        scroll.AddChild(root);

        // Pantalla DMD gigante
        _dmdScreen = new PanelContainer();
        root.AddChild(_dmdScreen);
        var dmdVbox = new VBoxContainer();
        dmdVbox.AddThemeConstantOverride("separation", 2);
        _dmdScreen.AddChild(dmdVbox);

        _dmdTitle = new Label
        {
            Text = "PINBALL",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _dmdTitle.AddThemeFontSizeOverride("font_size", 24);
        dmdVbox.AddChild(_dmdTitle);

        _dmdSub = new Label
        {
            Text = "MESA ARCADE v1.0.0",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.Word
        };
        _dmdSub.AddThemeFontSizeOverride("font_size", 12);
        dmdVbox.AddChild(_dmdSub);

        // Puntuación / Récord
        root.AddChild(new Label { Text = "PUNTUACIÓN" });
        _scoreValue = new Label { Text = "0", HorizontalAlignment = HorizontalAlignment.Right };
        _scoreValue.AddThemeFontSizeOverride("font_size", 32);
        root.AddChild(_scoreValue);

        var hiRow = new HBoxContainer();
        hiRow.AddChild(new Label { Text = "RÉCORD:", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        _highScoreValue = new Label { Text = "0" };
        _highScoreValue.AddThemeFontSizeOverride("font_size", 18);
        hiRow.AddChild(_highScoreValue);
        root.AddChild(hiRow);

        root.AddChild(new HSeparator());

        // Bola y Multiplicador
        var statusRow = new HBoxContainer();
        statusRow.AddThemeConstantOverride("separation", 12);
        root.AddChild(statusRow);

        var ballCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        ballCol.AddChild(new Label { Text = "BOLA", HorizontalAlignment = HorizontalAlignment.Center });
        _ballValue = new Label { Text = "1 / 3", HorizontalAlignment = HorizontalAlignment.Center };
        _ballValue.AddThemeFontSizeOverride("font_size", 22);
        ballCol.AddChild(_ballValue);
        statusRow.AddChild(ballCol);

        var multCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        multCol.AddChild(new Label { Text = "MULT", HorizontalAlignment = HorizontalAlignment.Center });
        _multValue = new Label { Text = "x1", HorizontalAlignment = HorizontalAlignment.Center };
        _multValue.AddThemeFontSizeOverride("font_size", 22);
        multCol.AddChild(_multValue);
        statusRow.AddChild(multCol);

        // Carriles A-I-G
        root.AddChild(new Label { Text = "CARRILES A-I-G (+5,000 / +MULT)" });
        var laneRow = new HBoxContainer();
        laneRow.AddThemeConstantOverride("separation", 8);
        root.AddChild(laneRow);
        foreach (char c in new[] { 'A', 'I', 'G' })
        {
            var box = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var lbl = new Label { Text = c.ToString(), HorizontalAlignment = HorizontalAlignment.Center };
            lbl.AddThemeFontSizeOverride("font_size", 18);
            box.AddChild(lbl);
            laneRow.AddChild(box);
            _laneBoxes.Add(box);
            _laneLabels.Add(lbl);
        }

        // 4 Drop Targets
        root.AddChild(new Label { Text = "BLANCOS ABATIBLES (MULTIBOLA)" });
        var targetRow = new HBoxContainer();
        targetRow.AddThemeConstantOverride("separation", 6);
        root.AddChild(targetRow);
        for (int i = 0; i < 4; i++)
        {
            var box = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new GodotVec2(0, 26) };
            box.AddChild(new Label { Text = $"T{i + 1}", HorizontalAlignment = HorizontalAlignment.Center });
            targetRow.AddChild(box);
            _targetBoxes.Add(box);
        }

        // Ball Save, Kickback & Tilt
        _ballSaveLabel = new Label
        {
            Text = "BALL SAVE: LISTO (8.0s)",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        root.AddChild(_ballSaveLabel);

        _kickbackLabel = new Label
        {
            Text = "KICKBACK (IZQ): APAGADO",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        root.AddChild(_kickbackLabel);

        var tiltRow = new HBoxContainer();
        tiltRow.AddThemeConstantOverride("separation", 6);
        tiltRow.AddChild(new Label { Text = "AVISOS TILT:", SizeFlagsHorizontal = SizeFlags.ExpandFill });
        for (int i = 0; i < 3; i++)
        {
            var pip = new PanelContainer { CustomMinimumSize = new GodotVec2(24, 18) };
            tiltRow.AddChild(pip);
            _tiltPips.Add(pip);
        }
        root.AddChild(tiltRow);

        root.AddChild(new HSeparator());

        // Émbolo / Plunger
        root.AddChild(new Label { Text = "ÉMBOLO (ESPACIO / ↓)" });
        _plungerBar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 100,
            Value = 0,
            ShowPercentage = true,
            CustomMinimumSize = new GodotVec2(0, 24)
        };
        root.AddChild(_plungerBar);

        var actionsRow = new HBoxContainer();
        actionsRow.AddThemeConstantOverride("separation", 6);
        root.AddChild(actionsRow);

        var launchBtn = new Button { Text = "MANTENER LANZAR", SizeFlagsHorizontal = SizeFlags.ExpandFill };
        launchBtn.ButtonDown += () => LaunchButtonStateChanged?.Invoke(true);
        launchBtn.ButtonUp += () => LaunchButtonStateChanged?.Invoke(false);
        actionsRow.AddChild(launchBtn);

        var nudgeBtn = new Button { Text = "NUDGE (X)" };
        nudgeBtn.Pressed += () => NudgeButtonPressed?.Invoke();
        actionsRow.AddChild(nudgeBtn);

        var helpLbl = new Label
        {
            AutowrapMode = TextServer.AutowrapMode.Word,
            Text = "Flippers: Z / ← / Shift-Izq  ·  M / / / → / Shift-Der\nLanzar: Espacio / ↓  ·  Nudge: X / ↑  ·  Pausa: P / Esc"
        };
        helpLbl.AddThemeFontSizeOverride("font_size", 11);
        root.AddChild(helpLbl);

        ApplyPalette(_palette);
    }

    public void ApplyPalette(PinballPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.Surface, palette.Border, 2, 6, 10));
        _dmdScreen.AddThemeStyleboxOverride("panel", GameTheme.MakeBox(palette.DmdBg, palette.PrimaryAccent, 2, 5, 10));
        _dmdTitle.AddThemeColorOverride("font_color", palette.DmdGlow);
        _dmdSub.AddThemeColorOverride("font_color", palette.PrimaryAccent);
        _scoreValue.AddThemeColorOverride("font_color", palette.PrimaryAccent);
        _highScoreValue.AddThemeColorOverride("font_color", palette.Warning);
        _multValue.AddThemeColorOverride("font_color", palette.SecondaryAccent);
    }

    public void UpdateFromSession(PinballSession session)
    {
        _dmdTitle.Text = session.IsTilted
            ? "¡TILT!"
            : (session.DmdMessageTimer > 0.0 ? session.DmdMessage : (session.IsMultiballActive ? "¡MULTIBOLA!" : "¡EN JUEGO!"));
        _dmdSub.Text = session.IsTilted
            ? "ESPERA A QUE CAIGA LA BOLA"
            : (session.DmdMessageTimer > 0.0 ? session.DmdSubMessage : $"BOLAS ACTIVAS: {session.Balls.Count}");

        _dmdTitle.AddThemeColorOverride("font_color", session.IsTilted ? _palette.Critical : _palette.DmdGlow);

        _scoreValue.Text = $"{session.Score:N0}";
        _highScoreValue.Text = $"{session.HighScore:N0}";
        _ballValue.Text = session.IsGameOver ? "FIN" : $"{session.CurrentBallNumber} / {PinballSession.TotalBallsPerGame + session.ExtraBalls}";
        _multValue.Text = $"x{session.Multiplier}";

        for (int i = 0; i < _laneBoxes.Count && i < session.Rollovers.Count; i++)
        {
            bool lit = session.Rollovers[i].IsLit;
            _laneBoxes[i].AddThemeStyleboxOverride("panel", GameTheme.MakeBox(
                lit ? _palette.RolloverLit : _palette.SurfaceElevated,
                lit ? _palette.BallHighlight : _palette.Border, 1, 4, 4));
            _laneLabels[i].AddThemeColorOverride("font_color", lit ? _palette.DmdBg : _palette.TextMuted);
        }

        for (int i = 0; i < _targetBoxes.Count && i < session.DropTargets.Count; i++)
        {
            bool up = !session.DropTargets[i].IsDown;
            _targetBoxes[i].AddThemeStyleboxOverride("panel", GameTheme.MakeBox(
                up ? _palette.TargetColor : _palette.DmdBg,
                up ? _palette.BallHighlight : _palette.Border, 1, 3, 2));
        }

        if (session.BallSaveTimer > 0.0 && !session.IsTilted)
        {
            _ballSaveLabel.Text = $"BALL SAVE ACTIVO: {session.BallSaveTimer:0.0}s";
            _ballSaveLabel.AddThemeColorOverride("font_color", _palette.PrimaryAccent);
        }
        else if (session.HasBallInShooterLane)
        {
            _ballSaveLabel.Text = "BALL SAVE: LISTO (8.0s)";
            _ballSaveLabel.AddThemeColorOverride("font_color", _palette.TextMuted);
        }
        else
        {
            _ballSaveLabel.Text = "BALL SAVE: INACTIVO";
            _ballSaveLabel.AddThemeColorOverride("font_color", _palette.TextMuted.Darkened(0.25f));
        }

        if (session.KickbackLit && !session.IsTilted)
        {
            _kickbackLabel.Text = "KICKBACK (IZQ): ENCENDIDO ▲";
            _kickbackLabel.AddThemeColorOverride("font_color", _palette.PrimaryAccent);
        }
        else if (session.KickbackFlashTimer > 0.0)
        {
            _kickbackLabel.Text = "KICKBACK (IZQ): ¡DISPARADO!";
            _kickbackLabel.AddThemeColorOverride("font_color", _palette.Warning);
        }
        else
        {
            _kickbackLabel.Text = "KICKBACK (IZQ): APAGADO";
            _kickbackLabel.AddThemeColorOverride("font_color", _palette.TextMuted.Darkened(0.25f));
        }

        for (int i = 0; i < _tiltPips.Count; i++)
        {
            bool active = session.IsTilted || i < session.TiltWarnings;
            Color col = session.IsTilted ? _palette.Critical : (active ? _palette.Warning : _palette.SurfaceElevated);
            _tiltPips[i].AddThemeStyleboxOverride("panel", GameTheme.MakeBox(col, _palette.Border, 1, 3, 2));
        }

        _plungerBar.Value = session.PlungerCharge * 100.0;
    }
}
