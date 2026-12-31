using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.PriceExplainer;

public class ProductPickIdTests
{
    [Theory]
    [InlineData("PROD1", "VO1", "LANG1", "PROD1~VO1~LANG1")]
    [InlineData("PROD1", "", "LANG1", "PROD1~~LANG1")]
    [InlineData("PROD1", null, null, "PROD1~~")]
    public void Plain_values_are_joined_as_before(string productId, string? variantId, string? languageId, string expected) =>
        Assert.Equal(expected, ProductPickId.Join(productId, variantId, languageId));

    [Theory]
    [InlineData("PROD1", "VO1", "LANG1")]
    [InlineData("PROD1", "", "LANG1")]
    [InlineData("AB~12", "", "LANG1")]
    [InlineData("AB~12", "VO~1", "LANG1")]
    [InlineData("~", "~~", "")]
    [InlineData("50%", "", "LANG1")]
    [InlineData("A%7EB", "%25", "LANG1")]
    public void Every_part_comes_back_as_it_went_in(string productId, string variantId, string languageId)
    {
        var picked = ProductPickId.Split(ProductPickId.Join(productId, variantId, languageId));

        Assert.Equal((productId, variantId, languageId), picked);
    }

    [Fact]
    public void A_product_id_with_a_tilde_is_not_cut_in_two()
    {
        var id = ProductPickId.Join("AB~12", "", "LANG1");

        Assert.Equal("AB%7E12~~LANG1", id);
        Assert.Equal(("AB~12", "", "LANG1"), ProductPickId.Split(id));
    }

    [Theory]
    [InlineData("PROD1", "PROD1", "", "")]
    [InlineData("PROD1~VO1", "PROD1", "VO1", "")]
    [InlineData("", "", "", "")]
    [InlineData(null, "", "", "")]
    public void A_text_with_fewer_parts_leaves_the_rest_empty(string? id, string productId, string variantId, string languageId) =>
        Assert.Equal((productId, variantId, languageId), ProductPickId.Split(id));
}
