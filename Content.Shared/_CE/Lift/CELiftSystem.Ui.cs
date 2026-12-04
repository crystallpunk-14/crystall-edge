namespace Content.Shared._CE.Lift;

/// <summary>
/// The platform's button: it opens the floor menu (<see cref="CELiftPlatformUiKey"/>), and the floor picked there is
/// where the platform rides.
/// </summary>
public sealed partial class CELiftSystem
{
    [SubscribeLocalEvent]
    private void OnUiOpened(Entity<CELiftPlatformComponent> ent, ref BoundUIOpenedEvent args)
    {
        // The server knows every level; a client may not see them all.
        if (_net.IsClient)
            return;

        UpdateUi(ent);
    }

    [SubscribeLocalEvent]
    private void OnRideMessage(Entity<CELiftPlatformComponent> ent, ref CELiftRideMessage args)
    {
        if (TryRideTo(ent, args.Level) is { } error)
            _popup.PopupEntity(Loc.GetString(error), ent, args.Actor);
    }

    /// <summary>
    /// Sends the floors the platform can ride to, to whoever has its menu open.
    /// </summary>
    public void UpdateUi(Entity<CELiftPlatformComponent> ent)
    {
        if (!_zPhysicsQuery.TryComp(ent, out var z))
            return;

        SettleIfBlocked(ent);

        var stops = new List<int>();
        GetStops(ent, stops);
        _ui.SetUiState(ent.Owner, CELiftPlatformUiKey.Key, new CELiftPlatformBuiState(stops, z.CurrentZLevel, ent.Comp.Home));
    }
}
