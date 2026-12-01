using System.Linq;
using Content.Shared.Examine;

namespace Content.Shared._CE.Paper;

/// <summary>
/// Shows who has signed a paper when it is examined.
/// </summary>
public sealed partial class CEPaperSignaturesSystem : EntitySystem
{
    [SubscribeLocalEvent]
    private void OnExamined(Entity<CEPaperSignaturesComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange || ent.Comp.Signatures.Count == 0)
            return;

        var names = string.Join(", ", ent.Comp.Signatures.Select(signature => signature.Name));
        args.PushMarkup(Loc.GetString("ce-paper-examine-signed", ("names", names)));
    }
}
