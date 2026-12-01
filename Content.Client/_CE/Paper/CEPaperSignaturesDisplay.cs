using Content.Client.Resources;
using Content.Shared._CE.Paper;
using Robust.Client.ResourceManagement;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._CE.Paper;

/// <summary>
/// The signatures under the text of a paper, written in a calligraphic hand.
/// </summary>
public sealed partial class CEPaperSignaturesDisplay : BoxContainer
{
    private const string SignatureFont = "/Fonts/_CE/MarckScript/MarckScript-Regular.ttf";
    private const int SignatureFontSize = 26;
    private static readonly Color InkColor = Color.FromHex("#1f2a5c");

    [Dependency] private IResourceCache _resourceCache = default!;

    public CEPaperSignaturesDisplay()
    {
        IoCManager.InjectDependencies(this);

        Orientation = LayoutOrientation.Vertical;
        HorizontalAlignment = HAlignment.Right;
        Margin = new Thickness(12, 8, 24, 8);
        Visible = false;
    }

    public void SetSignatures(IReadOnlyList<CEPaperSignature> signatures)
    {
        RemoveAllChildren();
        Visible = signatures.Count > 0;

        var font = _resourceCache.GetFont(SignatureFont, SignatureFontSize);

        foreach (var signature in signatures)
        {
            var box = new BoxContainer
            {
                Orientation = LayoutOrientation.Vertical,
                HorizontalAlignment = HAlignment.Right,
                Margin = new Thickness(0, 4),
            };

            box.AddChild(new Label
            {
                Text = signature.Name,
                FontOverride = font,
                FontColorOverride = InkColor,
                HorizontalAlignment = HAlignment.Right,
            });

            AddChild(box);
        }
    }
}
