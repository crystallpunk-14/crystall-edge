using System.Numerics;
using Content.Shared.Chemistry.Components;
using Content.Shared.FixedPoint;
using Content.Shared.Fluids;
using Content.Shared.Interaction;
using Content.Shared.Popups;
using Content.Shared.Storage;
using Content.Shared.Timing;
using Content.Shared.Weapons.Melee;
using Robust.Shared.Audio.Systems;

namespace Content.Server._CE.Footprints;

// Content.Server._CE.Solution namespace shadows the type otherwise.
using Solution = Content.Shared.Chemistry.Components.Solution;

/// <summary>
/// Mopping footprints with an absorbent.
/// </summary>
public sealed partial class CEFootprintSystem
{
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private UseDelaySystem _useDelay = default!;
    [Dependency] private SharedMeleeWeaponSystem _melee = default!;

    /// <summary>
    /// Clicking a tile with an absorbent wipes all footprints on it, whatever exactly was clicked.
    /// </summary>
    [SubscribeLocalEvent]
    private void OnMopTile(Entity<AbsorbentComponent> ent, ref BeforeRangedInteractEvent args)
    {
        if (args.Handled || !args.CanReach)
            return;

        // Puddles are mopped, buckets and bags are used the usual way.
        if (args.Target is { } target &&
            (_puddleQuery.HasComp(target) || HasComp<RefillableSolutionComponent>(target) || HasComp<StorageComponent>(target)))
            return;

        if (_transform.GetGrid(args.ClickLocation) is not { } gridUid || !_gridQuery.TryComp(gridUid, out var grid))
            return;

        var tile = _map.TileIndicesFor(gridUid, grid, args.ClickLocation);
        if (!CollectFootprints((gridUid, grid), tile))
            return;

        args.Handled = true;

        if (TryComp<UseDelayComponent>(ent, out var useDelay) && _useDelay.IsDelayed((ent.Owner, useDelay)))
            return;

        if (!_solution.TryGetSolution(ent.Owner, ent.Comp.SolutionName, out var absorberEnt, out var absorberSolution))
            return;

        var water = FixedPoint2.Zero;
        if (ent.Comp.UseAbsorberSolution)
        {
            water = absorberSolution.GetTotalPrototypeQuantity(_puddle.GetAbsorbentReagents(absorberSolution));
            if (water == FixedPoint2.Zero)
            {
                _popup.PopupEntity(Loc.GetString("mopping-system-no-water", ("used", ent.Owner)), ent, args.User);
                return;
            }
        }
        else if (absorberSolution.AvailableVolume <= FixedPoint2.Zero)
        {
            _popup.PopupEntity(Loc.GetString("mopping-system-puddle-space", ("used", ent.Owner)), ent, args.User);
            return;
        }

        var picked = DeleteFootprints();

        // The water spent on wiping stays on the floor and dries out.
        if (ent.Comp.UseAbsorberSolution)
        {
            absorberSolution.SplitSolutionWithOnly(FixedPoint2.Min(picked.Volume, water),
                _puddle.GetAbsorbentReagents(absorberSolution));
        }

        // Whatever doesn't fit is smeared away.
        _solution.AddSolution(absorberEnt.Value, picked.SplitSolution(absorberSolution.AvailableVolume));

        // Same feedback as mopping a puddle in SharedAbsorbentSystem.
        var coords = _map.GridTileToLocal(gridUid, grid, tile);
        _audio.PlayPvs(ent.Comp.PickupSound, coords);
        Spawn(ent.Comp.MoppedEffect, coords);

        if (useDelay != null)
            _useDelay.TryResetDelay((ent.Owner, useDelay));

        var userXform = Transform(args.User);
        var localPos = Vector2.Transform(_transform.ToMapCoordinates(coords).Position, _transform.GetInvWorldMatrix(userXform));
        localPos = userXform.LocalRotation.RotateVec(localPos);

        // The handler runs only on the server, so the user doesn't predict the lunge and needs it sent too.
        _melee.DoLunge(args.User, ent, Angle.Zero, localPos, null, predicted: false);
    }
}
