using System.Numerics;
using Content.Client._CE.EntityEffect.Effects;
using Content.Shared._CE.AnimationController;
using Robust.Client.GameObjects;
using Robust.Shared.Analyzers;

namespace Content.Client._CE.AnimationController;

/// <summary>Tracks which loop animation is currently playing on this entity.</summary>
[RegisterComponent]
internal sealed partial class CELoopAnimationStateComponent : Component
{
    /// <summary>
    /// Reference to the <see cref="CELoopAnimationData"/> currently active in the animation player.
    /// Null means the loop is stopped (one-shot running, or no animation defined).
    /// </summary>
    public CELoopAnimationData? PlayingAnimation;

    /// <summary>
    /// The last loop that touched the sprite. Unlike <see cref="PlayingAnimation"/> survives restarts and one-shots,
    /// so its leftover pose can be undone once another loop, or none, takes over.
    /// </summary>
    public CELoopAnimationData? PosedBy;

    // The sprite as it was before any loop.
    public Vector2 Offset;
    public Vector2 Scale;
    public Angle Rotation;
    public Color Color;
}

public sealed partial class CEClientAnimationControllerSystem : EntitySystem
{
    private const string LoopKey = "ce-controller-loop";

    [Dependency] private AnimationPlayerSystem _animPlayer = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private void RestartLoop(Entity<CEAnimationControllerComponent> ent, CELoopAnimationStateComponent? state = null, bool ignoreOneShot = false)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (!ignoreOneShot && HasComp<CEUserSpriteAnimationComponent>(ent))
            return;

        state ??= EnsureComp<CELoopAnimationStateComponent>(ent);
        var anim = ent.Comp.CurrentAnimation;
        state.PlayingAnimation = anim;

        _animPlayer.Stop(ent.Owner, LoopKey);
        ResetPose(ent, state, anim);

        if (anim == null)
            return;

        _animPlayer.Play(ent, CEAnimationTrackBuilders.BuildLoopAnimation(anim), LoopKey);
    }

    /// <summary>
    /// A stopped loop leaves the sprite mid-pose: puts back what the previous one animated.
    /// </summary>
    private void ResetPose(EntityUid uid, CELoopAnimationStateComponent state, CELoopAnimationData? next)
    {
        if (state.PosedBy == next || !TryComp<SpriteComponent>(uid, out var sprite))
            return;

        if (state.PosedBy is not { } previous)
        {
            state.Offset = sprite.Offset;
            state.Scale = sprite.Scale;
            state.Rotation = sprite.Rotation;
            state.Color = sprite.Color;
        }
        else
        {
            if (previous.OffsetAnimation.Count > 0)
                _sprite.SetOffset((uid, sprite), state.Offset);

            if (previous.ScaleAnimation.Count > 0)
                _sprite.SetScale((uid, sprite), state.Scale);

            if (previous.RotationAnimation.Count > 0)
                _sprite.SetRotation((uid, sprite), state.Rotation);

            if (previous.ColorAnimation.Count > 0)
                _sprite.SetColor((uid, sprite), state.Color);
        }

        // With no next loop the sprite is clean again, and the next start remembers it anew.
        state.PosedBy = next;
    }

    [SubscribeLocalEvent]
    private void OnHandleState(Entity<CEAnimationControllerComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        var state = EnsureComp<CELoopAnimationStateComponent>(ent);

        // Skip restart if the same animation is already playing.
        if (state.PlayingAnimation == ent.Comp.CurrentAnimation)
            return;

        RestartLoop(ent, state);
    }

    [SubscribeLocalEvent]
    private void OnLoopCompleted(Entity<CEAnimationControllerComponent> ent, ref AnimationCompletedEvent args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (args.Key != LoopKey || !args.Finished)
            return;

        // Clear tracking so RestartLoop always fires even with the same animation data.
        var state = EnsureComp<CELoopAnimationStateComponent>(ent);
        state.PlayingAnimation = null;
        RestartLoop(ent, state);
    }

    [SubscribeLocalEvent]
    private void OnOneShotStarted(Entity<CEUserSpriteAnimationComponent> ent, ref ComponentStartup args)
    {
        if (!TryComp<CEAnimationControllerComponent>(ent, out _))
            return;

        var state = EnsureComp<CELoopAnimationStateComponent>(ent);
        state.PlayingAnimation = null;
        _animPlayer.Stop(ent.Owner, LoopKey);
    }

    [SubscribeLocalEvent]
    private void OnOneShotShutdown(Entity<CEUserSpriteAnimationComponent> ent, ref ComponentShutdown args)
    {
        if (TerminatingOrDeleted(ent))
            return;

        if (!TryComp<CEAnimationControllerComponent>(ent, out var controller))
            return;

        // ComponentShutdown fires while the component is still present in HasComp,
        // so pass ignoreOneShot: true to bypass that guard.
        RestartLoop((ent.Owner, controller), ignoreOneShot: true);
    }
}

