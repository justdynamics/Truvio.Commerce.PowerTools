namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>How the ERP can be asked for one price, given the Live Integration settings.</summary>
public enum ErpAskRoute
{
    None,
    ProductPrice,
    TestCart
}
