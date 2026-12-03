using System.Numerics;
using Content.Client.Audio;
using Content.Shared._CE.Water;
using Content.Shared._CE.ZLevels.Core.EntitySystems;
using Content.Shared.GameTicking;
using Robust.Client.Player;
using Robust.Shared.Audio;
using Robust.Shared.Audio.Components;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Client._CE.Water;

/// <summary>
/// The roar of waterfalls near the local player. Falls are gathered into areas a few tiles across, each with one
/// looping sound at the middle of its falls, louder the more water falls there; only the nearest areas play.
/// Falls on the levels just above and below are heard too, quieter (<c>CEZLevelAudioSystem</c>).
/// </summary>
public sealed partial class CEWaterfallSoundSystem : EntitySystem
{
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private CEClientWaterSystem _water = default!;
    [Dependency] private CESharedZLevelsSystem _zLevels = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;
    [Dependency] private ContentAudioSystem _contentAudio = default!;

    private static readonly SoundSpecifier FallSound = new SoundPathSpecifier("/Audio/_CE/Ambience/Loops/water.ogg");

    /// <summary>
    /// Falls this far from the player (in tiles, on any of the levels heard) are heard.
    /// </summary>
    private const int HearRange = 14;

    /// <summary>
    /// Falls are gathered into square areas of this many tiles a side, one sound each.
    /// </summary>
    private const int AreaSize = 4;

    /// <summary>
    /// Most waterfall sounds playing at once.
    /// </summary>
    private const int MaxSounds = 4;

    /// <summary>
    /// Volume of the heaviest fall a single tile can have; a whole curtain of falls is louder still.
    /// </summary>
    private const float FullVolume = -4f;

    private const float FadeTime = 1f;

    private static readonly TimeSpan UpdateInterval = TimeSpan.FromSeconds(0.5);

    private readonly Dictionary<(EntityUid Grid, Vector2i Area), EntityUid> _streams = new();
    private readonly Dictionary<(EntityUid Grid, Vector2i Area), FallArea> _areas = new();
    private readonly List<KeyValuePair<(EntityUid Grid, Vector2i Area), FallArea>> _nearest = new();
    private readonly HashSet<(EntityUid Grid, Vector2i Area)> _wanted = new();
    private readonly List<(EntityUid Grid, Vector2i Area)> _stop = new();
    private TimeSpan _nextUpdate;

    private record struct FallArea(Vector2 WeightedPosition, float Strength, float Distance);

    public override void Shutdown()
    {
        base.Shutdown();
        StopAll();
    }

    [SubscribeNetworkEvent]
    private void OnRoundRestart(RoundRestartCleanupEvent ev)
    {
        StopAll();
    }

    public override void FrameUpdate(float frameTime)
    {
        base.FrameUpdate(frameTime);

        var now = _timing.RealTime;
        if (now < _nextUpdate)
            return;

        _nextUpdate = now + UpdateInterval;

        _areas.Clear();
        if (_player.LocalEntity is { } player
            && TryComp(player, out TransformComponent? xform)
            && xform.MapUid is { } map)
        {
            var position = _transform.GetWorldPosition(xform);

            // On CE z-levels a level's map is its grid, and positions match from level to level.
            for (var offset = -1; offset <= 1; offset++)
            {
                if (offset == 0)
                    GatherFalls(map, position);
                else if (_zLevels.TryMapOffset(map, offset, out var other))
                    GatherFalls(other, position);
            }
        }

        UpdateStreams();
    }

    private void GatherFalls(EntityUid grid, Vector2 position)
    {
        if (!_water.HasFalls(grid) || _water.GetChunks(grid) is not { } chunks)
            return;

        var center = new Vector2i((int) MathF.Floor(position.X), (int) MathF.Floor(position.Y));
        var from = CEWaterChunk.GetChunkIndices(center - new Vector2i(HearRange, HearRange));
        var to = CEWaterChunk.GetChunkIndices(center + new Vector2i(HearRange, HearRange));

        for (var chunkY = from.Y; chunkY <= to.Y; chunkY++)
        {
            for (var chunkX = from.X; chunkX <= to.X; chunkX++)
            {
                var chunkIndices = new Vector2i(chunkX, chunkY);
                if (!chunks.TryGetValue(chunkIndices, out var chunk) || chunk.Fall == null)
                    continue;

                for (var i = 0; i < chunk.Fall.Length; i++)
                {
                    var strength = chunk.GetFall(i);
                    if (strength <= 0)
                        continue;

                    var tile = CEWaterChunk.GetTile(chunkIndices, i);
                    var tileCenter = tile + new Vector2(0.5f, 0.5f);
                    if ((tileCenter - position).Length() > HearRange)
                        continue;

                    var key = (grid, new Vector2i(
                        (int) MathF.Floor(tile.X / (float) AreaSize),
                        (int) MathF.Floor(tile.Y / (float) AreaSize)));

                    var area = _areas.GetValueOrDefault(key);
                    area.WeightedPosition += tileCenter * strength;
                    area.Strength += strength;
                    _areas[key] = area;
                }
            }
        }
    }

    private void UpdateStreams()
    {
        _nearest.Clear();
        foreach (var (key, area) in _areas)
        {
            var middle = area.WeightedPosition / area.Strength;
            var distance = _player.LocalEntity is { } player
                ? (middle - _transform.GetWorldPosition(player)).Length()
                : 0f;

            _nearest.Add(new(key, area with { Distance = distance }));
        }

        _nearest.Sort((a, b) => a.Value.Distance.CompareTo(b.Value.Distance));

        _wanted.Clear();
        for (var i = 0; i < Math.Min(_nearest.Count, MaxSounds); i++)
        {
            var (key, area) = _nearest[i];
            _wanted.Add(key);

            var middle = area.WeightedPosition / area.Strength;

            // Every doubling of the water falling adds 3 dB.
            var volume = FullVolume + 10f * MathF.Log10(MathF.Max(area.Strength, 0.05f));

            if (_streams.TryGetValue(key, out var stream) && Exists(stream))
            {
                _audio.SetVolume(stream, volume);
                continue;
            }

            var played = _audio.PlayStatic(
                FallSound,
                Filter.Local(),
                new EntityCoordinates(key.Grid, middle),
                false,
                AudioParams.Default
                    .WithLoop(true)
                    .WithVolume(volume)
                    .WithMaxDistance(HearRange + AreaSize)
                    .WithPlayOffset(_random.NextFloat(0f, 30f)));

            if (played is not { } audio)
                continue;

            _streams[key] = audio.Entity;
            _contentAudio.FadeIn(audio.Entity, audio.Component, FadeTime);
        }

        _stop.Clear();
        foreach (var key in _streams.Keys)
        {
            if (!_wanted.Contains(key))
                _stop.Add(key);
        }

        foreach (var key in _stop)
        {
            _streams.Remove(key, out var stream);
            if (TryComp(stream, out AudioComponent? audio))
                _contentAudio.FadeOut(stream, audio, FadeTime);
        }
    }

    private void StopAll()
    {
        foreach (var stream in _streams.Values)
        {
            _audio.Stop(stream);
        }

        _streams.Clear();
    }
}
