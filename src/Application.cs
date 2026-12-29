using System.Windows;
using System.Windows.Media;
using Autodesk.Revit.UI;

namespace Comfort.Plumbing;

/// <summary>Adds the Plumbing panel to the COMFORT tab. New plumbing tools get their button here.</summary>
public sealed class Application : IExternalApplication
{
    private const string PanelName = "Plumbing";

    public Result OnStartup(UIControlledApplication application)
    {
        var tab = "COMFORT";
        foreach (var name in new[] { "COMFORT", "Comfort" })
        {
            try
            {
                if (application.GetRibbonPanels(name).Count == 0) continue;
                tab = name;
                break;
            }
            catch (Autodesk.Revit.Exceptions.ArgumentException)
            {
                // Revit throws when the tab does not exist yet.
            }
        }
        try { application.CreateRibbonTab(tab); }
        catch (Autodesk.Revit.Exceptions.ArgumentException)
        {
            // Another Comfort tool already created the tab.
        }

        var panel = application.GetRibbonPanels(tab).FirstOrDefault(p =>
            string.Equals(p.Name, PanelName, StringComparison.OrdinalIgnoreCase))
            ?? application.CreateRibbonPanel(tab, PanelName);
        if (panel.GetItems().All(item => item.Name != "Comfort.GasLengths"))
        {
            panel.AddItem(new PushButtonData("Comfort.GasLengths", "GAS\nLENGTHS",
                typeof(Application).Assembly.Location, typeof(GasLengthsCommand).FullName!)
            {
                ToolTip = "Put a chart of gas pipe lengths on the open sheet, or update the one already there.",
                LongDescription = "Counts every P-NAT GAS pipe in the model, labels the runs on this sheet's plans, "
                    + "and finds the longest run from the meter.",
                Image = Icon(16),
                LargeImage = Icon(32)
            });
        }
        return Result.Succeeded;
    }

    public Result OnShutdown(UIControlledApplication application) => Result.Succeeded;

    // A gas pipe with a tee, above a dimension line.
    private static DrawingImage Icon(int size)
    {
        var drawing = new DrawingGroup();
        using (var c = drawing.Open())
        {
            double u = size / 32.0;
            c.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, size, size));
            c.DrawRectangle(Brushes.Goldenrod, null, new Rect(3 * u, 11 * u, 26 * u, 6 * u));
            c.DrawRectangle(Brushes.Goldenrod, null, new Rect(13 * u, 3 * u, 6 * u, 9 * u));
            c.DrawRectangle(Brushes.DarkGoldenrod, null, new Rect(11 * u, 9 * u, 10 * u, 10 * u));
            var pen = new Pen(Brushes.SteelBlue, 2 * u);
            c.DrawLine(pen, new Point(3 * u, 26 * u), new Point(29 * u, 26 * u));
            c.DrawLine(pen, new Point(4 * u, 22 * u), new Point(4 * u, 30 * u));
            c.DrawLine(pen, new Point(28 * u, 22 * u), new Point(28 * u, 30 * u));
        }
        var image = new DrawingImage(drawing);
        image.Freeze();
        return image;
    }
}
