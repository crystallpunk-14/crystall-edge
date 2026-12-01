using Content.Shared._CE.Mail;
using Robust.Client.GameObjects;
using Robust.Client.Player;

namespace Content.Client._CE.Mail;

/// <summary>
///     Blinks every mailbox while the local character has parcels waiting.
/// </summary>
public sealed partial class CEMailboxVisualsSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var pending = HasComp<CEMailPendingComponent>(_player.LocalEntity);

        var query = EntityQueryEnumerator<CEMailboxComponent, SpriteComponent>();
        while (query.MoveNext(out var uid, out _, out var sprite))
        {
            _sprite.LayerSetVisible((uid, sprite), CEMailboxVisualLayers.Alert, pending);
        }
    }
}
