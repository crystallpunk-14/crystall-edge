namespace Content.Shared._CE.Footprints;

/// <summary>
/// Raised on the entity that left a footprint: the walker, or the body dragged along the floor.
/// </summary>
/// <param name="Print">The footprint entity.</param>
/// <param name="Lying">The entity was lying, so the print is a drag smear.</param>
[ByRefEvent]
public readonly record struct CEFootprintLeftEvent(EntityUid Print, bool Lying);

/// <summary>
/// Raised on a bleeding entity whose blood landed in a stain: a splatter print, or a puddle.
/// </summary>
[ByRefEvent]
public readonly record struct CEBloodStainedEvent(EntityUid Stain);

/// <summary>
/// Raised on a footprint that merges into a puddle, just before it goes away.
/// </summary>
[ByRefEvent]
public readonly record struct CEFootprintMergedEvent(EntityUid Puddle);
