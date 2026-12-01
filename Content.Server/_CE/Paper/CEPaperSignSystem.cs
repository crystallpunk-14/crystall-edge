using Content.Server._CE.CrewManifest;
using Content.Shared._CE.Paper;
using Content.Shared._CE.Pen;
using Content.Shared.Interaction;
using Content.Shared.Mind;
using Content.Shared.Paper;
using Content.Shared.Popups;
using Content.Shared.StationRecords;
using Content.Shared.StationRecords.Systems;
using Robust.Server.GameObjects;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Containers;
using Robust.Shared.Timing;

namespace Content.Server._CE.Paper;

/// <summary>
/// Puts the personal signature of a pen user, taken from their city record, on a paper.
/// </summary>
public sealed partial class CEPaperSignSystem : EntitySystem
{
    [Dependency] private CECrewManifestSystem _manifest = default!;
    [Dependency] private IGameTiming _timing = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedContainerSystem _container = default!;
    [Dependency] private SharedInteractionSystem _interaction = default!;
    [Dependency] private SharedMindSystem _mind = default!;
    [Dependency] private SharedPopupSystem _popup = default!;
    [Dependency] private StationRecordsSystem _stationRecords = default!;
    [Dependency] private UserInterfaceSystem _ui = default!;

    [Dependency] private EntityQuery<CEPenComponent> _penQuery = default!;

    [SubscribeLocalEvent]
    private void OnSign(Entity<PaperComponent> paper, ref CEPaperSignEvent args)
    {
        var user = args.User;

        if (!_interaction.InRangeUnobstructed(user, paper.Owner))
            return;

        if (!_mind.TryGetMind(user, out var mindId, out _) ||
            !_manifest.TryGetCharacterRecord(mindId, out var key) ||
            !_stationRecords.TryGetRecord<GeneralStationRecord>(key.Value, out var record))
        {
            _popup.PopupEntity(Loc.GetString("ce-paper-sign-no-record"), paper, user);
            return;
        }

        var signatures = EnsureComp<CEPaperSignaturesComponent>(paper);
        var station = GetNetEntity(key.Value.OriginStation);

        foreach (var signature in signatures.Signatures)
        {
            if (signature.RecordId != key.Value.Id || signature.Station != station)
                continue;

            _popup.PopupEntity(Loc.GetString("ce-paper-sign-already"), paper, user);
            return;
        }

        signatures.Signatures.Add(new CEPaperSignature(key.Value.Id,
            station,
            record.Name,
            _timing.CurTime));
        Dirty(paper, signatures);

        if (_container.TryGetContainingContainer(paper.Owner, out var container))
        {
            var signed = new CEPaperSignedEvent(paper.Owner);
            RaiseLocalEvent(container.Owner, ref signed);
        }

        // Someone still writing must not overwrite the text under the new signature.
        if (paper.Comp.Mode == PaperComponent.PaperAction.Write)
        {
            paper.Comp.Mode = PaperComponent.PaperAction.Read;
            _ui.CloseUi(paper.Owner, PaperComponent.PaperUiKey.Key);
        }

        if (_penQuery.TryComp(args.Pen, out var pen))
            _audio.PlayPvs(pen.SignSound, paper);

        _popup.PopupEntity(Loc.GetString("ce-paper-sign-success", ("paper", paper)),
            paper,
            user,
            PopupType.Medium);
        _popup.PopupEntity(Loc.GetString("ce-paper-sign-success-others", ("user", user), ("paper", paper)),
            paper,
            Robust.Shared.Player.Filter.PvsExcept(user),
            true);
    }
}
