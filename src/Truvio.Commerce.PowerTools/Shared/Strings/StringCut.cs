namespace Truvio.Commerce.PowerTools.Shared.Strings;

/// <summary>Cuts a text for display without leaving half a character behind.</summary>
internal static class StringCut
{
    /// <summary>
    /// The first <paramref name="max"/> UTF-16 units of <paramref name="value"/>, or one fewer
    /// when the cut would fall inside a surrogate pair (an emoji, for example). The caller adds
    /// its own ellipsis.
    /// </summary>
    public static string Head(string value, int max)
    {
        if (max <= 0)
            return string.Empty;
        if (value.Length <= max)
            return value;
        return char.IsHighSurrogate(value[max - 1]) ? value[..(max - 1)] : value[..max];
    }
}
