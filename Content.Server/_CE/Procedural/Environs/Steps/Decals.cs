using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Shared.Decals;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Puts one random decal of <see cref="Ids"/> on free walkable cells passing <see cref="Mask"/>, each with <see cref="Chance"/>.
/// </summary>
public sealed partial class Decals : CEEnvironsStep
{
    [DataField(required: true)]
    public List<ProtoId<DecalPrototype>> Ids = new();

    [DataField(required: true)]
    public float Chance;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Finish;

    protected override void Apply(CEEnvironsContext context)
    {
        if (Ids.Count == 0)
            return;

        var random = context.CreateRandom();
        foreach (var level in context.Levels)
        {
            foreach (var i in context.Cells(level, Mask))
            {
                if (!level.Walkable(i) || level.Entities[i] is not null || !random.Prob(Chance))
                    continue;

                level.AddDecal(i, new CEEnvironsDecal(random.Pick(Ids), context.Buffer.Position(i)));
            }
        }
    }
}
