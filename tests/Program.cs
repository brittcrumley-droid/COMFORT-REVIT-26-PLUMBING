using Comfort.Plumbing;

int failed = 0;
void Check(string name, object? got, object? want)
{
    bool ok = Equals(got?.ToString(), want?.ToString());
    if (!ok) failed++;
    Console.WriteLine($"{(ok ? "pass" : "FAIL")}  {name}: {got}{(ok ? "" : $"  (expected {want})")}");
}
string A(string p) => GasGraph.StartKey(p);
string B(string p) => GasGraph.EndKey(p);
string Dia(double ft) => (ft * 12).ToString("0.##") + "\"";
const double In = 1.0 / 12;

Check("screenshot pipe length", GasTable.Feet(21 + (9 + 179 / 256.0) / 12), "21'-10\"");
Check("rounding carries to feet", GasTable.Feet(10 + 11.7 / 12), "11'-0\"");

// Meter --2" 20'-- elbow --2" 10'-- tee --1" 15'-- range, tee --1 1/4" 30'-- reducer --1" 5'-- open end
var g = new GasGraph();
g.AddPipe("m1", "G 1", 2 * In, 20);
g.AddPipe("m2", "G 1", 2 * In, 10);
g.AddPipe("r", "G 1", 1 * In, 15);
g.AddPipe("b1", "G 1", 1.25 * In, 30);
g.AddPipe("b2", "G 1", 1 * In, 5);
g.Join(B("m1"), "elbow#1"); g.Join("elbow#1", "elbow#2"); g.Join("elbow#2", A("m2"));
g.Join("tee#1", "tee#2"); g.Join("tee#1", "tee#3");
g.Join(B("m2"), "tee#1"); g.Join(A("r"), "tee#2"); g.Join(A("b1"), "tee#3");
g.Join(B("r"), "range#1"); g.MarkAppliance("range#1");
g.Join(B("b1"), "red#1"); g.Join("red#1", "red#2"); g.Join("red#2", A("b2"));
var s = g.Solve().Single();
Check("runs, elbow does not split, reducer does", string.Join(", ", s.Runs.Select(r => $"{r.Label} {Dia(r.Size)} {r.Length}")),
    "G1-1 2\" 30, G1-2 1.25\" 30, G1-3 1\" 15, G1-4 1\" 5");
Check("meter guess is the 2\" open end", s.MeterChoices[0].Key, A("m1"));
Check("meter guess is clear", s.MeterUnclear, false);
Check("appliance is not offered as the meter", s.MeterChoices.Any(e => e.Key == B("r")), false);
var far = s.LongestFrom(s.MeterChoices[0])!;
Check("longest run", $"{far.Length} to {far.To.Run.Label}", "65 to G1-4");
Check("longest path", string.Join(" ", far.Path.Select(r => r.Label).Order()), "G1-1 G1-2 G1-4");
var other = s.LongestFrom(s.MeterChoices.Single(e => e.Key == B("b2")))!;
Check("longest from a different meter end", $"{other.Length} to {other.To.Run.Label}", "65 to G1-1");
var rows = GasTable.Build(new[] { s }, new Dictionary<GasSystem, GasEnd> { [s] = s.MeterChoices[0] }, 10, Dia, "12/29/2026");
Check("total row", rows.Single(r => r.Name == "TOTAL, ALL SIZES"), new TableRow(RowKind.Total, "TOTAL, ALL SIZES", "", "80'-0\"", "88'-0\""));
Check("1\" total", rows.Single(r => r.Name == "TOTAL" && r.Size == "1\"").Length, "20'-0\"");
foreach (var r in rows) Console.WriteLine($"      {r.Name,-30}{r.Size,-8}{r.Length,10}{r.Allowed,10}");

// Branch tapped into the side of a main splits the main at the tap.
g = new GasGraph();
g.AddPipe("main", "G 2", 2 * In, 40, new[] { ("main#7", 25.0) });
g.AddPipe("br", "G 2", 1 * In, 8);
g.Join("main#7", "tap#1"); g.Join("tap#1", "tap#2"); g.Join("tap#2", A("br"));
s = g.Solve().Single();
Check("tap splits the main", string.Join(",", s.Runs.Select(r => r.Length).Order()), "8,15,25");
Check("total is unchanged by the tap", s.Length, 48);
Check("two 2\" ends make the meter unclear", s.MeterUnclear, true);

// Tee straight into an elbow, a capped stub, and a stray pipe in the same system
g = new GasGraph();
g.AddPipe("a", "G 1", 1 * In, 10); g.AddPipe("b", "G 1", 1 * In, 10); g.AddPipe("c", "G 1", 1 * In, 1);
g.AddPipe("stray", "G 1", 3 * In, 4);
g.Join("t#1", "t#2"); g.Join("t#1", "t#3"); g.Join("e#1", "e#2");
g.Join(B("a"), "t#1"); g.Join("t#2", "e#1"); g.Join("e#2", A("b")); g.Join("t#3", A("c"));
g.Join(B("c"), "cap#1"); g.MarkCap("cap#1");
s = g.Solve().Single();
Check("fittings joined to fittings", s.Runs.Count, 4);
Check("stray pipe is counted and flagged", $"{s.Length} {s.Detached.Single().Length}", "25 4");
Check("stray pipe is not the meter", s.MeterChoices.Any(e => e.Run == s.Detached[0]), false);
Check("capped end is the last meter choice", s.MeterChoices[^1].Kind, EndKind.Capped);

// Looped main, systems in number order, names that collapse to the same label
g = new GasGraph();
g.AddPipe("l1", "G 10", In, 10); g.AddPipe("l2", "G 10", In, 10);
g.Join(A("l1"), A("l2")); g.Join(B("l1"), B("l2"));
g.AddPipe("x", "G 2", In, 3); g.AddPipe("y", "G2", In, 3); g.AddPipe("z", "", In, 3);
var all = g.Solve();
Check("loop has no meter end", all.Single(q => q.Name == "G 10").MeterChoices.Count, 0);
Check("system order", string.Join(",", all.Select(q => q.Name)), ",G 2,G 10,G2");
Check("labels never repeat", all.SelectMany(q => q.Runs).Select(r => r.Label).Distinct().Count(), all.Sum(q => q.Runs.Count));
rows = GasTable.Build(all, new Dictionary<GasSystem, GasEnd>(), 0, Dia, "x");
Check("all-systems total", rows.Last(r => r.Name == "TOTAL, ALL SIZES").Length, "29'-0\"");

// Long chart wraps, keeping every row
var many = Enumerable.Range(0, 150).Select(i => new TableRow(i % 58 == 0 ? RowKind.Section : RowKind.Run, i.ToString())).ToList();
var cols = GasTable.Columns(many);
Check("wrapped chart keeps all rows", cols.Sum(c => c.Count), 150);
Check("no column is too tall", cols.All(c => c.Count <= GasTable.RowsPerColumn), true);
Check("heading moves to the next column", cols[1][0].Kind, RowKind.Section);

Console.WriteLine(failed == 0 ? "\nAll checks passed." : $"\n{failed} checks failed.");
return failed == 0 ? 0 : 1;
