namespace Content.Server._CE.Procedural.Environs.Steps;

/// <summary>
/// Runs <see cref="Steps"/> once per position of <see cref="Point"/>, re-centered on it. Each position has its own seed,
/// the same on every level, so copies differ from each other but line up across levels.
/// </summary>
public sealed partial class AtPoint : CEEnvironsStep
{
    private static readonly ISawmill Sawmill = Logger.GetSawmill("ce.environs");

    [DataField(required: true)]
    public string Point = string.Empty;

    /// <summary>
    /// Nested steps; their own level filters apply, their phases don't.
    /// </summary>
    [DataField(required: true)]
    public List<CEEnvironsStep> Steps = new();

    protected override CEEnvironsPhase DefaultPhase => CEEnvironsPhase.Relief;

    protected override void Apply(CEEnvironsContext context)
    {
        if (context.Levels.Count == 0)
            return;

        if (!context.Points.TryGetValue(Point, out var positions))
        {
            Sawmill.Error($"{nameof(AtPoint)} references unknown point '{Point}'.");
            return;
        }

        for (var i = 0; i < positions.Count; i++)
        {
            var pointContext = context with { Center = positions[i], Seed = context.Seed + i * 7919 };
            foreach (var step in Steps)
            {
                step.Run(pointContext);
            }
        }
    }
}
