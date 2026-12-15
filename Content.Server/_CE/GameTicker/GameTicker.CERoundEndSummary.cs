using Content.Shared._CE.Character;
using Content.Shared._CE.RoundEnd;
using Content.Shared._CE.Roles;
using Content.Shared.GameTicking;
using Content.Shared.Mind;
using Robust.Shared.Prototypes;

namespace Content.Server.GameTicking;

public sealed partial class GameTicker
{
    [Dependency] private CECharacterSystem _ceCharacter = default!;

    /// <summary>
    /// Lets the game rules describe the round for the round end window: which factions took part and what they were after.
    /// </summary>
    private CEBuildRoundEndSummaryEvent CEBuildRoundEndSummary()
    {
        var ev = new CEBuildRoundEndSummaryEvent();
        RaiseLocalEvent(ev);
        return ev;
    }

    /// <summary>
    /// Adds what the round end window knows about a mind beyond the vanilla manifest: what became of the character,
    /// the faction and the personal objectives.
    /// </summary>
    private void CEFillRoundEndPlayerInfo(
        EntityUid mindId,
        MindComponent mind,
        CEBuildRoundEndSummaryEvent summary,
        ref RoundEndMessageEvent.RoundEndPlayerInfo info)
    {
        if (TryComp<CECharacterComponent>(mindId, out var character))
            info.Status = _ceCharacter.GetStatus((mindId, character, mind));

        if (!summary.Players.TryGetValue(mindId, out var data))
            return;

        info.Faction = data.Faction;
        info.Objectives = data.Objectives;
    }
}

/// <summary>
/// Raised once when the round ends, before the round end window is sent. Game rules fill in what the window should show.
/// </summary>
public sealed class CEBuildRoundEndSummaryEvent
{
    /// <summary>
    /// Factions with their shared objectives, in the order they should be shown.
    /// </summary>
    public readonly List<CERoundEndFaction> Factions = new();

    /// <summary>
    /// Per-mind data, keyed by the mind entity.
    /// </summary>
    public readonly Dictionary<EntityUid, PlayerData> Players = new();

    public void SetPlayer(EntityUid mind, ProtoId<CESecretDepartmentPrototype>? faction, CERoundEndObjective[] objectives)
    {
        Players[mind] = new PlayerData(faction, objectives);
    }

    public sealed record PlayerData(ProtoId<CESecretDepartmentPrototype>? Faction, CERoundEndObjective[] Objectives);
}
