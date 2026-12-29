using System.Globalization;

namespace Comfort.Plumbing;

public enum RowKind { Section, Header, Run, Total, Longest, Note }

/// <summary>One chart line. Section and Note rows use only the first column.</summary>
public sealed record TableRow(RowKind Kind, string Name, string Size = "", string Length = "", string Allowed = "");

public static class GasTable
{
    public const int RowsPerColumn = 60;

    /// <summary>Feet and inches to the nearest inch, such as 21'-10".</summary>
    public static string Feet(double feet)
    {
        long inches = (long)Math.Round(feet * 12, MidpointRounding.AwayFromZero);
        return $"{inches / 12}'-{inches % 12}\"";
    }

    public static string Percent(double value) => value.ToString("0.##", CultureInfo.InvariantCulture) + "%";

    public static List<TableRow> Build(IReadOnlyList<GasSystem> systems, IReadOnlyDictionary<GasSystem, GasEnd> meters,
        double percent, Func<double, string> size, string date)
    {
        double factor = 1 + percent / 100;
        TableRow Line(RowKind kind, string name, string dia, double length) =>
            new(kind, name, dia, Feet(length), Feet(length * factor));
        void SizeTotals(List<TableRow> to, IEnumerable<GasRun> runs)
        {
            foreach (var g in runs.GroupBy(r => Math.Round(r.Size, 6)).OrderByDescending(g => g.Key))
                to.Add(Line(RowKind.Total, "TOTAL", size(g.Key), g.Sum(r => r.Length)));
        }

        var rows = new List<TableRow>();
        foreach (var system in systems)
        {
            var longest = meters.TryGetValue(system, out var meter) ? system.LongestFrom(meter) : null;
            rows.Add(new(RowKind.Section, "GAS LENGTHS - SYSTEM " + (system.Name.Length > 0 ? system.Name : "(NO NAME)")));
            rows.Add(new(RowKind.Header, "RUN", "SIZE", "LENGTH", "+" + Percent(percent)));
            foreach (var run in system.Runs)
                rows.Add(Line(RowKind.Run, run.Label + (longest?.Path.Contains(run) == true ? " *" : ""), size(run.Size), run.Length));
            SizeTotals(rows, system.Runs);
            rows.Add(Line(RowKind.Total, "TOTAL, ALL SIZES", "", system.Length));
            if (longest is not null)
                rows.Add(Line(RowKind.Longest, "* LONGEST, METER TO " + longest.To.Run.Label, "", longest.Length));
            if (system.Detached.Count > 0)
                rows.Add(new(RowKind.Note, $"NOT CONNECTED TO THE REST: {system.Detached[0].Label}"
                    + (system.Detached.Count > 1 ? $" THRU {system.Detached[^1].Label}" : "")));
        }
        if (systems.Count > 1)
        {
            rows.Add(new(RowKind.Section, "GAS LENGTHS - ALL SYSTEMS"));
            rows.Add(new(RowKind.Header, "", "SIZE", "LENGTH", "+" + Percent(percent)));
            SizeTotals(rows, systems.SelectMany(s => s.Runs));
            rows.Add(Line(RowKind.Total, "TOTAL, ALL SIZES", "", systems.Sum(s => s.Length)));
        }
        rows.Add(new(RowKind.Note, $"PIPE LENGTH ONLY. +{Percent(percent)} IS THE FITTING ALLOWANCE."));
        rows.Add(new(RowKind.Note, "UPDATED " + date));
        return rows;
    }

    /// <summary>Splits a tall chart into side-by-side columns without stranding a heading at the bottom.</summary>
    public static List<List<TableRow>> Columns(List<TableRow> rows, int most = RowsPerColumn)
    {
        var columns = new List<List<TableRow>> { new() };
        for (int i = 0; i < rows.Count; i++)
        {
            int count = columns[^1].Count;
            if (count >= most || count >= most - 3 && rows[i].Kind == RowKind.Section) columns.Add(new());
            columns[^1].Add(rows[i]);
        }
        return columns;
    }
}
