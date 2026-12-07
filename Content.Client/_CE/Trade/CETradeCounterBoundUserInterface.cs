using Content.Shared._CE.Trade;
using Robust.Client.UserInterface;

namespace Content.Client._CE.Trade;

public sealed class CETradeCounterBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey)
{
    private CETradeCounterWindow? _window;

    protected override void Open()
    {
        base.Open();

        _window = this.CreateWindow<CETradeCounterWindow>();
        _window.Title = EntMan.GetComponent<MetaDataComponent>(Owner).EntityName;
        _window.OnDeal += (offer, count) => SendMessage(new CETradeDealMessage(offer, count));

        // The tabs depend on the player, so they are not in the state shared by everyone at the counter.
        // Sent as predicted to stay behind the predicted opening of the UI: a plain message can overtake it
        // within a tick, and the server drops messages for a UI that is not open yet.
        SendPredictedMessage(new CETradeListsRequestMessage());
    }

    protected override void UpdateState(BoundUserInterfaceState state)
    {
        base.UpdateState(state);

        if (state is CETradeCounterState counter)
            _window?.SetOffers(counter.Offers);
    }

    protected override void ReceiveMessage(BoundUserInterfaceMessage message)
    {
        base.ReceiveMessage(message);

        if (message is CETradeListsMessage lists)
            _window?.SetLists(lists.Lists);
    }
}
