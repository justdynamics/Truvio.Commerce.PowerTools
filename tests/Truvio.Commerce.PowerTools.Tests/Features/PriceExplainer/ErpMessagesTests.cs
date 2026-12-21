using System.Reflection;
using System.Xml;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.PriceExplainer;

public class ErpMessagesTests
{
    private static XmlDocument Tables(params (string Table, string Columns)[] items)
    {
        var document = new XmlDocument();
        document.LoadXml("<tables>" + string.Concat(items.Select(i => $"<table tableName='{i.Table}'><item table='{i.Table}'>"
            + string.Concat(i.Columns.Split('|').Select(c => c.Split('=')).Select(c => $"<column columnName='{c[0]}'>{c[1]}</column>"))
            + "</item></table>")) + "</tables>");
        return document;
    }

    private const string Line = "OrderLineProductNumber=P1|OrderLineType=0|OrderLineQuantity=5|OrderLineUnitPriceWithoutVat=10.5|OrderLineUnitPriceWithVat=12.6|OrderLinePriceWithoutVat=52.5|OrderLinePriceWithVat=63";

    [Fact]
    public void A_request_that_may_create_an_order_is_never_sent()
    {
        ErpMessages.RequireCalculationOnly(Tables(("EcomOrders", "CreateOrder=False")).OuterXml);
        foreach (var bad in new[]
        {
            Tables(("EcomOrders", "CreateOrder=True")),
            Tables(("EcomOrders", "CreateOrder=")),
            Tables(("EcomOrders", "OrderId=X")),
            Tables(("EcomOrders", "CreateOrder=False|CreateOrder=True")),
            Tables(("EcomOrders", "CreateOrder=False"), ("EcomOrders", "CreateOrder=False"))
        })
            Assert.Throws<InvalidOperationException>(() => ErpMessages.RequireCalculationOnly(bad.OuterXml));
    }

    [Fact]
    public void A_cart_answer_gives_the_price_after_the_erps_own_discount()
    {
        var plain = ErpMessages.ReadCart(Tables(("EcomOrderLines", Line)), "p1", "");
        Assert.Equal(10.5, plain.NetUnitWithoutVat);
        Assert.Equal(63, plain.LineWithVat);

        var discounted = ErpMessages.ReadCart(Tables(("EcomOrderLines", Line),
            ("EcomOrderLines", "OrderLineType=3|OrderLinePriceWithoutVat=2.5|OrderLinePriceWithVat=3")), "P1", "");
        Assert.Equal(10, discounted.NetUnitWithoutVat);
        Assert.Equal(12, discounted.NetUnitWithVat);
    }

    [Fact]
    public void A_cart_answer_that_cannot_be_read_is_a_failure()
    {
        Assert.Contains("without a line for product P2", Assert.Throws<FormatException>(() => ErpMessages.ReadCart(Tables(("EcomOrderLines", Line)), "P2", "")).Message);
        Assert.Contains("2 lines", Assert.Throws<FormatException>(() => ErpMessages.ReadCart(Tables(("EcomOrderLines", Line), ("EcomOrderLines", Line)), "P1", "")).Message);
        Assert.Contains("without an amount", Assert.Throws<FormatException>(() => ErpMessages.ReadCart(Tables(("EcomOrderLines", "OrderLineProductNumber=P1")), "P1", "")).Message);
        Assert.Contains("not a number", Assert.Throws<FormatException>(() => ErpMessages.ReadCart(Tables(("EcomOrderLines", Line.Replace("10.5", "ten"))), "P1", "")).Message);

        var said = new XmlDocument();
        said.LoadXml("<error>Customer is blocked</error>");
        Assert.Contains("Customer is blocked", Assert.Throws<FormatException>(() => ErpMessages.ReadCart(said, "P1", "")).Message);
    }

    [Fact]
    public void Numbers_follow_the_configured_culture() =>
        Assert.Equal(1234.5, ErpMessages.ReadCart(Tables(("EcomOrderLines", "OrderLineProductNumber=P1|OrderLineUnitPriceWithoutVat=1234,5")), "P1", "nl-NL").UnitWithoutVat);

    [Theory]
    [InlineData(1, 20)]
    [InlineData(10, 15)]
    [InlineData(99, 15)]
    public void A_product_answer_with_breaks_uses_the_highest_break_reached(double quantity, double expected)
    {
        var answer = Tables(("EcomProducts", "ProductIdentifier=ID1|ProductId=A|ProductVariantId="),
            ("EcomPrices", "PriceProductId=A|PriceProductVariantId=|PriceQuantity=0|PriceAmount=20"),
            ("EcomPrices", "PriceProductId=A|PriceProductVariantId=|PriceQuantity=10|PriceAmount=15"),
            ("EcomPrices", "PriceProductId=B|PriceProductVariantId=|PriceQuantity=5|PriceAmount=1"));
        Assert.Equal(expected, ErpMessages.ReadProduct(answer, "ID1", quantity, "").UnitWithoutVat);
    }

    [Fact]
    public void A_product_answer_for_another_product_is_a_failure()
    {
        var answer = Tables(("EcomProducts", "ProductIdentifier=ID1|ProductPrice=9"));
        Assert.Equal(9, ErpMessages.ReadProduct(answer, "ID1", 1, "").UnitWithoutVat);
        Assert.Throws<FormatException>(() => ErpMessages.ReadProduct(answer, "ID2", 1, ""));
    }

    [Fact]
    public void A_failure_shows_the_erps_own_words_once()
    {
        const string fault = "<s:Envelope xmlns:s='http://schemas.xmlsoap.org/soap/envelope/'><s:Body><s:Fault><faultstring>The customer is blocked.</faultstring></s:Fault></s:Body></s:Envelope>";
        var soap = new TargetInvocationException(new Exception("Thrown exception",
            new HttpRequestException("Internal Server Error Response: The customer is blocked.",
                new HttpRequestException("Internal Server Error", new InvalidOperationException(fault)))));
        Assert.Equal("Internal Server Error Response: The customer is blocked.", ErpMessages.ReadFailure(soap));
        Assert.Equal("Bad Request Response: No such item.",
            ErpMessages.ReadFailure(new Exception("Bad Request Response: {\"error\":{\"code\":\"X\",\"message\":\"No such item.\"}}")));
        Assert.Equal("Response is not valid XML: <html", ErpMessages.ReadFailure(new Exception("Response is not valid XML: <html")));
    }
}
