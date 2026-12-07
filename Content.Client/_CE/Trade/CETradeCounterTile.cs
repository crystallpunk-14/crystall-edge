using System.Numerics;
using Content.Client._CE.UserInterface;
using Content.Shared._CE.Trade;
using Content.Client.Stylesheets;
using Content.Client.UserInterface.Controls;
using Robust.Client.Graphics;
using Robust.Client.UserInterface;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._CE.Trade;

/// <summary>
/// One offer on the shop window's showcase: icon, price and what is left of it.
/// </summary>
public sealed class CETradeCounterTile : ContainerButton
{
    // A tile grows if its price needs more.
    public const int TileWidth = 84;
    private const int TileHeight = 92;

    private static readonly Color AccentColor = Color.FromHex("#e9c27b");
    private static readonly Color BadgeColor = Color.FromHex("#333333");
    private static readonly Color LastBadgeColor = Color.FromHex("#7a3030");

    private readonly PanelContainer _badge;
    private readonly StyleBoxFlat _badgeBox = new();
    private readonly Label _badgeText;
    private readonly PanelContainer _frame;

    public bool Selected
    {
        set => _frame.Visible = value;
    }

    /// <param name="edge">Color of the lower edge, marks the kind of the offer.</param>
    public CETradeCounterTile(Control icon, CETradePartyEntry entry, bool barter, bool rare, Color edge)
    {
        MinSize = new Vector2(TileWidth, TileHeight);
        AddStyleClass(ListContainer.StyleClassListContainerButton);

        AddChild(new PanelContainer
        {
            VerticalAlignment = VAlignment.Bottom,
            SetHeight = 4,
            PanelOverride = new StyleBoxFlat(edge),
        });

        var content = new BoxContainer
        {
            Orientation = BoxContainer.LayoutOrientation.Vertical,
            VerticalAlignment = VAlignment.Center,
            Margin = new Thickness(4, 0, 4, 4),
        };

        icon.HorizontalAlignment = HAlignment.Center;
        content.AddChild(icon);

        if (barter)
        {
            content.AddChild(new Label
            {
                Text = Loc.GetString("ce-trade-window-barter"),
                StyleClasses = { StyleClass.LabelSubText },
                HorizontalAlignment = HAlignment.Center,
            });
        }
        else
        {
            var price = new BoxContainer
            {
                Orientation = BoxContainer.LayoutOrientation.Horizontal,
                HorizontalAlignment = HAlignment.Center,
                // Evens out the margin the price control leaves after its last coin.
                Margin = new Thickness(5, 0, 0, 0),
            };

            if (entry.Receive > 0)
                price.AddChild(new Label { Text = "+", Margin = new Thickness(0, 0, 2, 0) });

            price.AddChild(new CEPriceControl(CESharedTradeSystem.GetTotal(entry.Pay > 0 ? entry.Pay : entry.Receive, 1)));
            content.AddChild(price);
        }

        AddChild(content);

        _badgeText = new Label { StyleClasses = { StyleClass.LabelSubText }, FontColorOverride = Color.White };
        _badgeBox.SetContentMarginOverride(StyleBox.Margin.Horizontal, 4);
        _badge = new PanelContainer
        {
            HorizontalAlignment = HAlignment.Right,
            VerticalAlignment = VAlignment.Top,
            Margin = new Thickness(2),
            PanelOverride = _badgeBox,
            Children = { _badgeText },
        };
        AddChild(_badge);

        if (rare)
        {
            AddChild(new Label
            {
                Text = "✦",
                FontColorOverride = Color.FromHex("#c79bff"),
                HorizontalAlignment = HAlignment.Left,
                VerticalAlignment = VAlignment.Top,
                Margin = new Thickness(4, 1),
            });
        }

        _frame = new PanelContainer
        {
            Visible = false,
            PanelOverride = new StyleBoxFlat(Color.Transparent)
            {
                BorderColor = AccentColor,
                BorderThickness = new Thickness(2),
            },
        };
        AddChild(_frame);
    }

    /// <param name="stock">Deals left tonight, unlimited when null.</param>
    /// <param name="affordable">Whether the player can make at least one deal.</param>
    public void Update(int? stock, bool affordable)
    {
        _badge.Visible = stock != null;
        if (stock is { } left)
        {
            _badgeText.Text = left > 0
                ? Loc.GetString("ce-trade-window-stock-badge", ("count", left))
                : Loc.GetString("ce-trade-window-stock-badge-out");
            _badgeBox.BackgroundColor = left > 1 ? BadgeColor : LastBadgeColor;
        }

        var alpha = stock == 0 ? 0.25f : affordable ? 1f : 0.55f;
        Modulate = Color.White.WithAlpha(alpha);
    }
}
