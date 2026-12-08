using Content.Server._CE.Procedural.Environs.Buffer;

namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// One generation step, selected in YAML via <c>!type:</c>. The pipeline sorts the steps of the map and of its
/// modifiers by <see cref="CEEnvironsPhase"/>, keeping their listed order inside a phase.
/// </summary>
[ImplicitDataDefinitionForInheritors]
public abstract partial class CEEnvironsStep
{
    /// <summary>
    /// Moves the step out of its usual phase, e.g. a scatter of mobs into <see cref="CEEnvironsPhase.Population"/>.
    /// </summary>
    [DataField]
    public CEEnvironsPhase? Phase;

    /// <summary>
    /// Exact levels to work on. With no level filter at all the step works on every level.
    /// </summary>
    [DataField]
    public List<int>? Levels;

    [DataField]
    public int? MinLevel;

    [DataField]
    public int? MaxLevel;

    protected abstract CEEnvironsPhase DefaultPhase { get; }

    public CEEnvironsPhase GetPhase() => Phase ?? DefaultPhase;

    /// <summary>
    /// Runs the step on the levels its filter picks, out of the levels the context already narrowed to (all at the top).
    /// </summary>
    public void Run(CEEnvironsContext context)
    {
        IEnumerable<CEEnvironsLevel> available = context.Levels.Count > 0 ? context.Levels : context.Buffer.Levels.Values;
        Apply(context with { Levels = SelectLevels(available) });
    }

    protected abstract void Apply(CEEnvironsContext context);

    private List<CEEnvironsLevel> SelectLevels(IEnumerable<CEEnvironsLevel> available)
    {
        var result = new List<CEEnvironsLevel>();
        foreach (var level in available)
        {
            var z = level.Z;
            if (Levels is not null && !Levels.Contains(z))
                continue;

            if (MinLevel is { } min && z < min || MaxLevel is { } max && z > max)
                continue;

            result.Add(level);
        }

        return result;
    }
}

public enum CEEnvironsPhase : byte
{
    Relief,
    Biome,
    Dungeon,
    Places,
    Paths,
    Resources,
    Population,
    Finish,
}
