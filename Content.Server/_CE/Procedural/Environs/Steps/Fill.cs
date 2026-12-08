using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Shared.Maps;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Writes <see cref="Tile"/> and/or <see cref="Entity"/> into every cell passing <see cref="Mask"/>, never into roads,
/// rooms or corridors: veins, rivers, thickets.
/// </summary>
public sealed partial class Fill : CEEnvironsStep
{
    [DataField]
    public EntProtoId? Entity;

    [DataField]
    public ProtoId<ContentTileDefinition>? Tile;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    /// <summary>
    /// Share of matching cells that get filled.
    /// </summary>
    [DataField]
    public float Chance = 1f;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Resources;

    protected override void Apply(CEEnvironsContext context)
    {
        var random = context.CreateRandom();
        foreach (var level in context.Levels)
        {
            foreach (var i in context.Cells(level, Mask))
            {
                if (level.Zones[i] is CEEnvironsZone.Road or CEEnvironsZone.Room or CEEnvironsZone.Corridor)
                    continue;

                if (Chance < 1f && !random.Prob(Chance))
                    continue;

                if (Tile is { } tile)
                    level.SetTile(i, context.GetTile(tile, random));

                if (Entity is { } entity && level.Land(i))
                    level.SetEntity(i, entity);
            }
        }
    }
}
