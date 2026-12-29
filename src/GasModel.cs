using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Plumbing;

namespace Comfort.Plumbing;

/// <summary>Reads the gas piping out of the Revit model.</summary>
internal sealed class GasModel
{
    public const string SystemTypeName = "P-NAT GAS";

    public List<GasSystem> Systems { get; private set; } = new();
    /// <summary>Piping system types in use, for the message shown when no gas pipe is found.</summary>
    public List<string> OtherTypes { get; private set; } = new();
    private readonly Dictionary<string, MEPCurve> pipes = new();
    private Document document = null!;

    public MEPCurve Pipe(string id) => pipes[id];

    public static GasModel Read(Document doc)
    {
        var graph = new GasGraph();
        var others = new SortedSet<string>();
        var model = new GasModel { document = doc };
        var curves = new FilteredElementCollector(doc).OfClass(typeof(Pipe)).Cast<MEPCurve>()
            .Concat(new FilteredElementCollector(doc).OfClass(typeof(FlexPipe)).Cast<MEPCurve>());
        foreach (var pipe in curves)
        {
            var type = SystemType(pipe);
            if (!string.Equals(type.Trim(), SystemTypeName, StringComparison.OrdinalIgnoreCase))
            {
                if (type.Length > 0) others.Add(type);
                continue;
            }
            // Skip demolished pipe and pipe in design options that are not the primary one.
            if (pipe.DemolishedPhaseId != ElementId.InvalidElementId || pipe.DesignOption is { IsPrimary: false }) continue;
            if (pipe.Location is not LocationCurve) continue;
            model.pipes[pipe.UniqueId] = pipe;
        }

        var fittings = new Queue<FamilyInstance>();
        var seen = new HashSet<ElementId>();
        foreach (var (id, pipe) in model.pipes)
        {
            var curve = ((LocationCurve)pipe.Location).Curve;
            double length = pipe.get_Parameter(BuiltInParameter.CURVE_ELEM_LENGTH)?.AsDouble() ?? curve.Length;
            var taps = new List<(string, double)>();
            foreach (var c in Connectors(pipe.ConnectorManager))
            {
                if (c.ConnectorType == ConnectorType.End)
                    graph.Join(Key(c), c.Origin.DistanceTo(curve.GetEndPoint(0)) <= c.Origin.DistanceTo(curve.GetEndPoint(1))
                        ? GasGraph.StartKey(id) : GasGraph.EndKey(id));
                else if (curve is Line line)
                    taps.Add((Key(c), (c.Origin - line.GetEndPoint(0)).DotProduct(line.Direction)));
                Follow(c);
            }
            graph.AddPipe(id, pipe.get_Parameter(BuiltInParameter.RBS_SYSTEM_NAME_PARAM)?.AsString()?.Trim() ?? "",
                pipe.get_Parameter(BuiltInParameter.RBS_PIPE_DIAMETER_PARAM)?.AsDouble() ?? pipe.Diameter, length, taps);
        }

        while (fittings.TryDequeue(out var part))
        {
            var connectors = Connectors(part.MEPModel?.ConnectorManager).ToList();
            bool inLine = part.Category?.BuiltInCategory is BuiltInCategory.OST_PipeFitting or BuiltInCategory.OST_PipeAccessory;
            if (!inLine)
            {
                foreach (var c in connectors) graph.MarkAppliance(Key(c));
                continue;
            }
            if (connectors.Count == 1) graph.MarkCap(Key(connectors[0]));
            foreach (var c in connectors)
            {
                graph.Join(Key(connectors[0]), Key(c));
                Follow(c);
            }
        }

        void Follow(Connector c)
        {
            foreach (Connector other in c.AllRefs)
            {
                if (other.Owner is not { } owner || owner.Id == c.Owner.Id || !Physical(other)) continue;
                if (owner is not (MEPCurve or FamilyInstance)) continue;
                if (owner is MEPCurve && !model.pipes.ContainsKey(owner.UniqueId)) continue;
                graph.Join(Key(c), Key(other));
                if (owner is FamilyInstance family && seen.Add(family.Id)) fittings.Enqueue(family);
            }
        }

        model.Systems = graph.Solve();
        model.OtherTypes = others.ToList();
        return model;
    }

    private GasModel() { }

    private static string SystemType(MEPCurve pipe)
    {
        var id = pipe.get_Parameter(BuiltInParameter.RBS_PIPING_SYSTEM_TYPE_PARAM)?.AsElementId();
        return id is null || id == ElementId.InvalidElementId ? "" : pipe.Document.GetElement(id)?.Name ?? "";
    }

    private static bool Physical(Connector c) =>
        c.ConnectorType is ConnectorType.End or ConnectorType.Curve or ConnectorType.Physical;

    private static IEnumerable<Connector> Connectors(ConnectorManager? manager) =>
        manager is null ? Enumerable.Empty<Connector>()
            : manager.Connectors.Cast<Connector>().Where(c => Physical(c) && c.Domain == Domain.DomainPiping).OrderBy(c => c.Id);

    private static string Key(Connector c) => $"{c.Owner.UniqueId}#{c.Id}";

    /// <summary>Pipe size the way this project shows it, such as 1 1/4".</summary>
    public string Size(double feet) => UnitFormatUtils.Format(document.GetUnits(), SpecTypeId.PipeSize, feet, false);

    public (XYZ From, XYZ To) Points(Segment s)
    {
        var curve = ((LocationCurve)pipes[s.PipeId].Location).Curve;
        return curve is Line line
            ? (line.GetEndPoint(0) + line.Direction * s.From, line.GetEndPoint(0) + line.Direction * s.To)
            : (curve.GetEndPoint(0), curve.GetEndPoint(1));
    }

    public XYZ Point(GasEnd end)
    {
        var s = end.Run.Segments.First(x => x.FromKey == end.Key || x.ToKey == end.Key);
        var (from, to) = Points(s);
        return s.FromKey == end.Key ? from : to;
    }
}
