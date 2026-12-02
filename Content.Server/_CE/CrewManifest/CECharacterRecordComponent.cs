using Content.Shared.StationRecords;

namespace Content.Server._CE.CrewManifest;

/// <summary>
///     Placed on a character's mind: the crew manifest record of that character. CE characters have no
///     ID card to hold the key, and the record's station is the character's station.
/// </summary>
[RegisterComponent, Access(typeof(CECrewManifestSystem))]
public sealed partial class CECharacterRecordComponent : Component
{
    [DataField]
    public StationRecordKey Record;
}
