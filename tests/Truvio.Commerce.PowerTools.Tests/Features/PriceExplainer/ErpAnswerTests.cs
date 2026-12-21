using Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Dw;
using Truvio.Commerce.PowerTools.Features.PriceExplainer.Queries;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.PriceExplainer;

public class ErpAnswerTests
{
    private static readonly ErpAnswer Answered = new()
    {
        Question = "q", Route = ErpAskRoute.TestCart, Connection = "Main company", AskedAt = DateTime.UtcNow, Currency = "EUR",
        Price = new ErpPrice { UnitWithoutVat = 10, LineWithoutVat = 50, Quantity = 5 }, RowsLeftBehind = 0
    };

    [Fact]
    public void An_answer_names_the_connection_and_the_missing_order()
    {
        var notes = ErpAnswerNotes.For(Answered, 5);
        Assert.Contains("10.00 EUR excl. VAT", notes[0].Value);
        Assert.Contains(notes, n => n.Item == "Asked" && n.Why.Contains("Over Main company"));
        Assert.Contains(notes, n => n.Verdict == "Nothing saved");
        Assert.DoesNotContain(notes, n => n.Item == "Quantity");
        Assert.Contains(ErpAnswerNotes.For(Answered, 6), n => n.Item == "Quantity" && n.Kind == "warn");
    }

    [Fact]
    public void A_failure_is_shown_as_a_failure_without_an_amount()
    {
        var notes = ErpAnswerNotes.For(Answered with { Price = null, Failure = "The customer is blocked." }, 5);
        Assert.Equal(("Failed", "reject", "The customer is blocked."), (notes[0].Verdict, notes[0].Kind, notes[0].Why));
        Assert.DoesNotContain(notes, n => n.Value.Contains("EUR"));
        Assert.Contains(notes, n => n.Item == "Asked" && n.Why.Contains("Main company"));
    }

    [Fact]
    public void Rows_left_behind_are_reported() =>
        Assert.Contains(ErpAnswerNotes.For(Answered with { RowsLeftBehind = 2 }, 5), n => n.Kind == "reject" && n.Why.Contains("2 row(s)"));

    [Fact]
    public void An_answer_is_only_shown_for_its_own_question_and_not_forever()
    {
        ErpAskStore.Set("fresh", Answered);
        Assert.NotNull(ErpAskStore.Get("fresh", "q"));
        Assert.Null(ErpAskStore.Get("fresh", "another"));
        Assert.Null(ErpAskStore.Get("unknown", "q"));
        ErpAskStore.Set("old", Answered with { AskedAt = DateTime.UtcNow.AddHours(-1) });
        Assert.Null(ErpAskStore.Get("old", "q"));
    }

    [Fact]
    public void Every_dimension_is_part_of_the_question()
    {
        var request = new ExplainRequest { UserId = 1, ProductId = "P", Quantity = 1 };
        var others = new[]
        {
            request with { UserId = null }, request with { ProductId = "Q" }, request with { VariantId = "V" }, request with { LanguageId = "L" },
            request with { CurrencyCode = "EUR" }, request with { CountryCode = "NL" }, request with { ShopId = "S" }, request with { Quantity = 2 },
            request with { Time = new DateTime(2026, 1, 1) }
        };
        Assert.Equal(others.Length + 1, others.Append(request).Select(DwErpAsk.Key).Distinct().Count());
    }

    [Fact]
    public void The_report_shows_notes_always_and_the_answer_only_after_a_click()
    {
        var report = new ExplainReport { Notes = [new("Cart price", "Set by the ERP", "warn", "", "why")] };
        Assert.Contains(PriceExplainQuery.ToRows(report), r => r.Item == "Cart price" && r.Section == "Result");
        Assert.DoesNotContain(PriceExplainQuery.ToRows(report), r => r.Section == "Business Central");
        Assert.Contains(PriceExplainQuery.ToRows(report, 100, ErpAnswerNotes.For(Answered, 5)), r => r.Section == "Business Central" && r.IsHeader);
    }

    [Fact]
    public void The_button_is_not_offered_without_live_integration()
    {
        Assert.Null(DwLiveIntegration.FindAssembly());
        Assert.False(DwErpAsk.CanAsk(new ExplainRequest { ProductId = "P" }));
        Assert.Null(DwLiveIntegration.ReadSettings("SHOP1", null));
    }

    [Fact]
    public void An_address_is_shown_without_sign_in_details_or_query() =>
        Assert.Equal("https://erp.example/ws/a", DwLiveIntegration.Address("https://me:secret@erp.example/ws/a?key=1"));
}
