using System.Numerics;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

// Partial of the upstream class, so the namespace has to match it.
namespace Content.Client.Lobby.UI;

public sealed partial class CharacterPickerButton
{
    /// <summary>
    /// Greys out the character and draws an icon over its preview. Call before the button is added to the UI:
    /// the preview is cleared if it leaves the tree.
    /// </summary>
    public void CESetJoinRefusal(Texture icon, string tooltip)
    {
        var preview = View;
        var holder = new Control();

        InternalHBox.RemoveChild(preview);
        holder.AddChild(preview);
        holder.AddChild(new TextureRect
        {
            Texture = icon,
            Stretch = TextureRect.StretchMode.Scale,
            SetSize = new Vector2(48, 48),
            // The preview margins are lopsided, share them to center on the character.
            Margin = preview.Margin,
            HorizontalAlignment = HAlignment.Center,
            VerticalAlignment = VAlignment.Center,
            MouseFilter = MouseFilterMode.Ignore,
        });
        InternalHBox.AddChild(holder);
        holder.SetPositionFirst();

        preview.Modulate = Color.FromHex("#606060");
        DescriptionLabel.FontColorOverride = Color.Gray;
        ToolTip = tooltip;
    }
}
