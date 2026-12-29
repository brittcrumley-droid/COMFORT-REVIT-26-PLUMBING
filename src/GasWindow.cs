using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Comfort.Plumbing;

/// <summary>Asks for the allowance and the meter ends before the chart is drawn.</summary>
public sealed class GasWindow : Window
{
    private readonly TextBox percent = new() { Width = 60, Padding = new Thickness(4, 2, 4, 2), VerticalContentAlignment = VerticalAlignment.Center };
    private readonly CheckBox labels = new() { Content = "Label the runs on this sheet's plans", Margin = new Thickness(0, 12, 0, 0) };
    private readonly Dictionary<GasSystem, ComboBox> meters = new();

    public double Percent { get; private set; }
    public bool Labels => labels.IsChecked == true;
    public Dictionary<GasSystem, GasEnd> Meters =>
        meters.Where(m => m.Value.SelectedItem is Choice).ToDictionary(m => m.Key, m => ((Choice)m.Value.SelectedItem).End);

    private sealed record Choice(GasEnd End, string Text)
    {
        public override string ToString() => Text;
    }

    public GasWindow(string sheet, IReadOnlyList<GasSystem> systems, double startPercent, bool startLabels,
        IReadOnlyCollection<string> savedMeters, Func<double, string> size)
    {
        Title = "GAS LENGTHS";
        Width = 470;
        SizeToContent = SizeToContent.Height;
        MaxHeight = 720;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        percent.Text = startPercent.ToString("0.##", CultureInfo.CurrentCulture);
        labels.IsChecked = startLabels;

        var top = new StackPanel();
        top.Children.Add(new TextBlock { Text = "Chart for sheet " + sheet, FontWeight = FontWeights.SemiBold, FontSize = 14 });
        var allowance = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        allowance.Children.Add(new TextBlock { Text = "Fitting allowance  ", VerticalAlignment = VerticalAlignment.Center });
        allowance.Children.Add(percent);
        allowance.Children.Add(new TextBlock { Text = " %", VerticalAlignment = VerticalAlignment.Center });
        top.Children.Add(allowance);
        top.Children.Add(labels);
        top.Children.Add(new TextBlock
        {
            Text = "Where is the meter?",
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 16, 0, 0)
        });

        var list = new StackPanel();
        foreach (var system in systems) list.Children.Add(SystemRow(system, savedMeters, size));

        var ok = new Button { Content = "Create chart", IsDefault = true, MinWidth = 100, Padding = new Thickness(10, 5, 10, 5) };
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 80, Padding = new Thickness(10, 5, 10, 5), Margin = new Thickness(8, 0, 0, 0) };
        ok.Click += (_, _) => Accept();
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(ok);
        buttons.Children.Add(cancel);

        var layout = new DockPanel { Margin = new Thickness(16) };
        DockPanel.SetDock(top, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        layout.Children.Add(top);
        layout.Children.Add(buttons);
        layout.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        Content = layout;
    }

    private UIElement SystemRow(GasSystem system, IReadOnlyCollection<string> saved, Func<double, string> size)
    {
        var row = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
        row.Children.Add(new TextBlock
        {
            Text = $"{(system.Name.Length > 0 ? system.Name : "(no system name)")}: "
                + $"{system.Runs.Count} {(system.Runs.Count == 1 ? "run" : "runs")}, {GasTable.Feet(system.Length)}"
        });
        if (system.MeterChoices.Count == 0)
        {
            row.Children.Add(Note("No open pipe end, so there is no longest run for this system.", Brushes.DimGray));
            return row;
        }
        var picker = new ComboBox { Margin = new Thickness(0, 4, 0, 0), Padding = new Thickness(6, 4, 6, 4) };
        foreach (var end in system.MeterChoices)
            picker.Items.Add(new Choice(end, $"{end.Run.Label}, {size(end.Run.Size)}, {(end.Kind == EndKind.Capped ? "capped end" : "open end")}"));
        bool remembered = false;
        picker.SelectedIndex = 0;
        for (int i = 0; i < system.MeterChoices.Count && !remembered; i++)
            if (saved.Contains(system.MeterChoices[i].Key)) { picker.SelectedIndex = i; remembered = true; }
        var result = Note("", Brushes.DimGray);
        void Show()
        {
            var longest = picker.SelectedItem is Choice c ? system.LongestFrom(c.End) : null;
            result.Text = longest is null ? "No longest run found."
                : $"Longest run: {GasTable.Feet(longest.Length)}, ending at {longest.To.Run.Label}";
        }
        picker.SelectionChanged += (_, _) => Show();
        Show();
        row.Children.Add(picker);
        row.Children.Add(result);
        if (system.MeterUnclear && !remembered)
            row.Children.Add(Note("More than one end is this size. Check that this is the meter.", Brushes.Firebrick));
        if (system.Detached.Count > 0)
            row.Children.Add(Note($"Not connected to the rest of this system: {string.Join(", ", system.Detached.Take(6).Select(r => r.Label))}"
                + (system.Detached.Count > 6 ? "..." : ""), Brushes.Firebrick));
        meters[system] = picker;
        return row;
    }

    private static TextBlock Note(string text, Brush color) =>
        new() { Text = text, Foreground = color, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 3, 0, 0) };

    private void Accept()
    {
        if (!double.TryParse(percent.Text.Replace("%", "").Trim(), NumberStyles.Float, CultureInfo.CurrentCulture, out var value)
            || !(value >= 0 && value <= 200))
        {
            MessageBox.Show(this, "Enter a fitting allowance from 0 to 200.", Title);
            percent.Focus();
            percent.SelectAll();
            return;
        }
        Percent = value;
        DialogResult = true;
    }
}
