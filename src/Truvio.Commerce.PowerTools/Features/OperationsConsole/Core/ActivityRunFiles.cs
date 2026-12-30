using System.Globalization;
using System.Text.RegularExpressions;

namespace Truvio.Commerce.PowerTools.Features.OperationsConsole.Core;

/// <summary>
/// The names and the content of the files DW keeps per data-integration activity in its log
/// folder, as text rules that need no file system.
/// <para>
/// A run log is named <c>{safeName}{yyyyMMdd-HHmmssFFFFFFF}.log</c>, with <c>_{taskId}</c> after
/// the stamp when a scheduled task started the run (<c>Job.GetJobNewLogFile</c>,
/// <c>Task.LogFileName</c>). The marker <c>{safeName}_lastrun.log</c> holds the start time as
/// <c>yyyy-MM-dd'T'HH:mm:ss</c> in local time (<c>Job.SetLastRun</c>). Both were read from the
/// platform assemblies of 10.8.4 and 10.30.6.
/// </para>
/// </summary>
internal static class ActivityRunFiles
{
    private const string LogExtension = ".log";

    private const string LastRunFormat = "yyyy-MM-dd'T'HH':'mm':'ss";

    /// <summary>The stamp, then at most a task id: digits, dashes, underscores and dots.</summary>
    private static readonly Regex RunStamp = new("^[0-9]{8}-[0-9]{6}[0-9._-]*$", RegexOptions.CultureInvariant);

    /// <summary>
    /// Whether a file in the log folder is a run log of the activity with this safe name. The part
    /// between the name and <c>.log</c> has to be the stamp DW appends (or nothing), so a log of
    /// "Import products full" is not taken for one of "Import products".
    /// </summary>
    public static bool IsRunLog(string fileName, string safeName)
    {
        if (fileName.Length < safeName.Length + LogExtension.Length
            || !fileName.StartsWith(safeName, StringComparison.OrdinalIgnoreCase)
            || !fileName.EndsWith(LogExtension, StringComparison.OrdinalIgnoreCase))
            return false;

        var stamp = fileName[safeName.Length..^LogExtension.Length];
        return stamp.Length == 0 || RunStamp.IsMatch(stamp);
    }

    /// <summary>
    /// The start time in a <c>_lastrun.log</c> marker, or null when the text is not a date. The
    /// format DW writes is read first and without a culture, so the result does not depend on the
    /// language of whoever opens the screen. Any other text is tried without a culture next, and
    /// with the culture of the thread only when that fails.
    /// </summary>
    public static DateTime? ParseLastRun(string? text)
    {
        var value = (text ?? string.Empty).Trim();
        if (value.Length == 0)
            return null;

        if (DateTime.TryParseExact(value, LastRunFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var written))
            return written;
        if (DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out var invariant))
            return invariant;
        return DateTime.TryParse(value, CultureInfo.CurrentCulture, DateTimeStyles.None, out var local) ? local : null;
    }
}
