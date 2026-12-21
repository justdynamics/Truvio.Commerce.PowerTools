using System.Globalization;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>The report lines for one ERP answer.</summary>
internal static class ErpAnswerNotes
{
    public static IReadOnlyList<ReportNote> For(ErpAnswer answer, double askedQuantity)
    {
        var how = answer.Route switch
        {
            ErpAskRoute.ProductPrice => "a product price request, because live prices are on",
            ErpAskRoute.TestCart => "a calculation of a one-line test cart, because live prices are off and cart communication is on",
            _ => "no request; nothing was sent"
        };
        var over = answer.Connection.Length == 0 ? "By " : $"Over {answer.Connection}, by ";
        var notes = new List<ReportNote>();
        if (answer.Price is { } price)
        {
            notes.Add(new("Unit price", "Business Central", "win", Amounts(price.NetUnitWithoutVat, price.NetUnitWithVat),
                price.DiscountWithoutVat != 0 || price.DiscountWithVat != 0
                    ? $"After the ERP's discounts; {Amounts(price.UnitWithoutVat, price.UnitWithVat)} before" : string.Empty));
            if (price.LineWithoutVat is double || price.LineWithVat is double)
                notes.Add(new("Line total", "Business Central", "info",
                    Amounts(price.LineWithoutVat + price.DiscountWithoutVat, price.LineWithVat + price.DiscountWithVat), string.Empty));
            if (price.Quantity is double priced && priced != askedQuantity)
                notes.Add(new("Quantity", "Check", "warn", $"{Number(priced)}", $"The ERP priced another quantity than the {Number(askedQuantity)} that was asked"));
        }
        else
            notes.Add(new("Answer", "Failed", "reject", string.Empty, answer.Failure));

        notes.Add(new("Asked", answer.Price is null ? "Failed" : "Answered", answer.Price is null ? "reject" : "ok",
            answer.AskedAt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss"), $"{over}{how}"));
        if (answer.Remark.Length > 0) notes.Add(new("Connection", "Check", "warn", string.Empty, answer.Remark));
        if (answer.RowsLeftBehind is int left)
            notes.Add(left == 0
                ? new("Test cart", "Nothing saved", "ok", string.Empty, "The request said that no order may be created, and the site has no order or order line under the test cart's id")
                : new("Test cart", "Saved", "reject", string.Empty, $"The site saved {left} row(s) for the test cart. PowerTools did not save it; a subscriber on this site did"));
        return notes;

        string Amounts(double? without, double? with) => string.Join(" / ", new[]
        {
            without is double a ? $"{Money(a)} {answer.Currency} excl. VAT" : null,
            with is double b ? $"{Money(b)} {answer.Currency} incl." : null
        }.Where(t => t is not null));
    }

    private static string Money(double value) => value.ToString("#,0.00##", CultureInfo.InvariantCulture);
    private static string Number(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
