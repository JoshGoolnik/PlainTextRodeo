using System.Text;
using Rodeo.PlainText.Core.Comparison;

namespace Rodeo.PlainText.ViewModels;

/// <summary>
/// Describes the differences between two documents in plain English: what's only in one, what's only in the other, and which values are different.
/// </summary>
internal static class ComparisonReport
{
    // For each section. Nobody is going to read thousands, and they'd take a long time to show
    private const int MaxListed = 500;

    public static string Write(DataComparison comparison, string firstName, string secondName, IEnumerable<string> notes)
    {
        var differences = comparison.Differences.ToLookup(difference => difference.Kind);
        var report = new StringBuilder();
        report.AppendLine(comparison.Differences.Count switch
        {
            0 => $"{firstName} and {secondName} contain the same data.",
            1 => $"There is 1 difference between {firstName} and {secondName}.",
            var count => $"There are {count:N0} differences between {firstName} and {secondName}."
        });

        AppendSection(report, $"Only in {firstName}", differences[DifferenceKind.OnlyInFirst], difference => $"  {Place(difference)}: {difference.First}");
        AppendSection(report, $"Only in {secondName}", differences[DifferenceKind.OnlyInSecond], difference => $"  {Place(difference)}: {difference.Second}");
        // One above the other, so long values are easy to compare, and lined up
        var width = Math.Max(firstName.Length, secondName.Length) + 1;
        AppendSection(report, "Different values", differences[DifferenceKind.Changed], difference =>
            $"  {Place(difference)}{Environment.NewLine}"
            + $"      {(firstName + ":").PadRight(width)} {difference.First}{Environment.NewLine}"
            + $"      {(secondName + ":").PadRight(width)} {difference.Second}");
        AppendSection(report, "Same items in a different order", differences[DifferenceKind.Reordered], difference => $"  {Place(difference)}");

        var allNotes = notes.ToList();
        AddSkippedNote(comparison.SkippedInFirst, firstName);
        AddSkippedNote(comparison.SkippedInSecond, secondName);
        if (comparison.TypesIgnored)
        {
            allNotes.Add("At least one of these formats doesn't say what type a value is, so 5 and \"5\" count as the same. So do null and an empty value.");
        }
        AppendSection(report, "Notes", allNotes, note => $"  {note}");
        return report.ToString().TrimEnd();

        void AddSkippedNote(IReadOnlyList<string> skipped, string name)
        {
            if (skipped.Count > 0)
            {
                allNotes.Add($"{name} has \"{string.Join(" > ", skipped)}\" around its data. That was ignored, so the two would line up.");
            }
        }
    }

    private static string Place(DataDifference difference) => difference.Path.Length == 0 ? "(everything)" : difference.Path;

    private static void AppendSection<T>(StringBuilder report, string title, IEnumerable<T> entries, Func<T, string> write)
    {
        var all = entries.ToList();
        if (all.Count == 0)
        {
            return;
        }

        report.AppendLine().AppendLine(title);
        foreach (var entry in all.Take(MaxListed))
        {
            report.AppendLine(write(entry));
        }
        if (all.Count > MaxListed)
        {
            report.AppendLine($"  ...and {all.Count - MaxListed:N0} more");
        }
    }
}
