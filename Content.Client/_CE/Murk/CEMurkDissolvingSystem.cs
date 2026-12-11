using Content.Client.Graphics;
using Content.Shared._CE.Murk.Components;
using Robust.Client.GameObjects;
using Robust.Client.Graphics;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;

namespace Content.Client._CE.Murk;

public sealed partial class CEMurkDissolvingSystem : EntitySystem
{
    [Dependency] private SpriteSystem _sprite = default!;
    [Dependency] private IOverlayManager _overlayMan = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private CEClientMurkSystem _murk = default!;

    private static readonly ProtoId<ShaderPrototype> Shader = "CEMurkDissolving";

    // Below this Dissolved level the visual effect is fully off; at or above the second value it's at full strength.
    private const float EffectStart = 0.2f;
    private const float EffectEnd = 0.8f;

    /// <summary>
    /// The murk greeting whoever steps into it.
    /// </summary>
    private static readonly SoundSpecifier EntrySound =
        new SoundPathSpecifier("/Audio/_CE/Effects/murk_entry.ogg", AudioParams.Default.WithVolume(-3f));

    /// <summary>
    /// Time out of the murk before stepping back in counts again, so walking the edge doesn't spam it.
    /// </summary>
    private static readonly TimeSpan EntryRearm = TimeSpan.FromSeconds(30);

    private CEMurkDissolvingOverlay _overlay = default!;
    private EntityUid? _viewer;
    private bool _inMurk;
    private TimeSpan _lastInMurk;

    public override void Initialize()
    {
        base.Initialize();

        _overlay = new CEMurkDissolvingOverlay();
        _overlayMan.AddOverlay(_overlay);
    }

    public override void Shutdown()
    {
        base.Shutdown();

        _overlayMan.RemoveOverlay<CEMurkDissolvingOverlay>();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var viewer = _player.LocalEntity;
        var inMurk = IsInMurk(viewer);

        // A body the player has only just taken over didn't step in anywhere.
        var entered = inMurk && !_inMurk && viewer == _viewer && _timing.RealTime - _lastInMurk > EntryRearm;

        _viewer = viewer;
        _inMurk = inMurk;

        if (inMurk)
            _lastInMurk = _timing.RealTime;

        if (entered)
            OnEnteredMurk(viewer!.Value);
    }

    private bool IsInMurk(EntityUid? viewer)
    {
        if (viewer is not { } uid
            || !TryComp<CEMurkDissolvingComponent>(uid, out var dissolving)
            || !dissolving.Enabled
            || dissolving.Converted)
            return false;

        // Beyond the boundary immunity doesn't help, so the warning stays there.
        if (_murk.OutsideBoundary(uid))
            return true;

        // Immune bodies don't dissolve, so the murk has nothing to greet them with.
        return _murk.InMurk(uid) && _murk.GetDissolvingModifier(uid) > 0f;
    }

    private void OnEnteredMurk(EntityUid viewer)
    {
        // The status only shows up with the first dissolving tick, so a missing one means everything is on.
        TryComp<CEMurkDissolvingStatusComponent>(viewer, out var status);

        if (status?.OverlayEnabled ?? true)
            _overlay.Flare();

        if (status?.SoundEnabled ?? true)
            _audio.PlayGlobal(EntrySound, Filter.Local(), false);
    }

    [SubscribeLocalEvent]
    private void OnStartup(Entity<CEMurkDissolvingStatusComponent> ent, ref ComponentStartup args)
    {
        UpdateShader(ent);
    }

    [SubscribeLocalEvent]
    private void OnShutdown(Entity<CEMurkDissolvingStatusComponent> ent, ref ComponentShutdown args)
    {
        if (!Terminating(ent))
            SetShader(ent.Owner, false);
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<CEMurkDissolvingStatusComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        // The initial state arrives before the sprite is initialized; OnStartup sets the shader then.
        if (ent.Comp.LifeStage < ComponentLifeStage.Running)
            return;

        UpdateShader(ent);
    }

    [SubscribeLocalEvent]
    private void OnBeforeShaderPost(Entity<CEMurkDissolvingStatusComponent> ent, ref BeforePostShaderRenderEvent args)
    {
        if (args.Id != ContentPostShaderIds.CEMurkDissolving)
            return;

        args.Shader.SetParameter("dissolve", GetEffectStrength(ent.Comp.Dissolved));
    }

    private static float GetEffectStrength(float dissolved)
    {
        return Math.Clamp((dissolved - EffectStart) / (EffectEnd - EffectStart), 0f, 1f);
    }

    private void UpdateShader(Entity<CEMurkDissolvingStatusComponent> ent)
    {
        SetShader(ent.Owner, ent.Comp.ShaderEnabled && GetEffectStrength(ent.Comp.Dissolved) > 0f);
    }

    private void SetShader(Entity<SpriteComponent?> entity, bool enabled)
    {
        if (!Resolve(entity, ref entity.Comp, false))
            return;

        var hasShader = _sprite.TryGetPostShader(entity.Comp, ContentPostShaderIds.CEMurkDissolving, out var existing);

        if (enabled)
        {
            if (hasShader)
                return;

            // Per-entity instance: sprite draws are queued and read params at flush time, so a shared instance would leak one entity's "dissolve" onto others.
            var shader = ProtoMan.Index(Shader).InstanceUnique();
            _sprite.SetPostShader(entity.Comp, new SpriteComponent.PostShaderArgs(ContentPostShaderIds.CEMurkDissolving, shader)
            {
                RaiseShaderEvent = true,
                Before = CEMurkShaderOrder.Before,
                After = CEMurkShaderOrder.After,
            });
        }
        else if (hasShader)
        {
            _sprite.RemovePostShader(entity.Comp, ContentPostShaderIds.CEMurkDissolving);
            existing.Shader.Dispose();
        }
    }
}
