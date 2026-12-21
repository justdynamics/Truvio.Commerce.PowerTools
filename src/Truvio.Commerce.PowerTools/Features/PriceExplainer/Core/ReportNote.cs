namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>One ready-made line of the report.</summary>
public sealed record ReportNote(string Item, string Verdict, string Kind, string Value, string Why);
