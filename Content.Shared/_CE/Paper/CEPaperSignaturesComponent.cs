using Robust.Shared.GameStates;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.Paper;

/// <summary>
/// Personal signatures put on a paper. A signature is data, never paper text, so it can't be forged by typing.
/// Like a stamp, any signature locks the paper against writing.
/// </summary>
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class CEPaperSignaturesComponent : Component
{
    [DataField, AutoNetworkedField]
    public List<CEPaperSignature> Signatures = new();
}

/// <summary>
/// One signature: who signed, as they were known to the city at that moment.
/// </summary>
/// <param name="RecordId">Id of the signer's city record.</param>
/// <param name="Station">The station the record belongs to.</param>
/// <param name="Name">Full name at the moment of signing.</param>
/// <param name="Time">Game time of signing.</param>
[DataRecord, Serializable, NetSerializable]
public readonly partial record struct CEPaperSignature(
    uint RecordId,
    NetEntity Station,
    string Name,
    TimeSpan Time);

/// <summary>
/// Raised on a paper when a pen user chose to sign it.
/// </summary>
[ByRefEvent]
public record struct CEPaperSignEvent(EntityUid User, EntityUid Pen);

/// <summary>
/// Raised on the container a paper lies in, after a signature was put on it.
/// </summary>
[ByRefEvent]
public record struct CEPaperSignedEvent(EntityUid Paper);
