using System.Numerics;
using System.Runtime.InteropServices;
using Content.Shared._CE.Water;
using Robust.Client.Graphics;
using Robust.Shared.Enums;
using Robust.Shared.Map;
using Robust.Shared.Map.Components;
using Robust.Shared.Prototypes;
using DrawDepth = Content.Shared.DrawDepth.DrawDepth;

namespace Content.Client._CE.Water;

/// <summary>
/// Sheets of falling water and the spray at their foot (<see cref="CEWaterfallMesh"/>), drawn among entities right
/// after walls and mobs (CE walls draw at the depth of mobs). A sheet stands against the side of its tile the water comes
/// over, so it covers the face of the wall there, and a mob standing in it or behind it; a mob in front of it doesn't reach up into it.
/// Runs in every z-level render pass, each pass drawing only the grids of its own map.
/// Camera rotation is assumed to snap to 90 degrees.
/// </summary>
public sealed partial class CEWaterfallOverlay : Overlay
{
    [Dependency] private IEntityManager _entity = default!;
    [Dependency] private IPrototypeManager _prototype = default!;

    private static readonly ProtoId<ShaderPrototype> FallShader = "CEWaterFall";

    private readonly CEClientWaterSystem _water;
    private readonly SharedMapSystem _map;
    private readonly SharedTransformSystem _transform;
    private readonly CEWaterfallMesh _mesh;
    private readonly List<DrawVertexUV2DColor> _vertices = new();
    private ShaderInstance? _shader;

    private List<Entity<MapGridComponent>> _grids = new();

    public override OverlaySpace Space => OverlaySpace.WorldSpaceEntities;

    public CEWaterfallOverlay()
    {
        IoCManager.InjectDependencies(this);

        // Drawn before the first sprite at this depth or above, so after walls and mobs.
        ZIndex = (int) DrawDepth.OverMobs;

        _water = _entity.System<CEClientWaterSystem>();
        _map = _entity.System<SharedMapSystem>();
        _transform = _entity.System<SharedTransformSystem>();
        _mesh = new CEWaterfallMesh(_entity);
    }

    protected override void DisposeBehavior()
    {
        base.DisposeBehavior();
        _shader?.Dispose();
        _shader = null;
    }

    protected override bool BeforeDraw(in OverlayDrawArgs args)
    {
        return args.MapId != MapId.Nullspace && args.Viewport.Eye != null;
    }

    protected override void Draw(in OverlayDrawArgs args)
    {
        var handle = args.WorldHandle;
        var screenUp = (-args.Viewport.Eye!.Rotation).RotateVec(new Vector2(0, 1));

        _grids.Clear();
        _map.FindGridsIntersecting(args.MapId, args.WorldAABB, ref _grids, approx: true, includeMap: true);

        // The shader has no parameters of its own, so one instance serves every grid.
        _shader ??= _prototype.Index(FallShader).InstanceUnique();
        handle.UseShader(_shader);

        foreach (var grid in _grids)
        {
            if (!_water.HasFalls(grid) || _water.GetChunks(grid) is not { } chunks)
                continue;

            var (_, worldRot, worldMatrix, invMatrix) = _transform.GetWorldPositionRotationMatrixWithInv(grid.Owner);
            handle.SetTransform(worldMatrix);

            // Enlarged: a column rises well above its tile on the screen.
            var localBounds = invMatrix.TransformBox(args.WorldBounds).Enlarged(2);
            var up = CEWaterOverlay.SnapToCardinal((-worldRot).RotateVec(screenUp));
            var angle = CEWaterOverlay.GetAngle(up);

            _mesh.Gather(grid, chunks, localBounds, up);

            foreach (var fall in _mesh.Falls)
            {
                _mesh.AddColumn(_vertices, fall, angle, up);
            }

            // The spray flies in front of the columns.
            foreach (var fall in _mesh.Falls)
            {
                _mesh.AddSpray(_vertices, fall, angle);
            }

            if (_vertices.Count > 0)
            {
                handle.DrawPrimitives(DrawPrimitiveTopology.TriangleList, Texture.White, CollectionsMarshal.AsSpan(_vertices));
                _vertices.Clear();
            }
        }

        handle.UseShader(null);
        handle.SetTransform(Matrix3x2.Identity);
    }
}
