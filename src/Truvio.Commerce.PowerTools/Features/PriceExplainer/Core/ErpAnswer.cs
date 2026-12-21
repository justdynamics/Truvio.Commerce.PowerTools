namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>The outcome of one "Ask Business Central" click: a price, or the reason there is none.</summary>
public sealed record ErpAnswer
{
    /// <summary>The question this answers; an answer is never shown for another context.</summary>
    public string Question { get; init; } = string.Empty;
    public ErpAskRoute Route { get; init; }
    public string Connection { get; init; } = string.Empty;
    public DateTime AskedAt { get; init; }
    public ErpPrice? Price { get; init; }
    public string Currency { get; init; } = string.Empty;
    /// <summary>Why there is no price: the ERP's own message where it sent one.</summary>
    public string Failure { get; init; } = string.Empty;
    public string Remark { get; init; } = string.Empty;
    /// <summary>Order and order line rows found under the test cart's id afterwards; null when not checked.</summary>
    public int? RowsLeftBehind { get; init; }
}
