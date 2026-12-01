using Content.Shared._CE.Paper;
using Content.Shared.Containers.ItemSlots;
using Content.Shared.Paper;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// What a paper in an accounting desk is, for both the desk window and the desk logic.
/// </summary>
public sealed partial class CEFormSystem : EntitySystem
{
    [Dependency] private ItemSlotsSystem _itemSlots = default!;

    [Dependency] private EntityQuery<CEFormComponent> _formQuery = default!;
    [Dependency] private EntityQuery<PaperComponent> _paperQuery = default!;
    [Dependency] private EntityQuery<CEPaperSignaturesComponent> _signaturesQuery = default!;

    public EntityUid? GetDeskPaper(Entity<CEAccountingDeskComponent> desk)
    {
        var item = _itemSlots.GetItemOrNull(desk.Owner, desk.Comp.PaperSlotId);
        return item != null && _paperQuery.HasComp(item.Value) ? item : null;
    }

    /// <summary>
    /// A clean sheet: no text, stamps, signatures or form on it.
    /// </summary>
    public bool IsBlank(EntityUid paper)
    {
        return _paperQuery.TryComp(paper, out var comp) &&
               string.IsNullOrEmpty(comp.Content) &&
               comp.StampedBy.Count == 0 &&
               !comp.EditingDisabled &&
               !_formQuery.HasComp(paper) &&
               !IsSigned(paper);
    }

    /// <summary>
    /// A form goes back to a clean sheet only while nothing is signed or stamped on it.
    /// </summary>
    public bool CanReset(EntityUid paper)
    {
        return !IsSigned(paper) && _paperQuery.TryComp(paper, out var comp) && comp.StampedBy.Count == 0;
    }

    public bool IsSigned(EntityUid paper)
    {
        return _signaturesQuery.TryComp(paper, out var signatures) && signatures.Signatures.Count > 0;
    }
}
