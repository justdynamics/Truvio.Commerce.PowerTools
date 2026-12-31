using System.Globalization;
using System.Text.Json;
using System.Xml;
using Truvio.Commerce.PowerTools.Shared.Strings;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>Reads the XML Live Integration exchanges with the ERP. Throws <see cref="FormatException"/> when a price cannot be read.</summary>
public static class ErpMessages
{
    private const int MaxMessage = 600;

    /// <summary>
    /// The last gate before a cart leaves for the ERP. Live Integration and its subscribers can
    /// change the request, so the finished text is checked, not the setting that produced it.
    /// </summary>
    public static void RequireCalculationOnly(string requestXml)
    {
        var values = Load(requestXml).SelectNodes("//item[@table='EcomOrders']/column[@columnName='CreateOrder']")!;
        if (values.Count != 1 || !string.Equals(values[0]!.InnerText.Trim(), "False", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Not sent: the request does not say that no order may be created.");
    }

    public static ErpPrice ReadCart(XmlDocument response, string productNumber, string numberCulture)
    {
        var culture = Culture(numberCulture);
        var lines = response.SelectNodes("//item[@table='EcomOrderLines']")!.Cast<XmlNode>().ToList();
        var products = lines.Where(l => LineType(l) is "" or "0" or "2"
            && string.Equals(Column(l, "OrderLineProductNumber"), productNumber, StringComparison.OrdinalIgnoreCase)).ToList();
        if (products.Count != 1)
            throw new FormatException(products.Count == 0
                ? $"The ERP answered without a line for product {productNumber}.{Said(response)}"
                : $"The ERP answered with {products.Count} lines for product {productNumber}; one was asked.");
        var discounts = lines.Where(l => LineType(l) is "1" or "3").ToList();
        return RequireAmount(new ErpPrice
        {
            UnitWithoutVat = Number(products[0], "OrderLineUnitPriceWithoutVat", culture),
            UnitWithVat = Number(products[0], "OrderLineUnitPriceWithVat", culture),
            LineWithoutVat = Number(products[0], "OrderLinePriceWithoutVat", culture),
            LineWithVat = Number(products[0], "OrderLinePriceWithVat", culture),
            Quantity = Number(products[0], "OrderLineQuantity", culture),
            // Live Integration turns positive discount amounts negative; so does this.
            DiscountWithoutVat = discounts.Sum(d => -Math.Abs(Number(d, "OrderLinePriceWithoutVat", culture) ?? 0)),
            DiscountWithVat = discounts.Sum(d => -Math.Abs(Number(d, "OrderLinePriceWithVat", culture) ?? 0))
        }, productNumber);
    }

    public static ErpPrice ReadProduct(XmlDocument response, string productIdentifier, double quantity, string numberCulture)
    {
        var culture = Culture(numberCulture);
        var product = response.SelectNodes("//item[@table='EcomProducts']")!.Cast<XmlNode>()
            .FirstOrDefault(p => string.Equals(Column(p, "ProductIdentifier"), productIdentifier, StringComparison.OrdinalIgnoreCase))
            ?? throw new FormatException($"The ERP answered without a price for product {productIdentifier}.{Said(response)}");
        var price = new ErpPrice
        {
            UnitWithoutVat = Number(product, "ProductPrice", culture),
            UnitWithVat = Number(product, "ProductPriceWithVat", culture)
        };
        if (price.UnitWithoutVat is null)
        {
            // Without a single price the answer is a list of quantity breaks; take the highest one reached.
            var best = response.SelectNodes("//item[@table='EcomPrices']")!.Cast<XmlNode>()
                .Where(p => string.Equals(Column(p, "PriceProductId"), Column(product, "ProductId"), StringComparison.OrdinalIgnoreCase)
                    && string.Equals(Column(p, "PriceProductVariantId"), Column(product, "ProductVariantId"), StringComparison.OrdinalIgnoreCase))
                .Select(p => (From: Number(p, "PriceQuantity", culture) ?? 1, Node: p))
                .Where(p => quantity >= p.From).OrderByDescending(p => p.From).FirstOrDefault().Node;
            if (best is not null)
                price = new ErpPrice { UnitWithoutVat = Number(best, "PriceAmount", culture), UnitWithVat = Number(best, "PriceAmountWithVat", culture) };
        }
        return RequireAmount(price, productIdentifier);
    }

    /// <summary>The ERP's own words out of an exception chain, a SOAP fault or a JSON error.</summary>
    public static string ReadFailure(Exception error)
    {
        var messages = new List<string>();
        for (var e = error; e is not null; e = e.InnerException)
        {
            // Live Integration wraps connection failures in an exception that only says this.
            if (e is System.Reflection.TargetInvocationException || e.Message is "Thrown exception" or "")
                continue;
            var text = Readable(e.Message);
            if (!messages.Any(m => m.Contains(text, StringComparison.OrdinalIgnoreCase)))
                messages.Add(text);
        }
        return Shorten(messages.Count == 0 ? error.GetType().Name : string.Join(" | ", messages));
    }

    internal static string Readable(string message)
    {
        var xml = message.IndexOf('<');
        if (xml >= 0)
        {
            try
            {
                var fault = Load(message[xml..]).SelectSingleNode("//*[local-name()='faultstring' or local-name()='Text' or local-name()='message' or local-name()='Message']");
                if (fault is not null) return (message[..xml] + fault.InnerText).Trim();
            }
            catch (XmlException) { }
        }
        var json = message.IndexOf('{');
        if (json >= 0)
        {
            try
            {
                using var document = JsonDocument.Parse(message[json..]);
                var root = document.RootElement;
                if (root.TryGetProperty("error", out var inner) && inner.ValueKind == JsonValueKind.Object) root = inner;
                if (root.TryGetProperty("message", out var said) && said.ValueKind == JsonValueKind.String)
                    return (message[..json] + said.GetString()).Trim();
            }
            catch (JsonException) { }
        }
        return message.Trim();
    }

    private static ErpPrice RequireAmount(ErpPrice price, string product) =>
        (price.UnitWithoutVat ?? price.UnitWithVat ?? price.LineWithoutVat ?? price.LineWithVat) is not null ? price
            : throw new FormatException($"The ERP answered for product {product}, but without an amount.");

    private static string LineType(XmlNode line) =>
        Column(line, "OrderLineType") is { Length: > 0 } type ? type : Column(line, "OrderLineTypeId");

    private static string Column(XmlNode item, string name) =>
        item.SelectSingleNode($"column[@columnName='{name}']")?.InnerText.Trim() ?? string.Empty;

    private static double? Number(XmlNode item, string name, CultureInfo culture)
    {
        var text = Column(item, name);
        if (text.Length == 0) return null;
        // The same parse Live Integration uses, so the figure is the one the cart would get.
        return double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, culture, out var value) ? value
            : throw new FormatException($"The ERP sent '{text}' as {name}, which is not a number in the configured number format.");
    }

    private static CultureInfo Culture(string name)
    {
        try { return string.IsNullOrWhiteSpace(name) ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(name); }
        catch (CultureNotFoundException) { return CultureInfo.InvariantCulture; }
    }

    private static string Said(XmlDocument response) =>
        response.DocumentElement?.InnerText.Trim() is { Length: > 0 } text ? $" It said: {Shorten(text)}" : string.Empty;

    private static string Shorten(string text) => text.Length <= MaxMessage ? text : StringCut.Head(text, MaxMessage) + "…";

    private static XmlDocument Load(string xml)
    {
        var document = new XmlDocument { XmlResolver = null };
        document.LoadXml(xml);
        return document;
    }
}
