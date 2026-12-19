namespace Content.Shared._CE.MobSpawn;

/// <summary>
/// No mobs appear within a sphere of <see cref="Radius"/> tiles around this entity, reaching across z-levels.
/// </summary>
[RegisterComponent]
public sealed partial class CEMobSpawnSuppressorComponent : Component
{
    [DataField(required: true)]
    public float Radius;

    [DataField]
    public bool Enabled = true;
}
