using System.Linq;
using Content.Shared._CE.LockKey.Components;
using Content.Shared.Interaction;
using Content.Shared.Lock;
using Content.Shared.Verbs;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.LockKey;

public abstract partial class CESharedLockKeySystem
{
    [SubscribeLocalEvent]
    private void OnCodeLockActivate(Entity<CECodeLockComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled || !args.Complex || !_lock.IsLocked(ent.Owner))
            return;

        args.Handled = true;
        _ui.OpenUi(ent.Owner, CECodeLockUiKey.Key, args.User, predicted: true);
    }

    // The way to the keypad of an unlocked lock: to change the code or lock it.
    [SubscribeLocalEvent]
    private void GetCodeLockVerbs(Entity<CECodeLockComponent> ent, ref GetVerbsEvent<AlternativeVerb> args)
    {
        if (!args.CanAccess || !args.CanInteract || !args.CanComplexInteract || _lock.IsLocked(ent.Owner))
            return;

        var user = args.User;
        args.Verbs.Add(new AlternativeVerb
        {
            Act = () => _ui.OpenUi(ent.Owner, CECodeLockUiKey.Key, user, predicted: true),
            Text = Loc.GetString("ce-code-lock-verb"),
        });
    }

    [SubscribeLocalEvent]
    private void OnCodeEntered(Entity<CECodeLockComponent> ent, ref CECodeLockEnterMessage args)
    {
        if (!_lock.IsLocked(ent.Owner) || _timing.CurTime < ent.Comp.NextAttempt)
            return;

        if (!_ceLockQuery.TryComp(ent, out var ceLock))
            return;

        if (args.Code != null && args.Code.SequenceEqual(ceLock.Shape))
        {
            _lock.TryUnlock(ent, args.Actor);
            return;
        }

        ent.Comp.NextAttempt = _timing.CurTime + ent.Comp.RetryDelay;
        Dirty(ent);
        _audio.PlayPredicted(ent.Comp.FailSound, ent, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnCodeChanged(Entity<CECodeLockComponent> ent, ref CECodeLockSetMessage args)
    {
        if (_lock.IsLocked(ent.Owner) || !IsValidCode(ent, args.Code))
            return;

        if (_ceLockQuery.TryComp(ent, out var ceLock))
            TrySetShape((ent.Owner, ceLock), args.Code);
    }

    [SubscribeLocalEvent]
    private void OnCodeLockRequest(Entity<CECodeLockComponent> ent, ref CECodeLockLockMessage args)
    {
        if (!_lock.IsLocked(ent.Owner))
            _lock.TryLock(ent, args.Actor);
    }

    [SubscribeLocalEvent]
    private void OnCodeLockToggled(Entity<CECodeLockComponent> ent, ref LockToggledEvent args)
    {
        _ui.CloseUi(ent.Owner, CECodeLockUiKey.Key);
    }

    private static bool IsValidCode(Entity<CECodeLockComponent> ent, List<int>? code)
    {
        if (code == null || code.Count != ent.Comp.Length)
            return false;

        foreach (var digit in code)
        {
            if (digit is < MinHeight or > MaxHeight)
                return false;
        }

        return true;
    }
}

[Serializable, NetSerializable]
public enum CECodeLockUiKey : byte
{
    Key,
}

/// <summary>
/// An attempt to open a locked code lock.
/// </summary>
[Serializable, NetSerializable]
public sealed class CECodeLockEnterMessage(List<int> code) : BoundUserInterfaceMessage
{
    public readonly List<int> Code = code;
}

/// <summary>
/// Sets a new code on an unlocked code lock.
/// </summary>
[Serializable, NetSerializable]
public sealed class CECodeLockSetMessage(List<int> code) : BoundUserInterfaceMessage
{
    public readonly List<int> Code = code;
}

/// <summary>
/// Locks a code lock with its current code.
/// </summary>
[Serializable, NetSerializable]
public sealed class CECodeLockLockMessage : BoundUserInterfaceMessage;
