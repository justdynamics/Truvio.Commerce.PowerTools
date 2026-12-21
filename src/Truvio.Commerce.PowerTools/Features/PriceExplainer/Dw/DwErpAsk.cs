using System.Globalization;
using Dynamicweb.Data;
using Dynamicweb.Ecommerce;
using Dynamicweb.Ecommerce.International;
using Dynamicweb.Ecommerce.Orders;
using Dynamicweb.Ecommerce.Prices;
using Dynamicweb.Ecommerce.Products;
using Dynamicweb.Security.UserManagement;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Dw;

/// <summary>Asks the ERP for the price of one explanation. Runs on a click only, and creates nothing.</summary>
public static class DwErpAsk
{
    /// <summary>Identifies the question, so an answer is only shown with the context it was asked for.</summary>
    public static string Key(ExplainRequest request) => string.Join('|', request.UserId?.ToString(CultureInfo.InvariantCulture) ?? "anonymous",
        request.ProductId, request.VariantId, request.LanguageId, request.CurrencyCode, request.CountryCode, request.ShopId,
        request.Quantity.ToString("R", CultureInfo.InvariantCulture), request.Time?.ToString("O"));

    /// <summary>Whether the button makes sense for this context. Reads settings only.</summary>
    public static bool CanAsk(ExplainRequest request)
    {
        try
        {
            if (DwLiveIntegration.FindAssembly() is null) return false;
            var user = request.UserId is int id ? UserManagementServices.Users.GetUserById(id) : null;
            var shopId = Services.Products.GetProductById(request.ProductId, request.VariantId, LanguageOf(request)) is { } product
                ? DwCommerceExplainer.ResolveShop(request.ShopId, product)?.Id : request.ShopId;
            return LiveIntegrationRules.RouteFor(DwLiveIntegration.ReadSettings(shopId ?? string.Empty, user), user is null).Route != ErpAskRoute.None;
        }
        catch
        {
            return false;
        }
    }

    public static ErpAnswer Ask(ExplainRequest request)
    {
        var answer = Ask(request, out var cart);
        // Subscribers on the site can react to the request, so this is measured, not assumed.
        return cart is null ? answer : answer with { RowsLeftBehind = CountRows(cart.Id) };
    }

    private static ErpAnswer Ask(ExplainRequest request, out Order? cart)
    {
        var answer = new ErpAnswer { Question = Key(request), AskedAt = DateTime.UtcNow };
        cart = null;
        try
        {
            var languageId = LanguageOf(request);
            var product = Services.Products.GetProductById(request.ProductId, request.VariantId, languageId)
                ?? throw new InvalidOperationException($"Product '{request.ProductId}' was not found.");
            var user = request.UserId is int id ? UserManagementServices.Users.GetUserById(id)
                ?? throw new InvalidOperationException($"User {id} no longer exists.") : null;
            var currency = DwCommerceExplainer.ResolveCurrency(request.CurrencyCode, user) ?? throw new InvalidOperationException("No currency is configured.");
            var country = DwCommerceExplainer.ResolveCountry(request.CountryCode, user, languageId) ?? throw new InvalidOperationException("No country is configured.");
            var shop = DwCommerceExplainer.ResolveShop(request.ShopId, product);
            var time = request.Time ?? DateTime.Now;
            var quantity = request.Quantity <= 0 ? 1 : request.Quantity;

            var integration = DwLiveIntegration.ForShop(shop?.Id ?? string.Empty)
                ?? throw new InvalidOperationException("Live Integration is not enabled for this shop.");
            var spec = integration.ToSpec(user);
            var (route, reason) = LiveIntegrationRules.RouteFor(spec, user is null);
            answer = answer with { Route = route, Currency = currency.Code };
            if (route == ErpAskRoute.None)
                return answer with { Failure = $"Not asked. {reason}." };
            if (string.IsNullOrEmpty(product.Number))
                return answer with { Failure = "Not asked. The product has no product number, so the ERP cannot know it." };

            System.Xml.XmlDocument? response;
            var identifier = string.Empty;
            if (route == ErpAskRoute.ProductPrice)
            {
                answer = answer with
                {
                    Connection = integration.ConnectionFor(null),
                    Remark = spec.Connections.Count > 1 ? "This add-in picks a connection per visitor. For a price request from the administration it uses the first one, which may not be the one this customer gets on the site" : string.Empty
                };
                (response, identifier) = integration.AskProductPrice(new PriceContext(currency, country, shop, user, false, time),
                    new PriceProductSelection(product, product.DefaultUnitId, 0, quantity, 0));
            }
            else
            {
                cart = TestCart(product, user, currency, country, shop?.Id, languageId, time, quantity);
                answer = answer with { Connection = integration.ConnectionFor(cart) };
                response = integration.CalculateCart(cart, user);
            }

            if (response is null)
                return answer with { Failure = "No answer, and no reason given. Live Integration has marked this connection as not available, is pausing after too many requests, or refuses it on the licence. Its own log has the details." };
            return answer with
            {
                Price = route == ErpAskRoute.ProductPrice
                    ? ErpMessages.ReadProduct(response, identifier, quantity, spec.NumberCulture)
                    : ErpMessages.ReadCart(response, product.Number, spec.NumberCulture)
            };
        }
        catch (Exception e)
        {
            return answer with { Failure = ErpMessages.ReadFailure(e) };
        }
    }

    /// <summary>A cart that exists in memory only. Its id is new, so nothing on the site can be mistaken for it.</summary>
    private static Order TestCart(Product product, User? user, Currency currency, Country country, string? shopId, string languageId, DateTime time, double quantity)
    {
        var order = new Order(currency, country, Services.Languages.GetLanguage(languageId))
        {
            Id = $"PT-{Guid.NewGuid():N}"[..20],
            ShopId = shopId,
            Date = time,
            IsCart = true,
            // Reading a price below must not start Dynamicweb's own cart calculation.
            IsPriceCalculatedByProvider = true
        };
        if (user is not null)
        {
            Services.Orders.SetUserDetailsOnOrder(order, user, doSave: false);
            order.CustomerAccessUserId = user.ID;
            order.CustomerAccessUserUserName = user.UserName;
        }
        var line = new OrderLine(order) { Id = $"{order.Id}-1", Quantity = quantity };
        Services.OrderLines.SetProductInformation(line, product);
        line.UnitId = product.DefaultUnitId;
        order.OrderLines.Add(line);
        return order;
    }

    private static int CountRows(string orderId) => Dynamicweb.Core.Converter.ToInt32(Database.ExecuteScalar(CommandBuilder.Create(
        "SELECT (SELECT COUNT(*) FROM EcomOrders WHERE OrderId = {0}) + (SELECT COUNT(*) FROM EcomOrderLines WHERE OrderLineOrderId = {0})", orderId)));

    private static string LanguageOf(ExplainRequest request) =>
        string.IsNullOrEmpty(request.LanguageId) ? Services.Languages.GetDefaultLanguageId() : request.LanguageId;
}
