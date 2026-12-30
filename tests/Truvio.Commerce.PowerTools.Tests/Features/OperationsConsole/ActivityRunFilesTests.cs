using System.Globalization;
using Truvio.Commerce.PowerTools.Features.OperationsConsole.Core;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Features.OperationsConsole;

public class ActivityRunFilesTests
{
    [Theory]
    [InlineData("Import products20261229-020000.log", "Import products")]
    [InlineData("Import products full20261230-020000.log", "Import products full")]
    [InlineData("Import products20261229-0200001234567.log", "Import products")]
    [InlineData("Import products20261229-0200001234567_42.log", "Import products")]
    [InlineData("import products20261229-020000.LOG", "Import products")]
    [InlineData("Import products.log", "Import products")]
    public void A_log_named_after_the_activity_and_a_stamp_is_its_run_log(string fileName, string safeName) =>
        Assert.True(ActivityRunFiles.IsRunLog(fileName, safeName));

    [Theory]
    [InlineData("Import products full20261230-020000.log", "Import products")]
    [InlineData("Import products 220261230-020000.log", "Import products")]
    [InlineData("Import220261230-0200001234567.log", "Import")]
    [InlineData("Import-220261230-0200001234567.log", "Import")]
    [InlineData("Import products_lastrun.log", "Import products")]
    [InlineData("Import products_lastrunresult.log", "Import products")]
    [InlineData("Import products20261229-020000.txt", "Import products")]
    [InlineData("Other20261229-020000.log", "Import products")]
    public void A_log_of_another_activity_or_a_marker_is_not(string fileName, string safeName) =>
        Assert.False(ActivityRunFiles.IsRunLog(fileName, safeName));

    [Fact]
    public void Two_activities_whose_names_start_the_same_each_keep_their_own_log()
    {
        string[] folder =
        [
            "Import products full20261230-020000.log",
            "Import products20261229-020000.log"
        ];

        Assert.Equal(
            ["Import products20261229-020000.log"],
            folder.Where(f => ActivityRunFiles.IsRunLog(f, "Import products")));
        Assert.Equal(
            ["Import products full20261230-020000.log"],
            folder.Where(f => ActivityRunFiles.IsRunLog(f, "Import products full")));
    }

    [Theory]
    [InlineData("da-DK")]
    [InlineData("nl-NL")]
    [InlineData("en-US")]
    public void The_marker_DW_writes_reads_the_same_in_every_language(string culture)
    {
        var parsed = Under(culture, () => ActivityRunFiles.ParseLastRun("2026-12-01T08:00:00\r\n"));

        Assert.Equal(new DateTime(2026, 12, 1, 8, 0, 0), parsed);
    }

    [Fact]
    public void A_text_that_two_languages_read_differently_gets_one_reading()
    {
        const string text = "12/01/2026 08:00:00";

        var american = Under("en-US", () => ActivityRunFiles.ParseLastRun(text));
        var danish = Under("da-DK", () => ActivityRunFiles.ParseLastRun(text));

        Assert.NotNull(american);
        Assert.Equal(american, danish);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("not a date")]
    public void A_marker_without_a_date_gives_nothing(string? text) =>
        Assert.Null(ActivityRunFiles.ParseLastRun(text));

    private static DateTime? Under(string culture, Func<DateTime?> read)
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        try
        {
            return read();
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }
}
