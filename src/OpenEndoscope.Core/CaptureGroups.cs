using System.Globalization;

namespace OpenEndoscope.Core;

public sealed record CaptureGroup(string Title, IReadOnlyList<CaptureFile> Files);

public static class CaptureGroups
{
    /// <summary>Groups captures by the day they were taken, newest day and newest file first.</summary>
    public static IReadOnlyList<CaptureGroup> ByDay(IEnumerable<CaptureFile> files, DateTime now) => files
        .GroupBy(f => f.Modified.Date)
        .OrderByDescending(g => g.Key)
        .Select(g => new CaptureGroup(Title(g.Key, now.Date), g.OrderByDescending(f => f.Modified).ToList()))
        .ToList();

    private static string Title(DateTime day, DateTime today) =>
        day == today ? "Today"
        : day == today.AddDays(-1) ? "Yesterday"
        : day.ToString("d MMMM yyyy", CultureInfo.InvariantCulture);
}
