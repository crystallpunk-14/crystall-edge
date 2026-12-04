using System.Diagnostics.CodeAnalysis;
using Content.Server._CE.Confirm;
using Content.Server._CE.ZLevels.Core;
using Content.Server.EUI;
using Content.Server.GameTicking;
using Content.Server.Ghost;
using Content.Server.Station.Events;
using Content.Server.Station.Systems;
using Content.Shared._CE.Character;
using Content.Shared._CE.Roundflow;
using Content.Shared._CE.Speech;
using Content.Shared.Actions;
using Content.Shared.CCVar;
using Content.Shared.Database;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Popups;
using Content.Shared.Preferences;
using Robust.Shared.Audio;
using Robust.Shared.Configuration;
using Robust.Shared.EntitySerialization.Systems;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server._CE.Limbo;

// Limbo itself: its maps, the souls and the ways out.
public sealed partial class CELimboSystem
{
    private static readonly SoundSpecifier DeathSound = new SoundPathSpecifier("/Audio/_CE/Announce/murked.ogg");

    [Dependency] private IConfigurationManager _config = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private ISharedPlayerManager _player = default!;
    [Dependency] private CEZLevelsSystem _zLevels = default!;
    [Dependency] private EuiManager _eui = default!;
    [Dependency] private GameTicker _gameTicker = default!;
    [Dependency] private GhostSystem _ghost = default!;
    [Dependency] private MapLoaderSystem _mapLoader = default!;
    [Dependency] private MetaDataSystem _metaData = default!;
    [Dependency] private SharedActionsSystem _actions = default!;
    [Dependency] private SharedMapSystem _map = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StationSpawningSystem _stationSpawning = default!;

    /// <summary>
    /// Takes the player out of their character for good and puts them into a soul in limbo. Without a loaded
    /// limbo or a character profile the player becomes an ordinary observer instead.
    /// </summary>
    /// <param name="mind">The mind of the character being left.</param>
    /// <param name="reason">What the player is told on arrival.</param>
    /// <param name="body">Where to leave the observer, if the mind is already out of its body.</param>
    /// <returns>False if the mind has no player to take out.</returns>
    public bool SendToLimbo(Entity<MindComponent> mind, CELimboReason reason, EntityUid? body = null)
    {
        body ??= mind.Comp.CurrentEntity;
        var profile = CompOrNull<CECharacterComponent>(mind)?.Profile;

        if (!TryDepart(mind, out var newMind))
            return false;

        var soulMind = newMind.Value;
        if (profile == null || !TrySpawnSoul(profile, out var soul))
        {
            if (body != null && Exists(body))
                _ghost.SpawnGhost((soulMind.Owner, soulMind.Comp), body.Value);
            else
                _ghost.SpawnGhost((soulMind.Owner, soulMind.Comp));
        }
        else
        {
            _mind.TransferTo(soulMind.Owner, soul, mind: soulMind.Comp);
        }

        if (_player.TryGetSessionById(soulMind.Comp.UserId, out var session))
        {
            var sound = reason == CELimboReason.LeftRound ? null : DeathSound;
            RaiseNetworkEvent(
                new CEScreenPopupShowEvent(Loc.GetString(GetReasonTitle(reason)), audioPath: sound),
                session);
        }

        return true;
    }

    private static LocId GetReasonTitle(CELimboReason reason)
    {
        return reason switch
        {
            CELimboReason.Murk => "ce-limbo-reason-murk",
            CELimboReason.LeftRound => "ce-limbo-reason-left-round",
            _ => "ce-limbo-reason-death",
        };
    }

    [SubscribeLocalEvent]
    private void OnStationPostInit(Entity<CEStationLimboComponent> ent, ref StationPostInitEvent args)
    {
        var proto = ProtoMan.Index(ent.Comp.Map);
        var maps = new Dictionary<EntityUid, int>();

        for (var depth = 0; depth < proto.Maps.Count; depth++)
        {
            if (!_mapLoader.TryLoadMap(proto.Maps[depth], out var map, out _))
            {
                Log.Error($"Failed to load limbo map {proto.Maps[depth]}");
                continue;
            }

            _map.InitializeMap(map.Value.Comp.MapId);
            _metaData.SetEntityName(map.Value, $"Limbo [{depth}]");
            maps.Add(map.Value, depth);
        }

        // The network gives the maps the components of the prototype.
        _zLevels.TryAddMapsIntoNetwork(_zLevels.CreateMapNetwork(proto.Components), maps);
    }

    private bool TryGetSoulSpawn(out EntityCoordinates coordinates, [NotNullWhen(true)] out CEStationLimboComponent? config)
    {
        coordinates = default;
        config = null;

        var stations = EntityQueryEnumerator<CEStationLimboComponent>();
        if (!stations.MoveNext(out _, out config))
            return false;

        var points = new List<EntityCoordinates>();
        var query = EntityQueryEnumerator<CELimboSoulSpawnPointComponent, TransformComponent>();
        while (query.MoveNext(out _, out _, out var xform))
        {
            points.Add(xform.Coordinates);
        }

        if (points.Count == 0)
            return false;

        coordinates = _random.Pick(points);
        return true;
    }

    private bool TrySpawnSoul(HumanoidCharacterProfile profile, out EntityUid soul)
    {
        soul = default;
        if (!TryGetSoulSpawn(out var coordinates, out var config))
            return false;

        // Without a job and a station there is no gear, only the looks, the name and the voice.
        soul = _stationSpawning.SpawnPlayerMob(coordinates, null, profile, null);

        if (TryComp<CEBarkSpeechComponent>(soul, out var bark))
        {
            bark.BarkSpeech = profile.BarkVoice;
            bark.BasePitch = profile.BarkPitch;
        }

        foreach (var name in config.SoulRemoveComponents)
        {
            if (Factory.TryGetRegistration(name, out var registration))
                RemComp(soul, registration.Type);
            else
                Log.Error($"Unknown component {name} in the soul removal list");
        }

        EntityManager.AddComponents(soul, config.SoulAddComponents);

        // Whatever the species or its sounds granted: a soul has no actions.
        var actions = new List<EntityUid>();
        foreach (var action in _actions.GetActions(soul))
        {
            actions.Add(action);
        }

        foreach (var action in actions)
        {
            _actions.RemoveAction(soul, action);
        }

        EnsureComp<CELimboSoulComponent>(soul).EnteredAt = _timing.CurTime;
        return true;
    }

    // Souls have no hands and no complex interaction, so both a click and the use key end up here.
    [SubscribeLocalEvent]
    private void OnPortalActivate(Entity<CELimboPortalComponent> ent, ref ActivateInWorldEvent args)
    {
        if (args.Handled ||
            !TryComp<CELimboSoulComponent>(args.User, out var soul) ||
            !TryComp<ActorComponent>(args.User, out var actor))
        {
            return;
        }

        args.Handled = true;

        if (ent.Comp.Exit == CELimboExit.Lobby)
        {
            var delay = TimeSpan.FromSeconds(_config.GetCVar(CCVars.CELimboLobbyDelay));
            var left = soul.EnteredAt + delay - _timing.CurTime;
            if (left > TimeSpan.Zero)
            {
                var seconds = (int) Math.Ceiling(left.TotalSeconds);
                var message = Loc.GetString("ce-limbo-lobby-wait",
                    ("time", $"{seconds / 60}:{seconds % 60:00}"));
                _popup.PopupEntity(message, ent, args.User, PopupType.Medium);
                return;
            }
        }

        var user = args.User;
        var session = actor.PlayerSession;
        var exit = ent.Comp.Exit;
        _eui.OpenEui(
            new CEConfirmEui(ent.Comp.ConfirmTitle, ent.Comp.ConfirmText, () => LeaveLimbo(user, session, exit)),
            session);
    }

    private void LeaveLimbo(EntityUid soul, ICommonSession session, CELimboExit exit)
    {
        // The window may be answered long after it was opened, or twice.
        if (TerminatingOrDeleted(soul) ||
            EntityManager.IsQueuedForDeletion(soul) ||
            session.AttachedEntity != soul)
        {
            return;
        }

        if (exit == CELimboExit.Lobby)
        {
            _gameTicker.Respawn(session);
        }
        else
        {
            if (!_mind.TryGetMind(soul, out var mindId, out var mind))
                return;

            _ghost.SpawnGhost((mindId, mind), _gameTicker.GetObserverSpawnPoint());
        }

        _adminLog.Add(LogType.Mind, $"{session:player} left limbo: {exit}");
        QueueDel(soul);
    }
}

/// <summary>
/// Why the player ends up in limbo, shown to them on arrival.
/// </summary>
public enum CELimboReason : byte
{
    Death,
    Murk,
    LeftRound,
}
