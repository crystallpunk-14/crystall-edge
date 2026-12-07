using Robust.Client.UserInterface;

namespace Content.Client._CE.Trade;

/// <summary>
/// Client side of the shop counter UI. Has no window yet.
/// </summary>
public sealed class CETradeCounterBoundUserInterface(EntityUid owner, Enum uiKey) : BoundUserInterface(owner, uiKey);
