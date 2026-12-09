using Content.Server._CE.Power.Components;
using Content.Shared._CE.MeleeWeapon;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared.NodeContainer;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics;
using Robust.Shared.Physics.Components;
using Robust.Shared.Physics.Events;
using Robust.Shared.Physics.Systems;
using Robust.Shared.Timing;

namespace Content.Server._CE.Power;

/// <summary>
/// Presses <see cref="CEPressurePlateComponent"/> while a grounded entity stands on it and releases it a moment after.
/// </summary>
public sealed partial class CEPressurePlateSystem : EntitySystem
{
    [Dependency] private CEPowerSystem _power = default!;
    [Dependency] private SharedPhysicsSystem _physics = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private IGameTiming _timing = default!;

    [Dependency] private EntityQuery<CEPressurePlateComponent> _plateQuery = default!;
    [Dependency] private EntityQuery<NodeContainerComponent> _nodeQuery = default!;
    [Dependency] private EntityQuery<PhysicsComponent> _physicsQuery = default!;

    // Scratch buffers, rebuilt on every use.
    private readonly HashSet<EntityUid> _contacts = new();
    private readonly List<EntityUid> _gone = new();

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var query = EntityQueryEnumerator<CEPressurePlateComponent>();
        while (query.MoveNext(out var uid, out var plate))
        {
            if (plate.Pressers.Count > 0)
            {
                _gone.Clear();
                foreach (var presser in plate.Pressers)
                {
                    if (!Exists(presser) || TerminatingOrDeleted(presser))
                        _gone.Add(presser);
                }

                foreach (var presser in _gone)
                {
                    plate.Pressers.Remove(presser);
                }

                if (_gone.Count > 0)
                    UpdateState((uid, plate));
            }

            if (plate.ReleaseTime is { } releaseTime && _timing.CurTime >= releaseTime)
                SetPressed((uid, plate), false);
        }
    }

    [SubscribeLocalEvent]
    private void OnStartCollide(Entity<CEPressurePlateComponent> ent, ref StartCollideEvent args)
    {
        Refresh(ent, args.OtherEntity, args.OtherBody);
    }

    [SubscribeLocalEvent]
    private void OnEndCollide(Entity<CEPressurePlateComponent> ent, ref EndCollideEvent args)
    {
        if (ent.Comp.Pressers.Remove(args.OtherEntity))
            UpdateState(ent);
    }

    /// <summary>
    /// An entity that takes off or lands while standing on a plate changes whether it presses it.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnBodyStatusChanged(ref CEZBodyStatusChangedEvent args)
    {
        if (!_physicsQuery.TryComp(args.Entity, out var body))
            return;

        _contacts.Clear();
        _physics.GetContactingEntities((args.Entity, body), _contacts);

        foreach (var contact in _contacts)
        {
            if (_plateQuery.TryComp(contact, out var plate))
                Refresh((contact, plate), args.Entity, body);
        }
    }

    /// <summary>
    /// A weapon hit works as a brief press, so plates can be triggered without standing on them.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnAttacked(EntityUid uid, CEPressurePlateComponent plate, CEAttackedEvent args)
    {
        SetPressed((uid, plate), true);

        if (plate.Pressers.Count == 0)
            plate.ReleaseTime = _timing.CurTime + plate.ReleaseDelay;
    }

    private void Refresh(Entity<CEPressurePlateComponent> plate, EntityUid other, PhysicsComponent body)
    {
        var changed = CanPress(body)
            ? plate.Comp.Pressers.Add(other)
            : plate.Comp.Pressers.Remove(other);

        if (changed)
            UpdateState(plate);
    }

    private static bool CanPress(PhysicsComponent body)
    {
        return body.BodyType != BodyType.Static && body.BodyStatus != BodyStatus.InAir;
    }

    private void UpdateState(Entity<CEPressurePlateComponent> plate)
    {
        if (plate.Comp.Pressers.Count > 0)
        {
            plate.Comp.ReleaseTime = null;
            SetPressed(plate, true);
        }
        else if (plate.Comp.Pressed && plate.Comp.ReleaseTime == null)
        {
            plate.Comp.ReleaseTime = _timing.CurTime + plate.Comp.ReleaseDelay;
        }
    }

    private void SetPressed(Entity<CEPressurePlateComponent> plate, bool pressed)
    {
        plate.Comp.ReleaseTime = null;

        if (plate.Comp.Pressed == pressed)
            return;

        plate.Comp.Pressed = pressed;

        if (_nodeQuery.TryComp(plate, out var nodeContainer))
            _power.ToggleConnector((plate, nodeContainer), pressed);

        _audio.PlayPvs(pressed ? plate.Comp.PressSound : plate.Comp.ReleaseSound, plate);
    }
}
