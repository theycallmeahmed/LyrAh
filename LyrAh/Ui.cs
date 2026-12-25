using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;

namespace LyrAh;

/// <summary>The few pieces LyrAh's windows are built from. Looks live in App.axaml.</summary>
internal static class Ui
{
    public static IBrush Brush(string key) => (IBrush)Application.Current!.FindResource(key)!;

    public static readonly IBrush Window = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(22, 22, 20)),
        Side = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(16, 16, 15));

    private static SkiaSharp.SKColor _accent;

    /// <summary>The accent is the cover that is playing. A cover without colour gives a neutral one; no song gives LyrAh's green.</summary>
    public static void Follow(Player player)
    {
        SkiaSharp.SKColor c = new(54, 179, 126);
        if (player.Snapshot != null)
        {
            player.Accent.ToHsl(out _, out float s, out _);
            c = s < 12 ? new SkiaSharp.SKColor(214, 210, 202) : Glass.Tone(player.Accent, 72, 66);
        }
        if (c == _accent) return;
        _accent = c;
        // these brushes are shared, so everything already on screen follows
        Color main = Color.FromRgb(c.Red, c.Green, c.Blue), lift = Color.FromRgb(Up(c.Red), Up(c.Green), Up(c.Blue));
        Set("Accent", main); Set("SliderTrackValueFill", main);
        Set("AccentHover", lift); Set("SliderTrackValueFillPointerOver", lift); Set("SliderTrackValueFillPressed", lift);
        static byte Up(byte v) => (byte)(v + (255 - v) / 5);
        static void Set(string key, Color color) { if (Brush(key) is SolidColorBrush b) b.Color = color; }
    }

    public static TextBlock Text(string text, string role = "") =>
        role.Length > 0 ? new TextBlock { Text = text, Classes = { role } } : new TextBlock { Text = text };

    public const string Check = "M2,8.5 L6.2,12.5 L14,4", Left = "M10,2 L4,8 L10,14", Right = "M6,2 L12,8 L6,14",
        Star = "M8,1.6 L9.95,5.75 L14.5,6.35 L11.15,9.45 L12,13.95 L8,11.75 L4,13.95 L4.85,9.45 L1.5,6.35 L6.05,5.75 Z";

    /// <summary>A 16-unit line icon, so nothing depends on which symbol font a PC has.</summary>
    public static Control Icon(string data, IBrush? stroke = null, bool filled = false, double size = 16)
    {
        var brush = stroke ?? Brush("Ink");
        return new Viewbox
        {
            Width = size, Height = size,
            Child = new Canvas
            {
                Width = 16, Height = 16,
                Children =
                {
                    new Avalonia.Controls.Shapes.Path
                    {
                        Data = Geometry.Parse(data), Stroke = brush, StrokeThickness = 1.7, StrokeLineCap = PenLineCap.Round,
                        StrokeJoin = PenLineJoin.Round, Fill = filled ? brush : null
                    }
                }
            }
        };
    }

    public static ToggleButton Switch(bool value, Action<bool> apply, string name)
    {
        var t = new ToggleButton { IsChecked = value, Classes = { "switch" } };
        Avalonia.Automation.AutomationProperties.SetName(t, name);
        t.IsCheckedChanged += (_, _) => apply(t.IsChecked == true);
        return t;
    }

    public static ComboBox Combo(string name, string[] items, string current, Action<string> apply)
    {
        var combo = new ComboBox { ItemsSource = items, SelectedItem = current, Width = 200 };
        Avalonia.Automation.AutomationProperties.SetName(combo, name);
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is string s) apply(s); };
        return combo;
    }

    /// <summary>A slider with its value beside it, so a setting can be put back exactly.</summary>
    public static Control Slide(string name, double min, double max, double value, Action<double> apply, Action save)
    {
        var label = new TextBlock { Width = 44, TextAlignment = TextAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Foreground = Brush("Ink2"), Text = $"{value * 100:0}%" };
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 152, Margin = new Thickness(0, -8), VerticalAlignment = VerticalAlignment.Center };
        Avalonia.Automation.AutomationProperties.SetName(slider, name);
        // apply while dragging, write the file once the hand comes off
        var settle = new Avalonia.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        settle.Tick += (_, _) => { settle.Stop(); save(); };
        slider.ValueChanged += (_, e) =>
        {
            double v = Math.Abs(e.NewValue - 1) < 0.025 ? 1 : e.NewValue;
            apply(v);
            label.Text = $"{v * 100:0}%";
            settle.Stop();
            settle.Start();
        };
        return new StackPanel { Orientation = Orientation.Horizontal, Children = { slider, label } };
    }

    /// <summary>Rows that belong together, parted by hairlines.</summary>
    public static StackPanel Rows(params Control[] rows)
    {
        var stack = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) stack.Children.Add(new Border { Classes = { "separator" } });
            stack.Children.Add(rows[i]);
        }
        return stack;
    }

    public static Grid Row(string label, Control control, string? hint = null, double pad = 0)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(pad, 8), MinHeight = 40 };
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2, Margin = new Thickness(0, 0, 16, 0) };
        left.Children.Add(new TextBlock { Text = label, FontWeight = FontWeight.Medium });
        if (hint != null) left.Children.Add(Text(hint, "secondary"));
        grid.Children.Add(left);
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        return grid;
    }

    /// <summary>One choice in a popover, ticked when it is the current one.</summary>
    public static Button Option(string text, bool on, Action pick, FontFamily? face = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), VerticalAlignment = VerticalAlignment.Center };
        var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center };
        if (face != null) label.FontFamily = face;
        grid.Children.Add(label);
        if (on)
        {
            var tick = Icon(Check, Brush("Accent"));
            Grid.SetColumn(tick, 1);
            grid.Children.Add(tick);
        }
        var b = new Button { Classes = { "option" }, Content = grid };
        b.Click += (_, _) => pick();
        return b;
    }
}
