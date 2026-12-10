using Content.Shared._CE.EntityEffect;
using Content.Shared._CE.Skill.Prototypes;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared._CE.Coven;

/// <summary>
/// An action that first writes a contract offering a spell, and then, while that contract exists,
/// burns it to close the deal with whoever signed it.
/// </summary>
[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class CESoulContractActionComponent : Component
{
    [DataField(required: true)]
    public List<ProtoId<CESkillPrototype>> Spells = new();

    [DataField(required: true)]
    public EntProtoId Contract;

    /// <summary>
    /// Time between two contracts, counted from the moment one is written. Closing the deal is not held back by it.
    /// </summary>
    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromMinutes(10);

    /// <summary>
    /// A signer must pass all of these to take part in the deal. The first one who does gets it.
    /// </summary>
    [DataField]
    public List<CEEntityCondition> Conditions = new();

    /// <summary>
    /// Applied to the signer (Target) with the trader as Source, on top of the offered spell.
    /// </summary>
    [DataField]
    public List<CEEntityEffect> Effects = new();

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField(required: true)]
    public SpriteSpecifier DealIcon = default!;

    [DataField]
    public LocId DealName = "ce-soul-contract-deal-name";

    [DataField]
    public LocId DealDescription = "ce-soul-contract-deal-desc";

    [DataField]
    public LocId Content = "ce-soul-contract-content";

    [DataField]
    public EntProtoId? CreateVfx;

    [DataField]
    public EntProtoId? BurnVfx;

    [DataField]
    public SoundSpecifier? CreateSound;

    [DataField]
    public SoundSpecifier? BurnSound;

    [DataField]
    public EntityUid? ActiveContract;

    [DataField, AutoPausedField]
    public TimeSpan NextContractTime = TimeSpan.Zero;
}
