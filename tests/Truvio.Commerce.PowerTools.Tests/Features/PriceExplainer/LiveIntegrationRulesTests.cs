using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.PriceExplainer;

public class LiveIntegrationRulesTests
{
    private static readonly LiveIntegrationSpec Spec = new()
    {
        Enabled = true, LivePrices = false, CartCommunication = "Full", Connections = ["Main company"]
    };

    [Fact]
    public void Live_prices_off_keeps_the_winning_row_knowable()
    {
        Assert.False(LiveIntegrationRules.ProviderCanSetPrice(Spec, false));
        Assert.True(LiveIntegrationRules.ProviderCanSetPrice(Spec with { LivePrices = true }, false));
        Assert.False(LiveIntegrationRules.ProviderCanSetPrice(Spec with { LivePrices = true }, true));
        Assert.True(LiveIntegrationRules.ProviderCanSetPrice(Spec with { LivePrices = true, LivePricesForAnonymous = true }, true));
        Assert.False(LiveIntegrationRules.ProviderCanSetPrice(Spec with { LivePrices = true, LivePricesOffForCustomer = true }, false));
        Assert.False(LiveIntegrationRules.ProviderCanSetPrice(Spec with { LivePrices = true, Enabled = false }, false));
    }

    [Fact]
    public void Unread_settings_never_support_a_claim()
    {
        Assert.True(LiveIntegrationRules.ProviderCanSetPrice(null, false));
        Assert.Equal(ErpAskRoute.None, LiveIntegrationRules.RouteFor(null, false).Route);
        Assert.Contains("could not be read", Assert.Single(LiveIntegrationRules.Notes(null, false)).Why);
    }

    [Theory]
    [InlineData(true, "Full", false, ErpAskRoute.ProductPrice)]
    [InlineData(true, "None", false, ErpAskRoute.ProductPrice)]
    [InlineData(false, "Full", false, ErpAskRoute.TestCart)]
    [InlineData(false, "Cart only", false, ErpAskRoute.TestCart)]
    [InlineData(false, "Only on Order Complete", false, ErpAskRoute.TestCart)]
    [InlineData(false, "None", false, ErpAskRoute.None)]
    [InlineData(false, "", false, ErpAskRoute.None)]
    [InlineData(false, "Full", true, ErpAskRoute.None)]
    [InlineData(true, "Full", true, ErpAskRoute.None)]
    public void The_settings_choose_the_question(bool livePrices, string cart, bool anonymous, ErpAskRoute expected) =>
        Assert.Equal(expected, LiveIntegrationRules.RouteFor(Spec with { LivePrices = livePrices, CartCommunication = cart }, anonymous).Route);

    [Fact]
    public void The_cart_statement_names_the_connection_and_the_moment()
    {
        var full = LiveIntegrationRules.Notes(Spec, false).Single(n => n.Item == "Cart price");
        Assert.Equal("Set by the ERP", full.Verdict);
        Assert.Contains("connection Main company", full.Why);

        var late = LiveIntegrationRules.Notes(Spec with { CartCommunication = "Only on Order Complete" }, false).Single(n => n.Item == "Cart price");
        Assert.Equal("Set at checkout", late.Verdict);

        var several = LiveIntegrationRules.Notes(Spec with { Connections = ["A", "B"] }, false).Single(n => n.Item == "Cart price");
        Assert.Contains("one of 2 connections, chosen per customer or shop: A, B", several.Why);

        foreach (var off in new[] { Spec with { CartCommunication = "None" }, Spec with { CartCommunication = "" } })
            Assert.Equal("Set by the site", LiveIntegrationRules.Notes(off, false).Single(n => n.Item == "Cart price").Verdict);
        Assert.Equal("Set by the site", LiveIntegrationRules.Notes(Spec, true).Single(n => n.Item == "Cart price").Verdict);
    }

    [Fact]
    public void A_shop_without_live_integration_gets_one_line() =>
        Assert.Equal("Off", Assert.Single(LiveIntegrationRules.Notes(new LiveIntegrationSpec(), false)).Verdict);
}
