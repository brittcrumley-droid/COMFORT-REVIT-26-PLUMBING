using Autodesk.Revit.DB;

namespace Comfort.Plumbing;

/// <summary>Draws the chart and the run labels.</summary>
internal static class SheetWriter
{
    private const string TextTypeName = "COMFORT GAS LENGTHS";

    public static ElementId TextType(Document doc)
    {
        var types = new FilteredElementCollector(doc).OfClass(typeof(TextNoteType)).Cast<TextNoteType>().ToList();
        if (types.FirstOrDefault(t => t.Name == TextTypeName) is { } known) return known.Id;
        var basis = doc.GetElement(doc.GetDefaultElementTypeId(ElementTypeGroup.TextNoteType)) as TextNoteType ?? types.First();
        var type = (TextNoteType)basis.Duplicate(TextTypeName);
        type.get_Parameter(BuiltInParameter.TEXT_SIZE)?.Set(3.0 / 32 / 12);
        type.get_Parameter(BuiltInParameter.TEXT_WIDTH_SCALE)?.Set(1.0);
        type.get_Parameter(BuiltInParameter.TEXT_BOX_VISIBILITY)?.Set(0);
        return type.Id;
    }

    /// <summary>Draws or redraws the chart. Returns the viewport and whether it is new on the sheet.</summary>
    public static (Viewport Viewport, bool IsNew) Table(Document doc, ViewSheet sheet, List<TableRow> rows, ElementId textType)
    {
        var tables = Store.Marked(doc, Store.Table).OfType<ViewDrafting>().ToList();
        var viewport = sheet.GetAllViewports().Select(id => (Viewport)doc.GetElement(id))
            .FirstOrDefault(v => tables.Any(t => t.Id == v.ViewId));
        var view = viewport is not null ? (ViewDrafting)doc.GetElement(viewport.ViewId)
            : tables.FirstOrDefault(t => Store.Read(t).Data == sheet.UniqueId && Viewport.CanAddViewToSheet(doc, sheet.Id, t.Id))
              ?? NewTableView(doc, sheet);
        var corner = viewport is null ? null : TopLeft(viewport);

        var old = Store.Marked(doc, Store.TablePart).Where(e => e.OwnerViewId == view.Id).Select(e => e.Id).ToList();
        if (old.Count > 0) doc.Delete(old);
        Draw(doc, view, rows, textType);
        doc.Regenerate();

        if (viewport is not null)
        {
            // Keep the top left corner where the user put it, even when the chart grows.
            var move = corner! - TopLeft(viewport);
            if (move.GetLength() > 1e-6)
            {
                bool pinned = viewport.Pinned;
                if (pinned) viewport.Pinned = false;
                viewport.SetBoxCenter(viewport.GetBoxCenter() + move);
                if (pinned) viewport.Pinned = true;
            }
            return (viewport, false);
        }

        var outline = sheet.Outline;
        var center = new XYZ((outline.Min.U + outline.Max.U) / 2, (outline.Min.V + outline.Max.V) / 2, 0);
        viewport = Viewport.Create(doc, sheet.Id, view.Id, center);
        var untitled = viewport.GetValidTypes().FirstOrDefault(id =>
            doc.GetElement(id)?.get_Parameter(BuiltInParameter.VIEWPORT_ATTR_SHOW_LABEL)?.AsInteger() == 0);
        if (untitled is not null) viewport.ChangeTypeId(untitled);
        return (viewport, true);
    }

    private static XYZ TopLeft(Viewport viewport)
    {
        var box = viewport.GetBoxOutline();
        return new XYZ(box.MinimumPoint.X, box.MaximumPoint.Y, 0);
    }

    private static ViewDrafting NewTableView(Document doc, ViewSheet sheet)
    {
        var family = new FilteredElementCollector(doc).OfClass(typeof(ViewFamilyType)).Cast<ViewFamilyType>()
            .First(t => t.ViewFamily == ViewFamily.Drafting);
        var view = ViewDrafting.Create(doc, family.Id);
        view.ViewTemplateId = ElementId.InvalidElementId;
        view.Scale = 1;
        var taken = new FilteredElementCollector(doc).OfClass(typeof(View)).Select(v => v.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var basis = "GAS LENGTHS - " + string.Concat(sheet.SheetNumber.Where(c => !"\\:{}[]|;<>?`~".Contains(c)));
        var name = basis;
        for (int i = 2; taken.Contains(name); i++) name = $"{basis} ({i})";
        view.Name = name;
        Store.Mark(view, Store.Table, sheet.UniqueId);
        return view;
    }

    private static void Draw(Document doc, ViewDrafting view, List<TableRow> rows, ElementId textType)
    {
        double text = doc.GetElement(textType).get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() ?? 3.0 / 32 / 12;
        // Column edges and row height as multiples of the text height, so the chart follows the text type.
        double row = text * 2, pad = text * 0.8;
        double sizeAt = text * 27, lengthAt = text * 43, right = text * 55;
        var columns = GasTable.Columns(rows);
        for (int c = 0; c < columns.Count; c++)
        {
            double x = c * (right + text * 4);
            double y = 0;
            Rule(x, y, x + right, y);
            foreach (var r in columns[c])
            {
                bool bold = r.Kind is RowKind.Section or RowKind.Header or RowKind.Total or RowKind.Longest;
                double middle = y - row / 2;
                Write(r.Name, x + pad, middle, HorizontalTextAlignment.Left, bold);
                Write(r.Size, x + sizeAt, middle, HorizontalTextAlignment.Left, bold);
                Write(r.Length, x + lengthAt - pad, middle, HorizontalTextAlignment.Right, bold);
                Write(r.Allowed, x + right - pad, middle, HorizontalTextAlignment.Right, bold);
                y -= row;
                Rule(x, y, x + right, y);
            }
            Rule(x, 0, x, y);
            Rule(x + right, 0, x + right, y);
        }

        void Rule(double x1, double y1, double x2, double y2) =>
            Store.Mark(doc.Create.NewDetailCurve(view, Line.CreateBound(new XYZ(x1, y1, 0), new XYZ(x2, y2, 0))), Store.TablePart);

        void Write(string value, double x, double y, HorizontalTextAlignment align, bool bold)
        {
            if (value.Length == 0) return;
            var note = TextNote.Create(doc, view.Id, new XYZ(x, y, 0), value, new TextNoteOptions(textType)
            {
                HorizontalAlignment = align,
                VerticalAlignment = VerticalTextAlignment.Middle
            });
            if (bold)
            {
                var format = note.GetFormattedText();
                format.SetBoldStatus(true);
                note.SetFormattedText(format);
            }
            Store.Mark(note, Store.TablePart);
        }
    }

    /// <summary>Labels each run once in every plan on the sheet that shows it. Returns the number of plans labeled.</summary>
    public static int Labels(Document doc, ViewSheet sheet, GasModel model, IReadOnlyDictionary<GasSystem, GasEnd> meters,
        ElementId textType, bool draw)
    {
        var plans = sheet.GetAllPlacedViews().Select(id => doc.GetElement(id)).OfType<ViewPlan>().ToList();
        // Text in a dependent view belongs to its parent view.
        ElementId Owner(View v) => v.GetPrimaryViewId() is { } p && p != ElementId.InvalidElementId ? p : v.Id;
        var owners = plans.Select(Owner).ToHashSet();
        var old = Store.Marked(doc, Store.Label).Where(e => owners.Contains(e.OwnerViewId)).Select(e => e.Id).ToList();
        if (old.Count > 0) doc.Delete(old);
        if (!draw) return 0;

        double text = doc.GetElement(textType).get_Parameter(BuiltInParameter.TEXT_SIZE)?.AsDouble() ?? 3.0 / 32 / 12;
        var done = new HashSet<(ElementId, string)>();
        int labeled = 0;
        foreach (var plan in plans)
        {
            var shown = new FilteredElementCollector(doc, plan.Id).OfClass(typeof(Autodesk.Revit.DB.Plumbing.Pipe))
                .Select(e => e.UniqueId)
                .Concat(new FilteredElementCollector(doc, plan.Id).OfClass(typeof(Autodesk.Revit.DB.Plumbing.FlexPipe))
                    .Select(e => e.UniqueId)).ToHashSet();
            var owner = Owner(plan);
            double gap = text * 0.6 * plan.Scale;
            bool any = false;
            foreach (var run in model.Systems.SelectMany(s => s.Runs))
            {
                var best = run.Segments.Where(s => shown.Contains(s.PipeId)).Select(s => model.Points(s))
                    .Select(p => Clip(plan, p.From, p.To)).Where(p => p is not null).Select(p => p!.Value)
                    .OrderByDescending(p => Flat(plan, p.To - p.From).GetLength()).Cast<(XYZ From, XYZ To)?>().FirstOrDefault();
                if (best is not { } at || !done.Add((owner, run.Label))) continue;
                var along = Flat(plan, at.To - at.From);
                bool sideways = Math.Abs(along.DotProduct(plan.UpDirection)) > Math.Abs(along.DotProduct(plan.RightDirection));
                Place(plan, owner, (at.From + at.To) / 2, run.Label, sideways
                    ? (plan.RightDirection * gap, HorizontalTextAlignment.Left, VerticalTextAlignment.Middle)
                    : (plan.UpDirection * gap, HorizontalTextAlignment.Center, VerticalTextAlignment.Bottom));
                any = true;
            }
            foreach (var (system, meter) in meters)
            {
                var point = model.Point(meter);
                if (!meter.Run.Segments.Any(s => (s.FromKey == meter.Key || s.ToKey == meter.Key) && shown.Contains(s.PipeId))) continue;
                if (Clip(plan, point, point) is null || !done.Add((owner, "METER " + system.Prefix))) continue;
                Place(plan, owner, point, "METER " + system.Prefix,
                    (plan.UpDirection * -gap, HorizontalTextAlignment.Center, VerticalTextAlignment.Top));
            }
            if (any) labeled++;
        }
        return labeled;

        void Place(ViewPlan plan, ElementId owner, XYZ at, string value, (XYZ Move, HorizontalTextAlignment H, VerticalTextAlignment V) how)
        {
            var spot = at - plan.ViewDirection * (at - plan.Origin).DotProduct(plan.ViewDirection) + how.Move;
            Store.Mark(TextNote.Create(doc, owner, spot, value, new TextNoteOptions(textType)
            {
                HorizontalAlignment = how.H,
                VerticalAlignment = how.V
            }), Store.Label);
        }
    }

    private static XYZ Flat(View view, XYZ v) => v - view.ViewDirection * v.DotProduct(view.ViewDirection);

    // The part of a line inside the plan's crop box, or null when none of it is.
    private static (XYZ From, XYZ To)? Clip(View view, XYZ from, XYZ to)
    {
        if (!view.CropBoxActive) return (from, to);
        var box = view.CropBox;
        var a = box.Transform.Inverse.OfPoint(from);
        var d = box.Transform.Inverse.OfPoint(to) - a;
        double start = 0, end = 1;
        foreach (var (p, step, min, max) in new[] { (a.X, d.X, box.Min.X, box.Max.X), (a.Y, d.Y, box.Min.Y, box.Max.Y) })
        {
            if (Math.Abs(step) < 1e-9)
            {
                if (p < min || p > max) return null;
                continue;
            }
            double t1 = (min - p) / step, t2 = (max - p) / step;
            start = Math.Max(start, Math.Min(t1, t2));
            end = Math.Min(end, Math.Max(t1, t2));
        }
        return start > end ? null : (from + (to - from) * start, from + (to - from) * end);
    }
}
