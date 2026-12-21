namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>The price in one ERP answer. Null means the ERP did not send that amount.</summary>
public sealed record ErpPrice
{
    public double? UnitWithoutVat { get; init; }
    public double? UnitWithVat { get; init; }
    public double? LineWithoutVat { get; init; }
    public double? LineWithVat { get; init; }
    /// <summary>Total of the discount lines in the answer, zero or negative.</summary>
    public double DiscountWithoutVat { get; init; }
    public double DiscountWithVat { get; init; }
    /// <summary>Quantity the ERP priced; null when it did not say.</summary>
    public double? Quantity { get; init; }

    /// <summary>What one unit costs after the ERP's discount lines.</summary>
    public double? NetUnitWithoutVat => Net(UnitWithoutVat, LineWithoutVat, DiscountWithoutVat);
    public double? NetUnitWithVat => Net(UnitWithVat, LineWithVat, DiscountWithVat);

    private double? Net(double? unit, double? line, double discount) =>
        line is double total && Quantity is > 0 ? (total + discount) / Quantity.Value
        : discount == 0 ? unit
        : unit is double one && Quantity is > 0 ? one + discount / Quantity.Value : null;
}
