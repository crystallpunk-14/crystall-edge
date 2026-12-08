using Robust.Shared.Prototypes;

namespace Content.Shared._CE.Procedural;

/// <summary>
/// The role a room plays in a dungeon.
/// </summary>
[Prototype("dungeonRoomType")]
public sealed partial class CERoomTypePrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = string.Empty;

    /// <summary>
    /// Adjacent rooms are joined by opening every matching passway, without doors. Both rooms need this,
    /// otherwise they are joined by a one tile corridor with doors.
    /// </summary>
    [DataField]
    public bool SupportsWideConnection;
}
