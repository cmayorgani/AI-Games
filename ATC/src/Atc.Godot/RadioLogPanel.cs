using System;
using System.Linq;
using Atc.Simulation;
using Godot;

namespace Atc.GodotUi;

public partial class RadioLogPanel : PanelContainer
{
    private RichTextLabel _logLabel = null!;
    private OptionButton _filterSelector = null!;
    private Button _fixReadbackBtn = null!;
    private int _lastCount = -1;
    private int _filterMode; // 0=Todos, 1=Seleccionado, 2=Prioritarios
    private string? _selectedCallsign;
    private RadarPalette _palette = RadarTheme.MilitaryP31;
    private AtcSession? _lastSession;

    public event Action? CorrectReadbackRequested;

    public override void _Ready()
    {
        CustomMinimumSize = new Godot.Vector2(0, 96);
        var vbox = new VBoxContainer();
        AddChild(vbox);

        var headerRow = new HBoxContainer();
        headerRow.AddThemeConstantOverride("separation", 6);
        vbox.AddChild(headerRow);

        var header = new Label
        {
            Text = "RADIO LOG  ·  FRECUENCIA TÁCTICA",
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        header.AddThemeFontSizeOverride("font_size", 12);
        headerRow.AddChild(header);

        _filterSelector = new OptionButton();
        _filterSelector.AddItem("Todos");
        _filterSelector.AddItem("Seleccionado");
        _filterSelector.AddItem("Prioritarios");
        _filterSelector.ItemSelected += idx =>
        {
            _filterMode = (int)idx;
            _lastCount = -1;
            if (_lastSession != null)
            {
                UpdateFromSession(_lastSession, _selectedCallsign);
            }
        };
        headerRow.AddChild(_filterSelector);

        _fixReadbackBtn = new Button
        {
            Text = "Corregir Colación (K)",
            TooltipText = "Rectificar el error de colación del vuelo seleccionado (+75 pts)"
        };
        _fixReadbackBtn.Pressed += () => CorrectReadbackRequested?.Invoke();
        headerRow.AddChild(_fixReadbackBtn);

        _logLabel = new RichTextLabel
        {
            BbcodeEnabled = true,
            ScrollFollowing = true,
            FitContent = false,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };
        _logLabel.AddThemeFontSizeOverride("normal_font_size", 13);
        vbox.AddChild(_logLabel);
    }

    public void SetCompactHeight(float uiScale)
    {
        CustomMinimumSize = new Godot.Vector2(0, uiScale >= 1.5f ? 62f : 96f);
    }

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 6));
        _lastCount = -1;
    }

    public void UpdateFromSession(AtcSession session, string? selectedCallsign = null)
    {
        _lastSession = session;
        if (!string.Equals(_selectedCallsign, selectedCallsign, StringComparison.OrdinalIgnoreCase))
        {
            _selectedCallsign = selectedCallsign;
            if (_filterMode == 1)
            {
                _lastCount = -1;
            }
        }

        _fixReadbackBtn.Text = session.PendingReadbackErrorsCount > 0
            ? $"Corregir Colación ({session.PendingReadbackErrorsCount}) [K]"
            : "Corregir Colación (K)";
        _fixReadbackBtn.Disabled = session.PendingReadbackErrorsCount == 0;

        var history = session.Radio.History;
        if (history.Count == _lastCount)
        {
            return;
        }

        _lastCount = history.Count;
        var filtered = history.AsEnumerable();
        if (_filterMode == 1 && !string.IsNullOrWhiteSpace(_selectedCallsign))
        {
            filtered = filtered.Where(m => string.Equals(m.Callsign, _selectedCallsign, StringComparison.OrdinalIgnoreCase));
        }
        else if (_filterMode == 2)
        {
            filtered = filtered.Where(m => m.IsPriority || m.IsReadbackError);
        }

        var lines = filtered.TakeLast(18).Select(FormatLine);
        _logLabel.Text = string.Join("\n", lines);
    }

    private string FormatLine(RadioMessage msg)
    {
        int m = (int)(msg.TimeSeconds / 60);
        int s = (int)(msg.TimeSeconds % 60);
        string color = msg.IsReadbackError
            ? _palette.Warning.ToHtml(false)
            : msg.IsPriority
                ? _palette.Critical.ToHtml(false)
                : msg.Speaker switch
                {
                    RadioSpeaker.Atc => _palette.Selected.ToHtml(false),
                    RadioSpeaker.Pilot => _palette.PrimaryPhosphor.ToHtml(false),
                    _ => _palette.TextMuted.ToHtml(false)
                };
        string tag = msg.IsReadbackError ? " [VERIFICAR COLACIÓN]" : "";
        return $"[color=#{_palette.TextMuted.ToHtml(false)}]{m:00}:{s:00}[/color] [color=#{color}][b]{msg.Speaker}→{msg.Callsign}:[/b] {msg.Text}{tag}[/color]";
    }
}
