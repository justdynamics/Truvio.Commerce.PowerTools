using System.Globalization;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>
/// Detects a winner that beat rows of another kind or group only by being cheaper, because
/// nothing in the priorities ranks them. Which one should win is not something the rows say.
/// </summary>
public static class PriceSourceConflict
{
    private const int MaxListed = 8;

    /// <param name="groupName">Resolves a user group id to its name; blank or null keeps the id.</param>
    public static string? Describe(PriceMatrixVerdict matrix, string currency, Func<string, string?>? groupName = null)
    {
        if (matrix.Winner is not { } winner)
            return null;

        var sources = matrix.Rows
            .Where(v => v.Matches && !v.IsOutranked && !v.IsDiscountLine)
            .GroupBy(v => Label(v.Row, groupName), StringComparer.OrdinalIgnoreCase)
            .Select(g => (Label: g.Key, Best: g.FirstOrDefault(v => v.IsWinner) ?? g.MinBy(v => v.NetAmount)!))
            .Where(s => s.Best.IsWinner || !IsGeneral(s.Best.Row))
            .OrderBy(s => s.Best.IsWinner ? 0 : 1).ThenBy(s => s.Best.NetAmount)
            .ToList();
        // A general price next to one agreement is the normal case; two agreements are a conflict.
        // Equal amounts give the same price whichever row wins.
        if (sources.Count(s => !IsGeneral(s.Best.Row)) < 2 || sources.All(s => s.Best.NetAmount == winner.NetAmount))
            return null;

        var ranked = matrix.Rule is PriceSelectionRule.PriorityThenLowestNet or PriceSelectionRule.GroupsPriorityThenLowestNet;
        var priority = !ranked ? "This Dynamicweb version does not rank price rows by priority"
            : sources.Select(s => s.Best.Row.Priority).Distinct().Count() == 1 ? $"Rows of different kinds or groups match on the same priority ({winner.Row.Priority})"
            : "Rows of different kinds or groups match and none has a priority above 0";
        var listed = string.Join("; ", sources.Take(MaxListed).Select(s =>
            $"{s.Label}: {s.Best.NetAmount.ToString("0.00", CultureInfo.InvariantCulture)} {(string.IsNullOrEmpty(s.Best.Row.CurrencyCode) ? currency : s.Best.Row.CurrencyCode)} (row {s.Best.Row.Id}{(s.Best.IsWinner ? ", wins" : "")})"));
        var more = sources.Count > MaxListed ? $"; and {sources.Count - MaxListed} more" : string.Empty;
        return $"{priority}, so the lowest net amount wins for that reason only. {listed}{more}. PowerTools cannot tell which of these should apply"
            + (ranked ? "; if it is not the lowest, give the rows that should win a higher priority" : string.Empty);
    }

    private static bool IsGeneral(PriceRowSpec row) => row.TargetKind == "List price";

    private static string Label(PriceRowSpec row, Func<string, string?>? groupName)
    {
        if (!string.IsNullOrEmpty(row.UserId) || !string.IsNullOrEmpty(row.UserCustomerNumber))
            return row.TargetKind;
        if (!string.IsNullOrEmpty(row.CustomerPriceGroupId))
            return $"{row.TargetKind} {row.CustomerPriceGroupId}";
        if (!string.IsNullOrEmpty(row.CustomerDiscountGroupId))
            return $"{row.TargetKind} {row.CustomerDiscountGroupId}";
        if (!string.IsNullOrEmpty(row.ProductDiscountGroupId))
            return $"{row.TargetKind} {row.ProductDiscountGroupId}";
        if (!string.IsNullOrWhiteSpace(row.UserGroupId))
            return groupName?.Invoke(row.UserGroupId) is { Length: > 0 } name
                ? $"{row.TargetKind} {name} ({row.UserGroupId})" : $"{row.TargetKind} {row.UserGroupId}";
        return string.IsNullOrWhiteSpace(row.CustomerGroupId) ? row.TargetKind : $"{row.TargetKind} with customer number {row.CustomerGroupId}";
    }
}
