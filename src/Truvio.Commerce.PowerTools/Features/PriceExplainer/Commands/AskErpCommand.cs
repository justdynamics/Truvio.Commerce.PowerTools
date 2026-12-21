using Dynamicweb.CoreUI.Data;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Dw;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Queries;
using Truvio.Commerce.PowerTools.Shared.Security;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Commands;

/// <summary>
/// The "Ask Business Central" click. The only place in PowerTools that contacts an ERP on
/// purpose. A failed question is an answer too: the screen shows it, so the command succeeds.
/// </summary>
public sealed class AskErpCommand : CommandBase
{
    /// <summary>Shared with the screen that opens next, which reads the answer under it.</summary>
    public string Token { get; set; } = string.Empty;

    public string AccountKey { get; set; } = string.Empty;
    public string ProductId { get; set; } = string.Empty;
    public string VariantId { get; set; } = string.Empty;
    public string LanguageId { get; set; } = string.Empty;
    public string CurrencyCode { get; set; } = string.Empty;
    public string CountryCode { get; set; } = string.Empty;
    public string ShopId { get; set; } = string.Empty;
    public double Quantity { get; set; } = 1;
    public string Date { get; set; } = string.Empty;

    public override CommandResult Handle()
    {
        if (!PowerToolsAccess.CanUsePriceExplainer())
            return new CommandResult { Status = CommandResult.ResultType.NotAllowed };
        if (string.IsNullOrEmpty(Token) || string.IsNullOrEmpty(ProductId))
            return new CommandResult { Status = CommandResult.ResultType.Invalid, Message = "No product selected." };

        var question = new PriceExplainQuery
        {
            AccountKey = AccountKey, ProductId = ProductId, VariantId = VariantId, LanguageId = LanguageId,
            CurrencyCode = CurrencyCode, CountryCode = CountryCode, ShopId = ShopId, Quantity = Quantity, Date = Date
        }.ToRequest();
        ErpAskStore.Set(Token, DwErpAsk.Ask(question));
        return new CommandResult { Status = CommandResult.ResultType.Ok };
    }
}
