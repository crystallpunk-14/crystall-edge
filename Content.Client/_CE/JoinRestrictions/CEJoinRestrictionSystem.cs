using System.Diagnostics.CodeAnalysis;
using Content.Client.Players.PlayTimeTracking;
using Content.Shared._CE.JoinRestrictions;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.Player;
using Robust.Shared.Utility;

namespace Content.Client._CE.JoinRestrictions;

/// <summary>
/// Client copy of the join restrictions, for the lobby.
/// </summary>
public sealed partial class CEJoinRestrictionSystem : CESharedJoinRestrictionSystem
{
    [Dependency] private JobRequirementsManager _requirements = default!;

    private HashSet<int> _usedSlots = new();

    /// <summary>
    /// Raised when the server sends a new list of used slots.
    /// </summary>
    public event Action? Updated;

    [SubscribeNetworkEvent]
    private void OnUsedSlots(CEUsedCharacterSlotsEvent ev)
    {
        _usedSlots = ev.Slots;
        Updated?.Invoke();
    }

    protected override bool IsSlotUsed(ICommonSession session, int slot)
    {
        return _usedSlots.Contains(slot);
    }

    protected override bool IsSpeciesAllowed(ICommonSession session,
        SpeciesPrototype species,
        HumanoidCharacterProfile profile,
        [NotNullWhen(false)] out FormattedMessage? reason)
    {
        return _requirements.IsAllowed(species, profile, out reason);
    }
}
