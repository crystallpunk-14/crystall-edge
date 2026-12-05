using System.Diagnostics.CodeAnalysis;
using Content.Shared.CCVar;
using Content.Shared.Humanoid.Prototypes;
using Content.Shared.Preferences;
using Robust.Shared.Configuration;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;
using Robust.Shared.Utility;

namespace Content.Shared._CE.JoinRestrictions;

/// <summary>
/// Reasons why a player can't join the round with a character from their profile.
/// The lobby uses them to grey out the join button, the server to refuse the join.
/// </summary>
public abstract partial class CESharedJoinRestrictionSystem : EntitySystem
{
    [Dependency] private IConfigurationManager _cfg = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    /// <summary>
    /// Every reason that keeps the player from joining with this character. Empty if they can join.
    /// </summary>
    /// <param name="session">The joining player.</param>
    /// <param name="profile">The character.</param>
    /// <param name="slot">Its profile slot, null for a character that isn't in the profile.</param>
    public List<CEJoinRefusal> GetRefusals(ICommonSession session, HumanoidCharacterProfile profile, int? slot)
    {
        var refusals = new List<CEJoinRefusal>();

        // Random characters replace the profile one, so nothing about it matters.
        if (_cfg.GetCVar(CCVars.ICRandomCharacters))
            return refusals;

        // Without a lobby there is no way to pick another character.
        if (slot is { } index && _cfg.GetCVar(CCVars.GameLobbyEnabled) && IsSlotUsed(session, index))
        {
            refusals.Add(new CEJoinRefusal(CEJoinRefusalType.UsedCharacter,
                FormattedMessage.FromUnformatted(Loc.GetString("ce-join-refusal-used-character"))));
        }

        if (_proto.Resolve(profile.Species, out var species) && !IsSpeciesAllowed(session, species, profile, out var reason))
        {
            var message = FormattedMessage.FromUnformatted(
                Loc.GetString("ce-join-refusal-species", ("species", Loc.GetString(species.Name))));
            message.PushNewline();
            message.AddMessage(reason);

            refusals.Add(new CEJoinRefusal(CEJoinRefusalType.LockedSpecies, message));
        }

        return refusals;
    }

    /// <summary>
    /// Whether the player has already joined this round with the character in this profile slot.
    /// </summary>
    protected abstract bool IsSlotUsed(ICommonSession session, int slot);

    protected abstract bool IsSpeciesAllowed(ICommonSession session,
        SpeciesPrototype species,
        HumanoidCharacterProfile profile,
        [NotNullWhen(false)] out FormattedMessage? reason);
}

public enum CEJoinRefusalType : byte
{
    UsedCharacter,
    LockedSpecies,
}

public readonly record struct CEJoinRefusal(CEJoinRefusalType Type, FormattedMessage Message);

/// <summary>
/// Sent to a player with all profile slots they can't join with anymore this round.
/// </summary>
[Serializable, NetSerializable]
public sealed class CEUsedCharacterSlotsEvent(HashSet<int> slots) : EntityEventArgs
{
    public readonly HashSet<int> Slots = slots;
}
