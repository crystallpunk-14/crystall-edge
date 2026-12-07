using JetBrains.Annotations;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared._CE.ResourceManager;

[Serializable, NetSerializable]
[ImplicitDataDefinitionForInheritors]
[MeansImplicitUse]
public abstract partial class CEResourceRequirement
{
    /// <summary>
    /// Here a check is made that the recipe as a whole can be fulfilled at the current moment. Do not add anything that affects gameplay here, and only perform checks here.
    /// </summary>
    /// <returns></returns>
    public abstract bool CheckRequirement(IEntityManager entManager,
        IPrototypeManager protoManager,
        HashSet<EntityUid> placedEntities);

    /// <summary>
    /// An event that is triggered after crafting. This is the place to put important things like removing items, spending stacks or other things.
    /// </summary>
    public virtual void PostCraft(IEntityManager entManager,
        IPrototypeManager protoManager,
        HashSet<EntityUid> placedEntities)
    {

    }

    public virtual double GetPrice(IEntityManager entManager,
        IPrototypeManager protoManager)
    {
        return 0;
    }

    /// <summary>
    /// This text will be displayed in the description of the craft recipe. Write something like ‘Wooden planks: х10’ here
    /// </summary>
    public virtual string GetRequirementTitle(IPrototypeManager protoManager)
    {
        return string.Empty;
    }

    /// <summary>
    /// Short amount label drawn next to the requirement icon, e.g. "10". Empty to hide.
    /// </summary>
    public virtual string GetRequirementAmount()
    {
        return string.Empty;
    }

    /// <summary>
    /// For requirements counted in pieces: their name and how many pieces one fulfilment takes.
    /// </summary>
    public virtual bool TryGetPieces(IPrototypeManager protoManager, out string name, out int count)
    {
        name = string.Empty;
        count = 0;
        return false;
    }

    /// <summary>
    /// How many pieces of a requirement counted in pieces are among the entities, see <see cref="TryGetPieces"/>.
    /// </summary>
    public virtual int CountPieces(IEntityManager entManager, HashSet<EntityUid> placedEntities)
    {
        return 0;
    }

    /// <summary>
    /// Icon layers drawn bottom to top. Empty to hide the icon.
    /// </summary>
    public virtual List<CEResourceIconLayer> GetRequirementIcon(IEntityManager entManager, IPrototypeManager protoManager)
    {
        return new List<CEResourceIconLayer>();
    }
}
