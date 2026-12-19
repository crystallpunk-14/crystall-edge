using Content.Server._CE.GameTicking.Components;
using Content.Shared._CE.DayCycle;
using Content.Shared._CE.Murk.Components;

namespace Content.Server._CE.GameTicking;

public sealed partial class CEMurkConsumingRuleSystem
{
    [Dependency] private CEDayCycleSystem _dayCycle = default!;

    /// <summary>
    /// Moves the safe zone with the time of day: it opens towards the sphere's murk boundary after dawn
    /// and closes back to its night size by sunset.
    /// </summary>
    private void UpdateDayCycleZone(
        CEMurkConsumingRuleComponent component,
        Entity<CEMurkSourceComponent> source,
        CEMurkLusconSphereComponent sphere,
        float nightMultiplier)
    {
        if (sphere.BaseIntensity is not { } baseIntensity)
            return;

        var target = baseIntensity * nightMultiplier;

        if (TryComp<CEMurkBoundaryComponent>(source, out var boundary)
            && Transform(source).MapUid is { } map
            && _dayCycle.TryGetDaylightProgress(map, out var daylight))
        {
            // Source intensity is negative: it dispels the murk.
            target = MathHelper.Lerp(target, -boundary.Radius, component.DayMaxOpening * GetDayOpening(component, daylight));
        }

        SetIntensity(source, target, component.IntensityWriteThreshold);
    }

    /// <summary>
    /// How far the safe zone is open, 0 (night size) to 1 (day size), at the given share of the daylight.
    /// </summary>
    private static float GetDayOpening(CEMurkConsumingRuleComponent component, float daylight)
    {
        if (daylight < component.DayExpandEnd)
            return daylight / component.DayExpandEnd;

        if (daylight <= component.DayShrinkStart)
            return 1f;

        return (1f - daylight) / (1f - component.DayShrinkStart);
    }

    /// <summary>
    /// Pulls the safe zone from the size it had when the ritual started into the current ritual pulse.
    /// </summary>
    private void UpdateRitualZone(
        CEMurkConsumingRuleComponent component,
        Entity<CEMurkSourceComponent> source,
        CEMurkLusconSphereComponent sphere)
    {
        if (sphere.BaseIntensity is not { } baseIntensity)
            return;

        var target = baseIntensity * component.RitualPulseMultiplier;

        var collapse = 1f;
        if (component.RitualStartTime is { } start && component.RitualCollapseDuration > TimeSpan.Zero)
            collapse = Math.Clamp((float) ((Timing.CurTime - start) / component.RitualCollapseDuration), 0f, 1f);

        if (collapse >= 1f || component.RitualStartIntensity is not { } from)
        {
            SetIntensity(source, target, 0f);
            return;
        }

        SetIntensity(source, MathHelper.Lerp(from, target, collapse), component.IntensityWriteThreshold);
    }
}
