using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.PriceExplainer;

public class PriceSourceConflictTests
{
    private static readonly PriceLookupContext Customer = new() { UserId = 1, UserGroupIds = new HashSet<int> { 10, 20 }, Quantity = 1 };

    private static string? Describe(params PriceRowSpec[] rows) =>
        PriceSourceConflict.Describe(PriceRowEvaluator.Evaluate(rows, Customer, PriceSelectionRule.PriorityThenLowestNet), "EUR",
            id => id == "10" ? "Wholesale" : null);

    private static PriceRowSpec Own(double amount, int priority = 0) => new() { Id = "own", UserId = "1", Amount = amount, Priority = priority };
    private static PriceRowSpec Group(string group, double amount, int priority = 0) => new() { Id = "g" + group, UserGroupId = group, Amount = amount, Priority = priority };

    [Fact]
    public void Two_groups_on_the_same_priority_are_reported_with_each_amount_and_no_verdict()
    {
        var text = Describe(Group("10", 90, 5), Group("20", 80, 5))!;
        Assert.Contains("same priority (5)", text);
        Assert.Contains("User group Wholesale (10): 90.00 EUR (row g10)", text);
        Assert.Contains("User group 20: 80.00 EUR (row g20, wins)", text);
        Assert.Contains("cannot tell which of these should apply", text);
    }

    [Fact]
    public void An_own_price_next_to_a_group_price_is_reported_even_when_the_own_price_wins()
    {
        Assert.Contains("own, wins", Describe(Own(70), Group("10", 90)));
        Assert.Contains("none has a priority above 0", Describe(Own(70, -1), Group("10", 90)));
    }

    [Fact]
    public void A_price_ranked_by_priority_is_not_reported() => Assert.Null(Describe(Own(95, 1), Group("10", 90)));

    [Fact]
    public void One_agreement_next_to_the_list_price_is_not_reported() =>
        Assert.Null(Describe(Group("10", 90), new PriceRowSpec { Id = "list", Amount = 100 }));

    [Fact]
    public void Quantity_breaks_of_one_group_are_not_a_conflict() =>
        Assert.Null(Describe(Group("10", 90), Group("10", 80) with { Id = "break" }));

    [Fact]
    public void Equal_amounts_are_not_reported() => Assert.Null(Describe(Group("10", 90), Group("20", 90)));

    [Fact]
    public void A_cheaper_list_price_that_beats_two_agreements_is_listed() =>
        Assert.Contains("List price: 50.00 EUR (row list, wins)",
            Describe(Group("10", 90), Group("20", 80), new PriceRowSpec { Id = "list", Amount = 50 }));

    [Fact]
    public void Nothing_is_said_without_a_known_winner() => Assert.Null(PriceSourceConflict.Describe(
        PriceRowEvaluator.Evaluate([Group("10", 90), Group("20", 80)], Customer, PriceSelectionRule.Unknown), "EUR"));
}
