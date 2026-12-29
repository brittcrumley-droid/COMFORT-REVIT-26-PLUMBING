using System.Windows.Interop;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Comfort.Plumbing;

[Transaction(TransactionMode.Manual)]
public sealed class GasLengthsCommand : IExternalCommand
{
    private const string Title = "GAS LENGTHS";

    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        var ui = commandData.Application;
        var active = ui.ActiveUIDocument;
        if (active is null) return Result.Cancelled;
        var doc = active.Document;
        if (doc.IsFamilyDocument || SheetFor(doc, active.ActiveView) is not { } sheet || sheet.IsPlaceholder)
        {
            TaskDialog.Show(Title, "Open the sheet where you want the chart, then push GAS LENGTHS again.");
            return Result.Cancelled;
        }
        if (doc.IsReadOnly)
        {
            TaskDialog.Show(Title, "This model is read-only, so the chart can't be added.");
            return Result.Cancelled;
        }

        var model = GasModel.Read(doc);
        if (model.Systems.Count == 0)
        {
            TaskDialog.Show(Title, $"No pipe in this model has the System Type {GasModel.SystemTypeName}."
                + (model.OtherTypes.Count > 0 ? "\n\nTypes found:\n" + string.Join("\n", model.OtherTypes) : ""));
            return Result.Cancelled;
        }

        var settings = Store.LoadSettings(doc);
        var window = new GasWindow($"{sheet.SheetNumber} - {sheet.Name}", model.Systems, settings.Percent, settings.Labels,
            settings.Meters, model.Size);
        new WindowInteropHelper(window).Owner = ui.MainWindowHandle;
        if (window.ShowDialog() != true) return Result.Cancelled;

        var meters = window.Meters;
        settings.Percent = window.Percent;
        settings.Labels = window.Labels;
        settings.Meters = meters.Where(m => m.Value != m.Key.MeterChoices[0]).Select(m => m.Value.Key).ToList();
        var rows = GasTable.Build(model.Systems, meters, window.Percent, model.Size, DateTime.Now.ToString("MM/dd/yyyy"));

        Viewport viewport;
        bool isNew;
        int plans;
        using (var transaction = new Transaction(doc, "Gas lengths"))
        {
            transaction.Start();
            try
            {
                var textType = SheetWriter.TextType(doc);
                plans = SheetWriter.Labels(doc, sheet, model, meters, textType, window.Labels);
                (viewport, isNew) = SheetWriter.Table(doc, sheet, rows, textType);
                Store.SaveSettings(doc, settings);
            }
            catch (Exception e) when (e is Autodesk.Revit.Exceptions.ApplicationException or InvalidOperationException)
            {
                transaction.RollBack();
                TaskDialog.Show(Title, "Nothing was changed. Revit reported:\n\n" + e.Message
                    + (doc.IsWorkshared ? "\n\nIf someone else has this sheet or one of its views checked out, ask them to sync, then try again." : ""));
                return Result.Cancelled;
            }
            if (transaction.Commit() != TransactionStatus.Committed) return Result.Cancelled;
        }

        var notes = new List<string>();
        if (isNew)
        {
            if (active.ActiveView.Id == sheet.Id) active.Selection.SetElementIds(new[] { viewport.Id });
            notes.Add("The chart is in the middle of the sheet. Drag it where you want it. Later updates will leave it there.");
        }
        if (window.Labels && plans == 0) notes.Add("No plan on this sheet shows gas pipe, so no runs were labeled.");
        if (notes.Count > 0) TaskDialog.Show(Title, string.Join("\n\n", notes));
        return Result.Succeeded;
    }

    // The open sheet, or the sheet of the plan the user has open or activated.
    private static ViewSheet? SheetFor(Document doc, View? view)
    {
        if (view is null or ViewSheet) return view as ViewSheet;
        var sheets = new FilteredElementCollector(doc).OfClass(typeof(Viewport)).Cast<Viewport>()
            .Where(v => v.ViewId == view.Id).Select(v => v.SheetId).Distinct().ToList();
        return sheets.Count == 1 ? doc.GetElement(sheets[0]) as ViewSheet : null;
    }
}
