using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform;

namespace LyrAh;

/// <summary>
/// Settings, laid out as grouped glass lists (section header, rounded group, hairline-separated rows)
/// over a slow album-coloured aurora. Same options as before plus colour matching and keep-awake.
/// </summary>
public sealed class SettingsWindow : Window
{
    public SettingsWindow(StageWindow stage, Config cfg)
    {
        AppIcon.Apply(this);
        Title = "LyrAh Settings";
        Width = 480;
        Height = 760;
        MinWidth = 440;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Mica, WindowTransparencyLevel.AcrylicBlur, WindowTransparencyLevel.None };
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = 36;
        Background = new SolidColorBrush(Color.FromRgb(12, 11, 18));
        Foreground = Brushes.White;

        var body = new StackPanel { Margin = new Thickness(22, 44, 22, 22), Spacing = 2 };

        // header
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 14, Margin = new Thickness(2, 0, 0, 8) };
        header.Children.Add(Badge(46));
        var titles = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 1 };
        titles.Children.Add(new TextBlock { Text = "LyrAh", Classes = { "title" } });
        titles.Children.Add(new TextBlock { Text = "Lyrics, rim light and styles", Classes = { "secondary" } });
        header.Children.Add(titles);
        body.Children.Add(header);

        // appearance
        body.Children.Add(Section("APPEARANCE"));
        body.Children.Add(Group(
            Row("Style", Combo(StageWindow.StyleList.Select(s => s.Name).ToArray(),
                StageWindow.StyleList.FirstOrDefault(s => s.Id == stage.CurrentStyle).Name ?? StageWindow.StyleList[0].Name,
                name => stage.ApplyStyle(StageWindow.StyleList.First(s => s.Name == name).Id))),
            Row("Font", Combo(Gfx.FontFamilies, stage.CurrentFont, stage.ApplyFont)),
            Row("Background", Combo(Scenes.All.Select(s => s.Name).ToArray(),
                Scenes.All.FirstOrDefault(s => s.Id == stage.CurrentScene).Name ?? Scenes.All[0].Name,
                name => stage.ApplyScene(Scenes.All.First(s => s.Name == name).Id))),
            Row("Text size", Slide(0.7, 1.5, cfg.TextScale, v => { cfg.TextScale = v; cfg.Save(); }))));

        // rim
        body.Children.Add(Section("AMBIENT RIM"));
        body.Children.Add(Group(
            Row("Rim light", Toggle(stage.RimOnState, stage.ApplyRim), "Glows in your album's colours and pulses with the beat"),
            Row("Thickness", Slide(0.4, 2.4, cfg.RimThickness, v => { cfg.RimThickness = v; cfg.Save(); })),
            Row("Glow", Slide(0.4, 2.2, cfg.RimGlow, v => { cfg.RimGlow = v; cfg.Save(); }))));

        // colours + behaviour
        body.Children.Add(Section("COLOURS & BEHAVIOUR"));
        body.Children.Add(Group(
            Row("Match the album cover", Toggle(cfg.MatchCover, v => { cfg.MatchCover = v; cfg.Save(); Gfx.Theme.Load(cfg); }), "Lyric colours follow whatever is playing"),
            Row("Mini player", Toggle(stage.MiniOnState, stage.ApplyMini), "Floating glass capsule with the live line"),
            Row("Keep screen awake", Toggle(cfg.KeepAwake, v => { cfg.KeepAwake = v; cfg.Save(); }), "Only while music is playing")));

        // footer
        var gallery = new Button { Content = "Open Style Gallery", Classes = { "pill" } };
        gallery.Click += (_, _) => stage.ShowGallery();
        var done = new Button { Content = "Done", Classes = { "accent" }, MinWidth = 96 };
        done.Click += (_, _) => Close();
        var footer = new DockPanel { Margin = new Thickness(0, 18, 0, 0), LastChildFill = false };
        DockPanel.SetDock(gallery, Dock.Left);
        DockPanel.SetDock(done, Dock.Right);
        footer.Children.Add(gallery);
        footer.Children.Add(done);
        body.Children.Add(footer);
        body.Children.Add(new TextBlock
        {
            Text = "Shortcuts: S style · G gallery · R rim · N mini · B background · ←/→ timing · F fullscreen",
            Classes = { "secondary" },
            Foreground = new SolidColorBrush(Color.FromArgb(110, 255, 255, 255)),
            Margin = new Thickness(2, 14, 0, 0),
            FontSize = 11.5
        });

        Content = new Grid
        {
            Children =
            {
                new AuroraBackdrop(stage.PlayerRef),
                new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled }
            }
        };
    }

    internal static Control Badge(double size)
    {
        return new Border
        {
            Width = size,
            Height = size,
            CornerRadius = new CornerRadius(size * 0.26),
            Background = (IBrush)Application.Current!.FindResource("LyrAhAccentGradient")!,
            BoxShadow = BoxShadows.Parse("0 6 18 0 #608B6CFF"),
            Child = new TextBlock
            {
                Text = "♪",
                FontSize = size * 0.5,
                FontWeight = FontWeight.Bold,
                Foreground = Brushes.White,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            }
        };
    }

    private static TextBlock Section(string text) => new() { Text = text, Classes = { "section" } };

    private static Border Group(params Control[] rows)
    {
        var stack = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0) stack.Children.Add(new Border { Classes = { "separator" }, Margin = new Thickness(16, 0, 0, 0) });
            stack.Children.Add(rows[i]);
        }
        return new Border { Classes = { "glass" }, Child = stack };
    }

    private static Control Row(string label, Control control, string? hint = null)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(16, 10, 14, 10), MinHeight = 34 };
        var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Spacing = 2 };
        left.Children.Add(new TextBlock { Text = label, FontSize = 14, FontWeight = FontWeight.Medium });
        if (hint != null) left.Children.Add(new TextBlock { Text = hint, Classes = { "secondary" }, FontSize = 11.5 });
        grid.Children.Add(left);
        control.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(control, 1);
        grid.Children.Add(control);
        return grid;
    }

    private static ToggleSwitch Toggle(bool value, Action<bool> apply)
    {
        var t = new ToggleSwitch { IsChecked = value, OnContent = null, OffContent = null, MinWidth = 0 };
        t.IsCheckedChanged += (_, _) => apply(t.IsChecked == true);
        return t;
    }

    private static ComboBox Combo(string[] items, string current, Action<string> apply)
    {
        var combo = new ComboBox { ItemsSource = items, SelectedItem = current, Width = 190 };
        combo.SelectionChanged += (_, _) => { if (combo.SelectedItem is string s) apply(s); };
        return combo;
    }

    private static Slider Slide(double min, double max, double value, Action<double> apply)
    {
        var slider = new Slider { Minimum = min, Maximum = max, Value = value, Width = 190 };
        slider.ValueChanged += (_, e) => apply(e.NewValue);
        return slider;
    }
}
