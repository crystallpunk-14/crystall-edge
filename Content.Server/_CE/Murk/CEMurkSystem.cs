using Content.Shared._CE.Murk;

namespace Content.Server._CE.Murk;

public sealed partial class CEMurkSystem : CESharedMurkSystem
{
    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        PushDebugSnapshot();
    }
}
