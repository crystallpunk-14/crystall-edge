using Content.Shared.Construction;
using Content.Shared.Examine;

namespace Content.Shared._CE.Lift.Conditions;

/// <summary>
/// Construction: the lift device's platform stands on the device's level, so taking the device apart can take the
/// platform with it (see <see cref="CELiftSystem.CanDismantle"/>).
/// </summary>
[DataDefinition]
public sealed partial class LiftPlatformHome : IGraphCondition
{
    public bool Condition(EntityUid uid, IEntityManager entityManager)
    {
        return entityManager.System<CELiftSystem>().CanDismantle(uid) == null;
    }

    public bool DoExamine(ExaminedEvent args)
    {
        var entityManager = IoCManager.Resolve<IEntityManager>();
        if (entityManager.System<CELiftSystem>().CanDismantle(args.Examined) is not { } reason)
            return false;

        args.PushMarkup(Loc.GetString(reason));
        return true;
    }

    public IEnumerable<ConstructionGuideEntry> GenerateGuideEntry()
    {
        yield return new ConstructionGuideEntry
        {
            Localization = "ce-lift-guide-platform-home",
        };
    }
}
