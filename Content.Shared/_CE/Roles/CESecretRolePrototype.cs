using Content.Shared._CE.Achievements.Prototypes;
using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Skill.Prototypes;
using Content.Shared.EntityTable.EntitySelectors;
using Content.Shared.Roles;
using Content.Shared.StatusIcon;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom.Prototype.Array;

namespace Content.Shared._CE.Roles;

/// <summary>
/// Describes a single secret (hidden) role — not a station job, not assigned through
/// the normal job-slot pipeline, but shown in the character editor the same way a job is:
/// grouped under a <see cref="CESecretDepartmentPrototype"/>, with an icon, a priority
/// selector and a loadout button.
/// </summary>
[Prototype("secretRole")]
public sealed partial class CESecretRolePrototype : IPrototype, IInheritingPrototype
{
    [ViewVariables]
    [IdDataField]
    public string ID { get; private set; } = default!;

    [ParentDataField(typeof(AbstractPrototypeIdArraySerializer<CESecretRolePrototype>))]
    public string[]? Parents { get; private set; }

    [NeverPushInheritance]
    [AbstractDataField]
    public bool Abstract { get; private set; }

    /// <summary>
    /// The name of this role as displayed to players.
    /// </summary>
    [DataField]
    public LocId Name = string.Empty;

    /// <summary>
    /// The description of this role as displayed to players.
    /// </summary>
    [DataField]
    public LocId? Description;

    [DataField]
    public ProtoId<JobIconPrototype> Icon = "JobIconUnknown";

    /// <summary>
    /// Should this role appear in the character editor? Roles that are only ever granted mid-round
    /// (e.g. by recruitment) still belong to their department, they just can't be picked.
    /// </summary>
    [DataField]
    public bool SetPreference = true;

    /// <summary>
    /// Should this role be a column of the deduction board?
    /// </summary>
    [DataField]
    public bool ShowOnDeductionBoard = true;

    /// <summary>
    /// Requirements to select this role in the character editor.
    /// </summary>
    [DataField]
    public HashSet<JobRequirement>? Requirements;

    /// <summary>
    /// Personal objectives granted to a player holding this role, unless a GameRule's
    /// <see cref="Content.Server._CE.Roles.CESecretRoleObjectivesOverrideComponent"/> overrides it
    /// for that round. Mirrors ES's <c>ESSecretIdentityPrototype.Objectives</c>.
    /// </summary>
    [DataField]
    public EntityTableSelector? Objectives;

    /// <summary>
    /// Skills granted directly to a player holding this role.
    /// </summary>
    [DataField]
    public List<ProtoId<CESkillPrototype>> Skills = new();

    /// <summary>
    /// Gear handed to a player when they receive this role - at round start and on a mid-round
    /// role change alike. Never taken back when the role is removed.
    /// </summary>
    [DataField]
    public ProtoId<StartingGearPrototype>? Gear;

    /// <summary>
    /// The draw hands the role out only when all of these pass for the player's body at that moment.
    /// Restrictions known from the profile belong in <see cref="Requirements"/>, which the character editor shows.
    /// </summary>
    [DataField]
    public List<CEEntityCondition> Conditions = new();

    /// <summary>
    /// Players with any of these jobs always receive this role, bypassing the priority draw
    /// entirely - they never take part in it and never count toward its quotas. A job may be
    /// guaranteed by at most one role. Usually paired with <see cref="SetPreference"/> = false.
    /// </summary>
    [DataField]
    public HashSet<ProtoId<JobPrototype>> GuaranteedJobs = new();

    /// <summary>
    /// Achievement granted at round end to a player still holding this role, if every objective
    /// they have (personal and department) is completed.
    /// </summary>
    [DataField]
    public ProtoId<CEAchievementPrototype>? VictoryAchievement;
}
