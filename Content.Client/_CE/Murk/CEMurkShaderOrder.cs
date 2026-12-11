using Content.Client.Graphics;

namespace Content.Client._CE.Murk;

/// <summary>
/// Post-shader ordering shared by the murk shadow shaders. They have to run before stealth, otherwise they
/// repaint the already cloaked sprite black and the stealthed entity stays visible as a shadow.
/// </summary>
public static class CEMurkShaderOrder
{
    public static readonly string[] Before =
    {
        ContentPostShaderIds.Stealth,
        ContentPostShaderIds.InteractionOutline,
        ContentPostShaderIds.TargetOutline,
        ContentPostShaderIds.DragDropOutline,
    };

    public static readonly string[] After =
    {
        ContentPostShaderIds.FloorOcclusion,
        ContentPostShaderIds.Holopad,
    };
}
