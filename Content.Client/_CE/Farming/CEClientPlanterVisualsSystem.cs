using System.Numerics;
using Content.Client.DisplacementMap;
using Content.Shared._CE.Farming.Components;
using Content.Shared._CE.Farming.Planter;
using Content.Shared.Clothing;
using Content.Shared.Item;
using Robust.Client.GameObjects;
using Robust.Shared.Containers;
using Robust.Shared.Utility;

namespace Content.Client._CE.Farming;

/// <summary>
/// Draws potted plants on whatever holds them, by copying the layers of the plant's own sprite.
/// </summary>
public sealed partial class CEClientPlanterVisualsSystem : EntitySystem
{
    [Dependency] private CESharedPlanterSystem _planter = default!;
    [Dependency] private DisplacementMapSystem _displacement = default!;
    [Dependency] private SharedItemSystem _item = default!;
    [Dependency] private SpriteSystem _sprite = default!;

    private const string LayerPrefix = "ce-plant-";

    [SubscribeLocalEvent]
    private void OnPlantVisualsUpdated(Entity<CEPlantPottedComponent> ent, ref CEPlantVisualsUpdatedEvent args)
    {
        Refresh(ent);
    }

    // A visualizer may have hidden or shown layers of the plant
    [SubscribeLocalEvent(after: [typeof(GenericVisualizerSystem)])]
    private void OnPottedAppearance(Entity<CEPlantPottedComponent> ent, ref AppearanceChangeEvent args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnPottedState(Entity<CEPlantPottedComponent> ent, ref AfterAutoHandleStateEvent args)
    {
        Refresh(ent);
    }

    [SubscribeLocalEvent]
    private void OnInserted(Entity<CEPlanterVisualsComponent> ent, ref EntInsertedIntoContainerMessage args)
    {
        UpdatePlanter(ent);
    }

    [SubscribeLocalEvent]
    private void OnRemoved(Entity<CEPlanterVisualsComponent> ent, ref EntRemovedFromContainerMessage args)
    {
        UpdatePlanter(ent);
    }

    [SubscribeLocalEvent]
    private void OnEquipmentVisuals(Entity<CEPlantPottedComponent> ent, ref GetEquipmentVisualsEvent args)
    {
        if (!TryComp<CEPlanterWornVisualsComponent>(args.Equipee, out var visuals))
            return;

        // The displacement maps expect the plant sprite centered on the layer, so its ground offsets are ignored
        var rsiOverride = CompOrNull<CEPlantHeadPatternComponent>(ent)?.Sprite;
        AddPlantLayers(ent, visuals.Offset, false, args.Layers, rsiOverride);
    }

    [SubscribeLocalEvent]
    private void OnEquipmentVisualsUpdated(Entity<CEPlantPottedComponent> ent, ref EquipmentVisualsUpdatedEvent args)
    {
        if (!TryComp<CEPlanterWornVisualsComponent>(args.Equipee, out var visuals)
            || !TryComp<CEPlantHeadPatternComponent>(ent, out var pattern)
            || !visuals.Displacements.TryGetValue(pattern.Pattern, out var displacement)
            || !TryComp<SpriteComponent>(args.Equipee, out var sprite))
            return;

        var keys = new List<string>();
        foreach (var key in args.RevealedLayers)
        {
            if (key.StartsWith(LayerPrefix))
                keys.Add(key);
        }

        foreach (var key in keys)
        {
            if (!_sprite.LayerMapTryGet((args.Equipee, sprite), key, out var index, false))
                continue;

            // Added to the revealed set, so the clothing system removes it together with the layer
            if (_displacement.TryAddDisplacement(displacement, (args.Equipee, sprite), index, key, out var displacementKey))
                args.RevealedLayers.Add(displacementKey);
        }
    }

    private void Refresh(Entity<CEPlantPottedComponent> ent)
    {
        _item.VisualsChanged(ent);

        if (TryComp<CEPlanterVisualsComponent>(ent.Comp.Planter, out var visuals))
            UpdatePlanter((ent.Comp.Planter, visuals));
    }

    private void UpdatePlanter(Entity<CEPlanterVisualsComponent> ent)
    {
        if (TerminatingOrDeleted(ent) || !TryComp<SpriteComponent>(ent, out var sprite))
            return;

        foreach (var key in ent.Comp.Layers)
        {
            _sprite.RemoveLayer((ent, sprite), key, false);
        }

        ent.Comp.Layers.Clear();

        if (!_planter.TryGetPlant(ent.Owner, out var plant))
            return;

        var layers = new List<(string, PrototypeLayerData)>();
        AddPlantLayers(plant.Value, ent.Comp.Offset, true, layers);

        foreach (var (key, data) in layers)
        {
            var index = _sprite.AddLayer((ent, sprite), data, null);
            _sprite.LayerMapSet((ent, sprite), key, index);
            ent.Comp.Layers.Add(key);
        }
    }

    /// <summary>
    /// Collects the visible layers drawn from the plant's own RSI. Layers with a separate RSI are ground-only
    /// effects such as wet soil.
    /// </summary>
    private void AddPlantLayers(
        EntityUid plant,
        Vector2 offset,
        bool keepGroundOffsets,
        List<(string, PrototypeLayerData)> result,
        ResPath? rsiOverride = null)
    {
        if (!TryComp<SpriteComponent>(plant, out var sprite) || sprite.BaseRSI is not { } rsi)
            return;

        var index = 0;
        foreach (var spriteLayer in sprite.AllLayers)
        {
            if (spriteLayer is not SpriteComponent.Layer layer || !layer.Visible || layer.RSI != null)
                continue;

            if (layer.State.Name is not { } state)
                continue;

            var layerOffset = offset;
            if (keepGroundOffsets)
                layerOffset += sprite.Offset + layer.Offset;

            result.Add((LayerPrefix + index, new PrototypeLayerData
            {
                RsiPath = (rsiOverride ?? rsi.Path).ToString(),
                State = state,
                Shader = layer.ShaderPrototype?.Id,
                Color = layer.Color,
                Offset = layerOffset,
            }));
            index++;
        }
    }
}
