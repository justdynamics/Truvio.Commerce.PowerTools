using Truvio.Commerce.PowerTools.Features.OperationsConsole.Core.Rules;
using Truvio.Commerce.PowerTools.Features.QueryTester.Core;
using Truvio.Commerce.PowerTools.Shared.Strings;
using Xunit;

namespace Truvio.Commerce.PowerTools.Tests.Shared.Strings;

public class StringCutTests
{
    // U+1F600, one character in two UTF-16 units.
    private const string Emoji = "\uD83D\uDE00";

    [Theory]
    [InlineData("abcdef", 3, "abc")]
    [InlineData("abc", 3, "abc")]
    [InlineData("ab", 3, "ab")]
    [InlineData("", 3, "")]
    [InlineData("abc", 0, "")]
    public void Plain_text_is_cut_at_the_count(string value, int max, string expected) =>
        Assert.Equal(expected, StringCut.Head(value, max));

    [Fact]
    public void A_cut_inside_an_emoji_steps_back_before_it() =>
        Assert.Equal("ab", StringCut.Head("ab" + Emoji + "cd", 3));

    [Fact]
    public void A_cut_right_after_an_emoji_keeps_it() =>
        Assert.Equal("ab" + Emoji, StringCut.Head("ab" + Emoji + "cd", 4));

    [Fact]
    public void A_shortened_exception_text_does_not_end_in_half_an_emoji() =>
        Assert.Equal("ab …", FailingTaskRule.Truncate("ab" + Emoji + "cd", 3));

    [Fact]
    public void A_shortened_query_value_does_not_end_in_half_an_emoji() =>
        Assert.Equal("ab...", QueryDiagnosis.Shorten("ab" + Emoji + "cd", 3));
}
