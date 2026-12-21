using System.Net;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Xml;
using Dynamicweb.Ecommerce.Orders;
using Dynamicweb.Ecommerce.Prices;
using Dynamicweb.Security.UserManagement;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Dw;

/// <summary>
/// Reaches the Live Integration add-in by reflection. It is a separate package that most sites
/// do not have; a compiled reference would stop PowerTools from loading there. Anything missing
/// or renamed in another version throws, and nothing is sent.
/// </summary>
internal sealed class DwLiveIntegration
{
    private const string Root = "Dynamicweb.Ecommerce.DynamicwebLiveIntegration";
    private const string ThrowKey = "DynamicwebLiveIntegrationAddInThrowExceptions";
    private const BindingFlags Any = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance;

    public const string PriceProviderType = Root + ".Products.ProductPriceProvider";

    private readonly Assembly _assembly;
    private readonly object _settings;
    private readonly object _logger;

    private DwLiveIntegration(Assembly assembly, object settings)
    {
        _assembly = assembly;
        _settings = settings;
        _logger = Create("Logging.Logger", settings);
    }

    /// <summary>Null when the add-in is not installed. The newest assembly wins when an update left an old one loaded.</summary>
    public static Assembly? FindAssembly() => AppDomain.CurrentDomain.GetAssemblies()
        .Where(a => a.GetName().Name == Root).MaxBy(a => a.GetName().Version);

    /// <summary>The enabled Live Integration instance for a shop; null when there is none.</summary>
    public static DwLiveIntegration? ForShop(string shopId)
    {
        var assembly = FindAssembly() ?? throw new InvalidOperationException("Live Integration is not installed.");
        var settings = Invoke(Type(assembly, "Configuration.SettingsManager"), null, "GetSettingsByShop", shopId);
        return settings is null ? null : new DwLiveIntegration(assembly, settings);
    }

    /// <summary>Reads settings only; contacts nothing. Null when they could not be read.</summary>
    public static LiveIntegrationSpec? ReadSettings(string shopId, User? user)
    {
        try
        {
            return ForShop(shopId) is { } integration ? integration.ToSpec(user) : new LiveIntegrationSpec();
        }
        catch
        {
            return null;
        }
    }

    public LiveIntegrationSpec ToSpec(User? user) => new()
    {
        Enabled = Setting<bool>("IsLiveIntegrationEnabled"),
        Instance = Setting<string>("InstanceName") ?? string.Empty,
        LivePrices = Setting<bool>("EnableLivePrices"),
        LivePricesForAnonymous = Setting<bool>("LiveProductInfoForAnonymousUsers"),
        LivePricesOffForCustomer = user is not null
            && (bool)Invoke(Type(_assembly, "Extensions.UserExtensions"), null, "IsLiveIntegrationPricesDisabled", user)!,
        CartCommunication = Setting<string>("CartCommunicationType") ?? string.Empty,
        CartForAnonymous = Setting<bool>("EnableCartCommunicationForAnonymousUsers"),
        Connections = Connections(),
        NumberCulture = Setting<string>("NumberFormatCulture") ?? string.Empty
    };

    /// <summary>The connection that this question goes over. Contacts nothing.</summary>
    public string ConnectionFor(Order? order)
    {
        var connector = Invoke(Type(_assembly, "Connectors.Connector"), null, "GetConnector", _settings, _logger, SubmitType(order), order)!;
        return Describe(Invoke(connector.GetType(), connector, "GetEndpoint")!);
    }

    /// <summary>Asks for one product price: the request the shop itself sends when live prices are on.</summary>
    public (XmlDocument? Response, string ProductIdentifier) AskProductPrice(PriceContext context, PriceProductSelection selection)
    {
        var settings = Create("XmlGenerators.ProductInfoXmlGeneratorSettings");
        Set(settings, "AddProductFieldsToRequest", Setting<bool>("AddProductFieldsToRequest"));
        Set(settings, "GetUnitPrices", Setting<bool>("UseUnitPrices"));
        Set(settings, "LiveIntegrationSubmitType", SubmitType(null));
        Set(settings, "ReferenceName", "ProductInfoLive");
        Set(settings, "Context", Create("LiveContext", context));
        var generator = Create("XmlGenerators.ProductInfoXmlGenerator");
        var request = (string)Invoke(generator.GetType(), generator, "GenerateProductInfoXml",
            _settings, new List<PriceProductSelection> { selection }, settings, _logger)!;

        var document = new XmlDocument { XmlResolver = null };
        document.LoadXml(request);
        var identifier = document.SelectSingleNode("//ProductIdentifier")?.InnerText
            ?? throw new InvalidOperationException("Not sent: the product price request names no product.");
        // retry = false: one click is one question.
        return (Send("GetProductsInfo", _settings, request, _logger, HttpStatusCode.OK, false), identifier);
    }

    /// <summary>
    /// Asks for the calculation of an unsaved cart. Not through OrderHandler.UpdateOrder: outside
    /// the storefront that method asks the ERP to create the order, and it saves the answer.
    /// </summary>
    public XmlDocument? CalculateCart(Order order, User? user)
    {
        var settings = Create("XmlGenerators.OrderXmlGeneratorSettings");
        Set(settings, "AddOrderLineFieldsToRequest", Setting<bool>("AddOrderLineFieldsToRequest"));
        Set(settings, "AddOrderFieldsToRequest", Setting<bool>("AddOrderFieldsToRequest"));
        Set(settings, "CreateOrder", false);
        // The request text says what the shop's cart says; only the connection is chosen as backend.
        Set(settings, "LiveIntegrationSubmitType", Enum.Parse(Type(_assembly, "SubmitType"), "LiveOrderOrCart"));
        Set(settings, "ReferenceName", "OrdersPut");
        Set(settings, "ErpControlsDiscount", Invoke(Type(_assembly, "Extensions.UserExtensions"), null, "IsUserErpDiscountAllowed", user, _settings)!);
        Set(settings, "ErpControlsShipping", Setting<bool>("ErpControlsShipping"));
        Set(settings, "ErpShippingItemKey", Setting<string>("ErpShippingItemKey"));
        Set(settings, "ErpShippingItemType", Setting<string>("ErpShippingItemType"));
        Set(settings, "CalculateOrderUsingProductNumber", Setting<bool>("CalculateOrderUsingProductNumber"));
        var generator = Create("XmlGenerators.OrderXmlGenerator");
        var request = (string)Invoke(generator.GetType(), generator, "GenerateOrderXml", _settings, order, settings, _logger)!;
        ErpMessages.RequireCalculationOnly(request);
        return Send("CalculateOrder", _settings, request, order, false, null, _logger, SubmitType(order));
    }

    // Live Integration swallows a failed product request unless this request-scoped switch is on.
    private XmlDocument? Send(string method, params object?[] arguments)
    {
        var items = Dynamicweb.Context.Current?.Items
            ?? throw new InvalidOperationException("Not sent: there is no request context to receive the ERP's error message in.");
        var before = items[ThrowKey];
        items[ThrowKey] = true;
        try
        {
            return (XmlDocument?)Invoke(Type(_assembly, "Connectors.Connector"), null, method, arguments);
        }
        finally
        {
            if (before is null) items.Remove(ThrowKey); else items[ThrowKey] = before;
        }
    }

    // Backend picks the connection by the cart's customer instead of the signed-in administrator.
    private object SubmitType(Order? order) =>
        Enum.Parse(Type(_assembly, "SubmitType"), order is null ? "Live" : "Backend");

    private IReadOnlyList<string> Connections()
    {
        var endpoints = Setting<string>("Endpoint");
        if (string.IsNullOrWhiteSpace(endpoints))
            return (Setting<string>("WebServiceURI") ?? string.Empty)
                .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(u => Address(u.Split(';')[0])).Distinct().ToList();

        var service = new Dynamicweb.DataIntegration.EndpointManagement.EndpointService();
        return endpoints.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(e => e.Split(';')[0])
            .Select(id => int.TryParse(id, out var number) && service.GetEndpointById(number) is { } endpoint
                ? endpoint.Name ?? $"endpoint {id}" : $"endpoint {id} (does not exist)")
            .Distinct().ToList();
    }

    private static string Describe(object endpointInfo)
    {
        var endpoint = Property(endpointInfo, "Endpoint");
        var address = Address((string?)Invoke(endpointInfo.GetType(), endpointInfo, "GetUrl"));
        return endpoint is null ? address : $"{Property(endpoint, "Name")} ({address})";
    }

    /// <summary>An address without sign-in details or query string.</summary>
    internal static string Address(string? url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) ? $"{uri.Scheme}://{uri.Authority}{uri.AbsolutePath}" : url ?? string.Empty;

    private T? Setting<T>(string name) => (T?)Property(_settings, name);

    private object Create(string typeName, params object?[] arguments) => Create(Type(_assembly, typeName), arguments);

    private static object Create(Type type, params object?[] arguments) =>
        Run(() => Activator.CreateInstance(type, Any, null, arguments, null))!;

    private static Type Type(Assembly assembly, string name) =>
        assembly.GetType($"{Root}.{name}") ?? throw Unsupported(assembly, name);

    private static object? Property(object target, string name) =>
        (target.GetType().GetProperty(name, Any) ?? throw Unsupported(target.GetType().Assembly, name)).GetValue(target);

    private static void Set(object target, string name, object? value) =>
        (target.GetType().GetProperty(name, Any) ?? throw Unsupported(target.GetType().Assembly, name)).SetValue(target, value);

    private static object? Invoke(Type type, object? target, string name, params object?[] arguments)
    {
        var method = type.GetMethods(Any | BindingFlags.FlattenHierarchy).FirstOrDefault(m => m.Name == name && Accepts(m.GetParameters(), arguments))
            ?? throw Unsupported(type.Assembly, name);
        return Run(() => method.Invoke(target, arguments));
    }

    private static bool Accepts(ParameterInfo[] parameters, object?[] arguments) =>
        parameters.Length == arguments.Length && parameters.Zip(arguments).All(p =>
        {
            var type = p.First.ParameterType.IsByRef ? p.First.ParameterType.GetElementType()! : p.First.ParameterType;
            return p.Second is null ? !type.IsValueType : type.IsInstanceOfType(p.Second);
        });

    private static object? Run(Func<object?> call)
    {
        try
        {
            return call();
        }
        catch (TargetInvocationException e) when (e.InnerException is not null)
        {
            ExceptionDispatchInfo.Throw(e.InnerException);
            throw;
        }
    }

    private static NotSupportedException Unsupported(Assembly assembly, string member) =>
        new($"This version of Live Integration ({assembly.GetName().Version}) has no {member} that PowerTools can use. Nothing was sent.");
}
