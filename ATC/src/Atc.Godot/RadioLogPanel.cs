using System.Linq;
using Atc.Simulation;
using Godot;

namespace Atc.GodotUi;

public partial class RadioLogPanel : PanelContainer
{
    private RichTextLabel _logLabel = null!;
    private int _lastCount = -1;
    private RadarPalette _palette = RadarTheme.MilitaryP31;

    public override void _Ready()
    {
        CustomMinimumSize = new Godot.Vector2(0, 84);
        var vbox = new VBoxContainer();
        AddChild(vbox);

        var header = new Label
        {
            Text = "RADIO LOG  ·  FRECUENCIA TÁCTICA (cola de colación y alertas)"
        };
        header.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(header);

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

    public void ApplyPalette(RadarPalette palette)
    {
        _palette = palette;
        AddThemeStyleboxOverride("panel", RadarTheme.MakeBox(palette.Surface, palette.Border, 1, 4, 6));
        _lastCount = -1;
    }

    public void UpdateFromSession(AtcSession session)
    {
        var history = session.Radio.History;
        if (history.Count == _lastCount)
        {
            return;
        }

        _lastCount = history.Count;
        var lines = history.TakeLast(18).Select(FormatLine);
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
