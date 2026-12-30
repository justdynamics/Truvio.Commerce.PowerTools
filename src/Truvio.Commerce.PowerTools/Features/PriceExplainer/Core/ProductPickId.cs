namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>
/// The id the product picker hands over: product, variant and language in one text,
/// <c>product~variant~language</c>. A part that holds the separator itself is escaped
/// (<c>%</c> as <c>%25</c>, <c>~</c> as <c>%7E</c>), so a product id such as <c>AB~12</c> comes
/// back whole. A part without either character is written as it is.
/// </summary>
internal static class ProductPickId
{
    public const char Separator = '~';

    public static string Join(string? productId, string? variantId, string? languageId) =>
        string.Join(Separator, Escape(productId), Escape(variantId), Escape(languageId));

    /// <summary>The three parts of a joined id; a part the text does not carry is empty.</summary>
    public static (string ProductId, string VariantId, string LanguageId) Split(string? id)
    {
        var parts = (id ?? string.Empty).Split(Separator);
        return (
            Unescape(parts[0]),
            parts.Length > 1 ? Unescape(parts[1]) : string.Empty,
            parts.Length > 2 ? Unescape(parts[2]) : string.Empty);
    }

    // The percent sign first, so the only "%7E" in the result stands for a tilde.
    private static string Escape(string? part) =>
        (part ?? string.Empty).Replace("%", "%25").Replace("~", "%7E");

    private static string Unescape(string part) =>
        part.Replace("%7E", "~").Replace("%25", "%");
}
