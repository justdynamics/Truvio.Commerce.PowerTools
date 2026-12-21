using System.Collections.Concurrent;

namespace Truvio.Commerce.PowerTools.Features.PriceExplainer.Core;

/// <summary>
/// Hands the answer of one click to the screen that opens next. The screen only reads it, so
/// reloading or sharing the URL never asks the ERP again; an old answer simply disappears.
/// </summary>
internal static class ErpAskStore
{
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(30);
    private static readonly ConcurrentDictionary<string, ErpAnswer> Answers = new(StringComparer.Ordinal);

    public static void Set(string token, ErpAnswer answer)
    {
        foreach (var old in Answers.Where(a => DateTime.UtcNow - a.Value.AskedAt > Lifetime).Select(a => a.Key))
            Answers.TryRemove(old, out _);
        Answers[token] = answer;
    }

    /// <summary>The answer, or null when it is gone or belongs to another question.</summary>
    public static ErpAnswer? Get(string token, string question) =>
        !string.IsNullOrEmpty(token) && Answers.TryGetValue(token, out var answer)
        && answer.Question == question && DateTime.UtcNow - answer.AskedAt <= Lifetime ? answer : null;
}
