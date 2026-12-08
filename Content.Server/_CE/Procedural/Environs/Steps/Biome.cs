using Content.Server._CE.Procedural.Environs.Buffer;
using Content.Server._CE.Procedural.Environs.Masks;
using Content.Shared.Parallax.Biomes;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Dresses every floor cell passing <see cref="Mask"/> with a biome template: tile variants, decals and one entity.
/// Rock keeps its place; the biome only repaints the floor under it.
/// </summary>
public sealed partial class Biome : CEEnvironsStep
{
    private static readonly Entity<MapGridComponent>? NoGrid = null;

    [DataField(required: true)]
    public ProtoId<BiomeTemplatePrototype> Template;

    [DataField]
    public List<CEEnvironsMask> Mask = new();

    /// <summary>
    /// Added to the step's seed to decorrelate biomes that would otherwise share a pattern.
    /// </summary>
    [DataField]
    public int Seed;

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Biome;

    protected override void Apply(CEEnvironsContext context)
    {
        var layers = context.Prototype.Index(Template).Layers;
        var seed = context.Seed + Seed;

        foreach (var level in context.Levels)
        {
            foreach (var i in context.Cells(level, Mask))
            {
                if (!level.Land(i))
                    continue;

                var indices = context.Buffer.Position(i);
                if (!context.Biome.TryGetTile(indices, layers, seed, NoGrid, out var tile))
                    continue;

                level.SetTile(i, tile.Value);
                if (level.Rock(i))
                    continue;

                if (context.Biome.TryGetDecals(indices, layers, seed, NoGrid, out var decals))
                {
                    foreach (var decal in decals)
                    {
                        level.AddDecal(i, new CEEnvironsDecal(decal.ID, decal.Position));
                    }
                }

                if (context.Biome.TryGetEntity(indices, layers, tile.Value, seed, NoGrid, out var entity))
                    level.SetEntity(i, entity);
            }
        }
    }
}
