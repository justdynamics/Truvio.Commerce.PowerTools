namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>What the Live Integration settings mean for the explained price, the cart and the ERP question.</summary>
public static class LiveIntegrationRules
{
    /// <summary>
    /// True unless the settings prove that the Live Integration price provider returns nothing.
    /// Unread settings (null) count as active, so no winner is claimed on a guess.
    /// </summary>
    public static bool ProviderCanSetPrice(LiveIntegrationSpec? spec, bool anonymous) =>
        spec is null || (spec.Enabled && spec.LivePrices && (anonymous ? spec.LivePricesForAnonymous : !spec.LivePricesOffForCustomer));

    public static bool ErpPricesCart(LiveIntegrationSpec? spec, bool anonymous) =>
        CoversCart(spec, anonymous) && spec!.CartCommunication is ("Full" or "Cart only");

    public static bool ErpPricesCompletedOrderOnly(LiveIntegrationSpec? spec, bool anonymous) =>
        CoversCart(spec, anonymous) && spec!.CartCommunication == "Only on Order Complete";

    public static (ErpAskRoute Route, string Reason) RouteFor(LiveIntegrationSpec? spec, bool anonymous)
    {
        if (spec is null)
            return (ErpAskRoute.None, "The Live Integration settings could not be read");
        if (!spec.Enabled)
            return (ErpAskRoute.None, "Live Integration is not enabled for this shop");
        if (ProviderCanSetPrice(spec, anonymous))
            return (ErpAskRoute.ProductPrice, "Live prices are on: a product price request");
        if (ErpPricesCart(spec, anonymous) || ErpPricesCompletedOrderOnly(spec, anonymous))
            return (ErpAskRoute.TestCart, "Live prices are off, cart communication is on: a calculation of a one-line test cart");
        return (ErpAskRoute.None, anonymous && (spec.LivePrices || spec.CartCommunication is not ("" or "None"))
            ? "Live Integration does not ask the ERP for anonymous visitors"
            : "Live prices and cart communication are both off");
    }

    public static string ConnectionText(IReadOnlyList<string> connections) => connections.Count switch
    {
        0 => "no connection is configured",
        1 => $"connection {connections[0]}",
        _ => $"one of {connections.Count} connections, chosen per customer or shop: {string.Join(", ", connections)}"
    };

    public static IReadOnlyList<ReportNote> Notes(LiveIntegrationSpec? spec, bool anonymous)
    {
        if (spec is null)
            return [new("Live Integration", "Check", "warn", string.Empty,
                "Live Integration is installed, but its settings could not be read. It is treated as a custom price provider")];
        if (!spec.Enabled)
            return [new("Live Integration", "Off", "info", string.Empty,
                "Installed, but not enabled for this shop. It sets no prices here")];

        var connection = ConnectionText(spec.Connections);
        var notes = new List<ReportNote>
        {
            ProviderCanSetPrice(spec, anonymous)
                ? new("Live prices", "On", "warn", string.Empty, $"The ERP can set the price shown on the site ({connection}). Opening this explanation runs Dynamicweb's own price calculation, which asks the ERP as a product page does")
                : new("Live prices", "Off", "info", string.Empty, spec.LivePrices
                    ? $"Off for {(anonymous ? "anonymous visitors" : "this customer")}, so Live Integration's price provider returns nothing here"
                    : "Off in Live Integration, so its price provider returns nothing and Dynamicweb's own price rule decides")
        };
        if (ErpPricesCart(spec, anonymous))
            notes.Add(new("Cart price", "Set by the ERP", "warn", string.Empty,
                $"Cart communication is \"{spec.CartCommunication}\": the ERP's answer replaces the prices in the cart, so the price explained here may not be what the customer pays. When the ERP does not answer, the cart keeps the site's price. Asked over {connection}"));
        else if (ErpPricesCompletedOrderOnly(spec, anonymous))
            notes.Add(new("Cart price", "Set at checkout", "warn", string.Empty,
                $"Cart communication is \"{spec.CartCommunication}\": the cart shows the site's price, and the ERP's answer replaces it when the order is completed. Asked over {connection}"));
        else
            notes.Add(new("Cart price", "Set by the site", "info", string.Empty,
                anonymous && !spec.CartForAnonymous ? "Cart communication is off for anonymous visitors" : "Cart communication is off"));
        return notes;
    }

    private static bool CoversCart(LiveIntegrationSpec? spec, bool anonymous) =>
        spec is { Enabled: true } && (!anonymous || spec.CartForAnonymous);
}
