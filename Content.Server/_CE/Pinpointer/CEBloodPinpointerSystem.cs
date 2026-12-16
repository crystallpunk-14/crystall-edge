using Content.Shared._CE.Pinpointer;
using Content.Shared.Chemistry.EntitySystems;
using Content.Shared.Forensics.Components;
using Content.Shared.Forensics.Systems;
using Content.Shared.Interaction;

namespace Content.Server._CE.Pinpointer;

public sealed partial class CEBloodPinpointerSystem : EntitySystem
{
    [Dependency] private SharedSolutionContainerSystem _solutionContainer = default!;
    [Dependency] private ForensicsSystem _forensics = default!;

    [SubscribeLocalEvent]
    private void OnAfterInteract(Entity<CEBloodPinpointerComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || !args.CanReach || args.Target is not { } target)
            return;

        if (!TryComp<CEPinpointerComponent>(ent, out var pinpointer))
            return;

        var samples = new HashSet<string>();
        foreach (var (_, soln) in _solutionContainer.EnumerateSolutions(target))
        {
            samples.UnionWith(_forensics.GetSolutionsDNA(soln.Comp.Solution));
        }

        if (samples.Count == 0)
            return;

        args.Handled = true;
        pinpointer.Target = samples.Count == 1 ? FindOwner(samples) : null;
    }

    private EntityUid? FindOwner(HashSet<string> samples)
    {
        var query = EntityQueryEnumerator<DnaComponent>();
        while (query.MoveNext(out var uid, out var dna))
        {
            if (dna.DNA != null && samples.Contains(dna.DNA))
                return uid;
        }

        return null;
    }
}
