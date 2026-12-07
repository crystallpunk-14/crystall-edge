using Content.Shared._CE.Trade;
using Content.Shared._CE.Trade.Components;
using Robust.Client.GameObjects;

namespace Content.Client._CE.Trade;

public sealed partial class CEShowcaseSystem : CESharedShowcaseSystem
{
    [Dependency] private SpriteSystem _sprite = default!;

    [Dependency] private EntityQuery<CEShowcaseDisplayComponent> _displayQuery = default!;
    [Dependency] private EntityQuery<SpriteComponent> _spriteQuery = default!;

    private readonly HashSet<EntityUid> _outdated = new();
    private readonly List<EntityUid> _drawn = new();

    [SubscribeLocalEvent]
    private void OnAfterHandleState(Entity<CEShowcaseDisplayComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        _outdated.Add(ent);
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        if (_outdated.Count == 0)
            return;

        foreach (var uid in _outdated)
        {
            if (!_displayQuery.TryComp(uid, out var display) || TryDraw((uid, display)))
                _drawn.Add(uid);
        }

        foreach (var uid in _drawn)
        {
            _outdated.Remove(uid);
        }

        _drawn.Clear();
    }

    /// <summary>
    /// Copies the sprite of the shown item onto the display. Fails while the item hasn't arrived from the server.
    /// </summary>
    private bool TryDraw(Entity<CEShowcaseDisplayComponent> ent)
    {
        if (ent.Comp.Item is not { } item
            || !_spriteQuery.TryComp(item, out var source)
            || !_spriteQuery.TryComp(ent, out var sprite))
            return false;

        _sprite.CopySprite((item, source), (ent.Owner, sprite));
        _sprite.SetScale((ent.Owner, sprite), ent.Comp.Scale);
        _sprite.SetRotation((ent.Owner, sprite), Angle.Zero);
        sprite.NoRotation = true;
        _sprite.SetVisible((ent.Owner, sprite), true);
        return true;
    }
}
