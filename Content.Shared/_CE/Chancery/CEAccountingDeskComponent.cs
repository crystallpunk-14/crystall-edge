using Content.Shared._CE.Mail;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Chancery;

/// <summary>
/// The accounting desk: one paper in the slot, and the stage of the window follows what that paper is.
/// </summary>
[RegisterComponent, NetworkedComponent]
public sealed partial class CEAccountingDeskComponent : Component
{
    [DataField]
    public string PaperSlotId = "paper";

    [DataField]
    public SoundSpecifier? SendSound;

    /// <summary>
    /// Played when the paper turns into a form and back.
    /// </summary>
    [DataField]
    public SoundSpecifier? SwitchSound;
}

[Serializable, NetSerializable]
public enum CEAccountingDeskUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public sealed class CEAccountingDeskUiState(
    List<CEMailRecipient> residents,
    Dictionary<uint, string> jobs,
    HashSet<uint> dead,
    CECertView? checklist,
    Dictionary<string, List<uint>> staff,
    Dictionary<string, int> budgets,
    int funding,
    bool hasGovernor)
    : BoundUserInterfaceState
{
    /// <summary>
    /// All the funding of the city at the next dawn, which the form of the funding shares.
    /// </summary>
    public readonly int Funding = funding;

    /// <summary>
    /// Whether the city has a governor, who has a line of the funding.
    /// </summary>
    public readonly bool HasGovernor = hasGovernor;

    public readonly List<CEMailRecipient> Residents = residents;

    /// <summary>
    /// The job prototype of every resident by record id, for the fields that offer only some of them.
    /// </summary>
    public readonly Dictionary<uint, string> Jobs = jobs;

    /// <summary>
    /// Record ids of the residents declared dead.
    /// </summary>
    public readonly HashSet<uint> Dead = dead;

    /// <summary>
    /// Record ids of the people of every working department, the head too, by the id of the department.
    /// </summary>
    public readonly Dictionary<string, List<uint>> Staff = staff;

    /// <summary>
    /// What every working department gets at the next dawn, by the id of the department.
    /// </summary>
    public readonly Dictionary<string, int> Budgets = budgets;

    /// <summary>
    /// What the form in the slot needs signed and what it has, null if there is no form.
    /// </summary>
    public readonly CECertView? Checklist = checklist;
}

[Serializable, NetSerializable]
public sealed class CEAccountingDeskPickFormMessage(ProtoId<CEFormPrototype> form) : BoundUserInterfaceMessage
{
    public readonly ProtoId<CEFormPrototype> Form = form;
}

[Serializable, NetSerializable]
public sealed class CEAccountingDeskSetFieldMessage(string key, string value) : BoundUserInterfaceMessage
{
    public readonly string Key = key;
    public readonly string Value = value;
}

[Serializable, NetSerializable]
public sealed class CEAccountingDeskSendMessage : BoundUserInterfaceMessage;

/// <summary>
/// Turns the form in the slot back into a clean sheet. Only an unsigned form can go back.
/// </summary>
[Serializable, NetSerializable]
public sealed class CEAccountingDeskResetMessage : BoundUserInterfaceMessage;
