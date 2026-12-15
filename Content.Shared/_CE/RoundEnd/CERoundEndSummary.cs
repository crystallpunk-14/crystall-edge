using Content.Shared._CE.Roles;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.RoundEnd;

/// <summary>
/// One objective line of the round end window: the objective's name and how far it got.
/// </summary>
[Serializable, NetSerializable]
public sealed record CERoundEndObjective(string Name, float Progress, bool Completed);

/// <summary>
/// A faction taking part in the round end window: which department it is (the client resolves the name and color)
/// and the objectives shared by its members.
/// </summary>
[Serializable, NetSerializable]
public sealed record CERoundEndFaction(
    ProtoId<CESecretDepartmentPrototype> Department,
    CERoundEndObjective[] Objectives);
