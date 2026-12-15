using Content.Shared._CE.RoundEnd;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._CE.RoundEnd;

/// <summary>
/// A faction of the round end window: its name, the score of its shared objectives, who is still in play
/// and every objective with a progress bar.
/// </summary>
public sealed class CERoundEndFactionCard : PanelContainer
{
    private static readonly Color CardColor = Color.FromHex("#2D2D3A");
    private static readonly Color BarBackground = Color.FromHex("#17171F");
    private static readonly Color Completed = Color.FromHex("#4C9A4C");
    private static readonly Color Failed = Color.FromHex("#A05050");

    public CERoundEndFactionCard(string name, Color color, CERoundEndObjective[] objectives, int alive, int total)
    {
        HorizontalExpand = true;
        PanelOverride = new StyleBoxFlat
        {
            BackgroundColor = CardColor,
            BorderColor = color,
            BorderThickness = new Thickness(0, 3, 0, 0),
        };

        var body = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            SeparationOverride = 4,
            Margin = new Thickness(8, 6),
        };
        AddChild(body);

        body.AddChild(new Label
        {
            Text = name,
            StyleClasses = { "LabelHeading" },
            FontColorOverride = CERoundEndColors.Readable(color),
            ClipText = true,
        });

        var done = 0;
        foreach (var objective in objectives)
        {
            if (objective.Completed)
                done++;
        }

        if (objectives.Length > 0)
        {
            body.AddChild(new Label
            {
                Text = $"{done} / {objectives.Length}",
                StyleClasses = { "LabelHeadingBigger" },
                HorizontalAlignment = Control.HAlignment.Center,
            });
        }
        else
        {
            body.AddChild(new Label
            {
                Text = Loc.GetString("ce-roundend-faction-no-objectives"),
                StyleClasses = { "LabelSubText" },
                HorizontalAlignment = Control.HAlignment.Center,
            });
        }

        body.AddChild(new Label
        {
            Text = Loc.GetString("ce-roundend-faction-in-play", ("alive", alive), ("total", total)),
            StyleClasses = { "LabelSubText" },
            HorizontalAlignment = Control.HAlignment.Center,
        });

        foreach (var objective in objectives)
        {
            body.AddChild(MakeObjective(objective));
        }
    }

    private static Control MakeObjective(CERoundEndObjective objective)
    {
        var box = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            HorizontalExpand = true,
            Margin = new Thickness(0, 4, 0, 0),
        };

        // RichTextLabel (not Label) so a long objective wraps inside the card instead of widening it.
        var text = new RichTextLabel { HorizontalExpand = true };
        text.SetMessage(Robust.Shared.Utility.FormattedMessage.FromUnformatted(objective.Name));
        box.AddChild(text);

        var bar = new ProgressBar
        {
            MinValue = 0,
            MaxValue = 1,
            Value = objective.Completed ? 1 : objective.Progress,
            HorizontalExpand = true,
            SetHeight = 16,
            BackgroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = BarBackground },
            ForegroundStyleBoxOverride = new StyleBoxFlat { BackgroundColor = objective.Completed ? Completed : Failed },
        };
        bar.AddChild(new Label
        {
            Text = objective.Completed
                ? Loc.GetString("ce-roundend-objective-completed")
                : Loc.GetString("ce-roundend-objective-failed", ("percent", (int) Math.Min(99f, objective.Progress * 100f))),
            StyleClasses = { "LabelSubText" },
            HorizontalAlignment = Control.HAlignment.Center,
            VerticalAlignment = Control.VAlignment.Center,
        });
        box.AddChild(bar);

        return box;
    }
}
