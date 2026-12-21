namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>The Live Integration settings that decide who sets a price, as they apply to one shop.</summary>
public sealed record LiveIntegrationSpec
{
    /// <summary>False when no enabled Live Integration instance covers the shop.</summary>
    public bool Enabled { get; init; }
    public string Instance { get; init; } = string.Empty;
    public bool LivePrices { get; init; }
    public bool LivePricesForAnonymous { get; init; }
    /// <summary>Live prices are switched off on the customer or one of its groups.</summary>
    public bool LivePricesOffForCustomer { get; init; }
    /// <summary>"None", "Full", "Cart only" or "Only on Order Complete".</summary>
    public string CartCommunication { get; init; } = string.Empty;
    public bool CartForAnonymous { get; init; }
    /// <summary>Every connection the instance can use; more than one when it is chosen per customer or shop.</summary>
    public IReadOnlyList<string> Connections { get; init; } = [];
    public string NumberCulture { get; init; } = string.Empty;
}
