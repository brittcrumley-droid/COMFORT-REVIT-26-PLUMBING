namespace Comfort.Plumbing;

// Length calculations only. Nothing in this file uses Revit, so it can be tested on its own.

public enum EndKind { Open, Capped, Appliance }

/// <summary>One stretch of a Revit pipe. A pipe with taps along it has more than one.</summary>
public sealed record Segment(string PipeId, double From, double To, double Size, string System, string FromKey, string ToKey)
{
    public double Length => To - From;
}

/// <summary>Pipe between tees, size changes or ends. It continues through elbows, couplings and valves.</summary>
public sealed class GasRun
{
    public string Label { get; internal set; } = "";
    public double Size { get; init; }
    public List<Segment> Segments { get; } = new();
    public double Length => Segments.Sum(s => s.Length);
}

/// <summary>A place where the piping stops. Key identifies the pipe and which end of it.</summary>
public sealed record GasEnd(string Key, GasRun Run, EndKind Kind);

public sealed record LongestRun(double Length, GasEnd To, HashSet<GasRun> Path);

public sealed class GasSystem
{
    internal GasGraph Graph = null!;
    public string Name { get; init; } = "";
    public string Prefix { get; internal set; } = "";
    public List<GasRun> Runs { get; } = new();
    /// <summary>Runs with no pipe connection to the main part of this system.</summary>
    public List<GasRun> Detached { get; } = new();
    /// <summary>Ends where the meter could be. The first one is the best guess.</summary>
    public List<GasEnd> MeterChoices { get; } = new();
    /// <summary>True when more than one open end is as large as the best guess.</summary>
    public bool MeterUnclear { get; internal set; }
    public double Length => Runs.Sum(r => r.Length);
    public LongestRun? LongestFrom(GasEnd meter) => Graph.Longest(this, meter);
}

public sealed class GasGraph
{
    private const double Tiny = 1e-6;
    private readonly Dictionary<string, string> parent = new();
    private readonly List<Segment> segments = new();
    private readonly HashSet<string> appliances = new();
    private readonly HashSet<string> caps = new();
    private ILookup<string, (Segment S, string Other)> links = null!;
    private Dictionary<Segment, GasRun> runOf = null!;

    public static string StartKey(string pipeId) => pipeId + "|A";
    public static string EndKey(string pipeId) => pipeId + "|B";

    private string Find(string key)
    {
        if (!parent.TryGetValue(key, out var up)) { parent[key] = key; return key; }
        while (up != key) { key = up; up = parent[key]; }
        return key;
    }

    public void Join(string a, string b)
    {
        var x = Find(a);
        var y = Find(b);
        if (x != y) parent[x] = y;
    }

    public void MarkAppliance(string key) => appliances.Add(key);
    public void MarkCap(string key) => caps.Add(key);

    public void AddPipe(string id, string system, double size, double length, IEnumerable<(string Key, double At)>? taps = null)
    {
        var points = new List<(string Key, double At)> { (StartKey(id), 0) };
        points.AddRange((taps ?? Enumerable.Empty<(string, double)>())
            .Select(t => (t.Item1, Math.Clamp(t.Item2, 0, length))).OrderBy(t => t.Item2));
        points.Add((EndKey(id), length));
        for (int i = 1; i < points.Count; i++)
        {
            if (points[i].At - points[i - 1].At < Tiny)
                Join(points[i].Key, points[i - 1].Key);
            else
                segments.Add(new Segment(id, points[i - 1].At, points[i].At, size, system, points[i - 1].Key, points[i].Key));
        }
    }

    public List<GasSystem> Solve()
    {
        links = segments.SelectMany(s => new[]
        {
            (Node: Find(s.FromKey), Link: (s, Find(s.ToKey))),
            (Node: Find(s.ToKey), Link: (s, Find(s.FromKey)))
        }).ToLookup(x => x.Node, x => x.Link);
        var atAppliance = appliances.Select(Find).ToHashSet();
        var atCap = caps.Select(Find).ToHashSet();

        // Two same-size pipes meeting at a point are one run. Anything else ends the run.
        var next = new Dictionary<Segment, List<Segment>>();
        foreach (var s in segments) next[s] = new List<Segment>();
        foreach (var node in links)
        {
            var at = node.Select(l => l.S).ToList();
            if (at.Count != 2 || at[0] == at[1] || atAppliance.Contains(node.Key)) continue;
            if (Math.Abs(at[0].Size - at[1].Size) > Tiny || at[0].System != at[1].System) continue;
            next[at[0]].Add(at[1]);
            next[at[1]].Add(at[0]);
        }
        runOf = new Dictionary<Segment, GasRun>();
        foreach (var first in segments)
        {
            if (runOf.ContainsKey(first)) continue;
            var run = new GasRun { Size = first.Size };
            var queue = new Queue<Segment>();
            queue.Enqueue(first);
            runOf[first] = run;
            while (queue.TryDequeue(out var s))
            {
                run.Segments.Add(s);
                foreach (var n in next[s])
                    if (runOf.TryAdd(n, run)) queue.Enqueue(n);
            }
        }

        var systems = new List<GasSystem>();
        foreach (var group in segments.GroupBy(s => s.System).OrderBy(g => g.Key, NaturalOrder.Instance))
        {
            var system = new GasSystem { Name = group.Key, Graph = this };
            var parts = Parts(group.ToHashSet());
            foreach (var part in parts)
            {
                var ends = part.SelectMany(s => new[] { (Key: s.FromKey, S: s), (Key: s.ToKey, S: s) })
                    .Where(e => links[Find(e.Key)].Count() == 1 && !atAppliance.Contains(Find(e.Key)))
                    .Select(e => new GasEnd(e.Key, runOf[e.S], atCap.Contains(Find(e.Key)) ? EndKind.Capped : EndKind.Open))
                    .OrderBy(e => e.Kind).ThenByDescending(e => e.Run.Size)
                    .ThenByDescending(e => e.Run.Length).ThenBy(e => e.Key, StringComparer.Ordinal).ToList();
                var runs = InOrder(part, ends.FirstOrDefault()?.Key);
                system.Runs.AddRange(runs);
                if (part != parts[0]) { system.Detached.AddRange(runs); continue; }
                system.MeterChoices.AddRange(ends);
                system.MeterUnclear = ends.Count > 1 && ends[1].Kind == ends[0].Kind
                    && Math.Abs(ends[1].Run.Size - ends[0].Run.Size) < Tiny;
            }
            systems.Add(system);
        }

        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var system in systems)
        {
            var basis = string.Concat(system.Name.Where(c => !char.IsWhiteSpace(c)));
            if (basis.Length == 0) basis = "GAS";
            system.Prefix = basis;
            for (int i = 2; !used.Add(system.Prefix); i++) system.Prefix = basis + "." + i;
            for (int i = 0; i < system.Runs.Count; i++) system.Runs[i].Label = $"{system.Prefix}-{i + 1}";
        }
        return systems;
    }

    // Connected groups of pipe, longest first.
    private List<HashSet<Segment>> Parts(HashSet<Segment> all)
    {
        var left = new HashSet<Segment>(all);
        var parts = new List<HashSet<Segment>>();
        foreach (var seed in all)
        {
            if (!left.Remove(seed)) continue;
            var part = new HashSet<Segment> { seed };
            var queue = new Queue<Segment>(part);
            while (queue.TryDequeue(out var s))
                foreach (var key in new[] { s.FromKey, s.ToKey })
                    foreach (var link in links[Find(key)])
                        if (left.Remove(link.S)) { part.Add(link.S); queue.Enqueue(link.S); }
            parts.Add(part);
        }
        return parts.OrderByDescending(p => p.Sum(s => s.Length))
            .ThenBy(p => p.Min(s => s.PipeId), StringComparer.Ordinal).ToList();
    }

    // Numbers runs outward from the likely meter end.
    private List<GasRun> InOrder(HashSet<Segment> part, string? start)
    {
        var from = Walk(part, Find(start ?? part.First().FromKey)).Distance;
        double Near(GasRun r) => r.Segments.Min(s => Math.Min(from[Find(s.FromKey)], from[Find(s.ToKey)]));
        return part.Select(s => runOf[s]).Distinct().OrderBy(Near).ThenByDescending(r => r.Size)
            .ThenByDescending(r => r.Length).ThenBy(r => r.Segments.Min(s => s.PipeId), StringComparer.Ordinal).ToList();
    }

    private (Dictionary<string, double> Distance, Dictionary<string, (Segment S, string From)> Via) Walk(HashSet<Segment> part, string start)
    {
        var distance = new Dictionary<string, double> { [start] = 0 };
        var via = new Dictionary<string, (Segment, string)>();
        var queue = new PriorityQueue<string, double>();
        queue.Enqueue(start, 0);
        while (queue.TryDequeue(out var node, out var d))
        {
            if (d > distance[node]) continue;
            foreach (var (s, other) in links[node])
            {
                if (!part.Contains(s)) continue;
                var total = d + s.Length;
                if (distance.TryGetValue(other, out var best) && best <= total) continue;
                distance[other] = total;
                via[other] = (s, node);
                queue.Enqueue(other, total);
            }
        }
        return (distance, via);
    }

    internal LongestRun? Longest(GasSystem system, GasEnd meter)
    {
        var start = Find(meter.Key);
        var (distance, via) = Walk(system.Runs.SelectMany(r => r.Segments).ToHashSet(), start);
        var atAppliance = appliances.Select(Find).ToHashSet();
        var atCap = caps.Select(Find).ToHashSet();
        var far = distance.Where(d => d.Key != start && (atAppliance.Contains(d.Key) || links[d.Key].Count() == 1))
            .OrderByDescending(d => d.Value).ThenBy(d => d.Key, StringComparer.Ordinal).Select(d => d.Key).FirstOrDefault();
        if (far is null) return null;
        var path = new HashSet<GasRun>();
        for (var node = far; via.TryGetValue(node, out var step); node = step.From) path.Add(runOf[step.S]);
        var kind = atAppliance.Contains(far) ? EndKind.Appliance : atCap.Contains(far) ? EndKind.Capped : EndKind.Open;
        return new LongestRun(distance[far], new GasEnd(far, runOf[via[far].S], kind), path);
    }
}

/// <summary>Sorts G 2 before G 10.</summary>
public sealed class NaturalOrder : IComparer<string>
{
    public static readonly NaturalOrder Instance = new();
    private static string Pad(string? s) =>
        System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\d+", m => m.Value.PadLeft(12, '0'));
    public int Compare(string? a, string? b) => string.Compare(Pad(a), Pad(b), StringComparison.OrdinalIgnoreCase);
}
