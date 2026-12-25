using System;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace LyrAh;

/// <summary>Settings: grouped rows. Every change applies at once, on the stage behind.</summary>
public sealed class SettingsWindow : Window
{
    public SettingsWindow(StageWindow stage, Config cfg)
    {
        AppIcon.Apply(this);
        Title = "LyrAh Settings";
        Width = 520;
        Height = 780;
        MinWidth = 460;
        MinHeight = 480;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = 40;
        Background = Ui.Window;

        var body = new StackPanel { Margin = new Thickness(32, 40, 32, 32) };
        body.Children.Add(Ui.Text("Settings", "title"));

        body.Children.Add(Ui.Text("Appearance", "section"));
        body.Children.Add(Ui.Rows(
            StyleRow(stage),
            Ui.Row("Font", Ui.Combo("Font", Gfx.FontFamilies, stage.CurrentFont, stage.ApplyFont)),
            Ui.Row("Background", Ui.Combo("Background", Scenes.All.Select(s => s.Name).ToArray(),
                Scenes.All.FirstOrDefault(s => s.Id == stage.CurrentScene).Name ?? Scenes.All[0].Name,
                name => stage.ApplyScene(Scenes.All.First(s => s.Name == name).Id)), "For styles without a scene of their own"),
            Ui.Row("Text size", Ui.Slide("Text size", 0.7, 1.5, cfg.TextScale, v => cfg.TextScale = v, cfg.Save)),
            Ui.Row("Match the album cover", Ui.Switch(cfg.MatchCover, v => { cfg.MatchCover = v; cfg.Save(); Gfx.Theme.Load(cfg); }, "Match the album cover"), "Lyric colours follow whatever is playing")));

        body.Children.Add(Ui.Text("Rim light", "section"));
        body.Children.Add(Ui.Rows(
            Ui.Row("Show the rim light", Ui.Switch(stage.RimOnState, stage.ApplyRim, "Rim light"), "Glows around the screen edge with the music"),
            Ui.Row("Thickness", Ui.Slide("Rim thickness", 0.4, 2.4, cfg.RimThickness, v => cfg.RimThickness = v, cfg.Save)),
            Ui.Row("Glow", Ui.Slide("Rim glow", 0.4, 2.2, cfg.RimGlow, v => cfg.RimGlow = v, cfg.Save))));

        body.Children.Add(Ui.Text("Behaviour", "section"));
        body.Children.Add(Ui.Rows(
            Ui.Row("Mini player", Ui.Switch(stage.MiniOnState, stage.ApplyMini, "Mini player"), "A floating capsule with the live line"),
            Ui.Row("Keep the screen awake", Ui.Switch(cfg.KeepAwake, v => { cfg.KeepAwake = v; cfg.Save(); }, "Keep the screen awake"), "Only while music is playing")));

        body.Children.Add(Ui.Text("Keyboard", "section"));
        body.Children.Add(Ui.Rows(new Border { Padding = new Thickness(0, 10), Child = Shortcuts() }));

        var done = new Button { Content = "Done", MinWidth = 96 };
        done.Click += (_, _) => Close();
        DockPanel.SetDock(done, Dock.Right);
        var footer = new Border
        {
            BorderBrush = Ui.Brush("Line"), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(32, 14),
            Child = new DockPanel { LastChildFill = false, Children = { done } }
        };

        DockPanel.SetDock(footer, Dock.Bottom);
        Content = new DockPanel { Children = { footer, new ScrollViewer { Content = body, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled } } };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
    }

    /// <summary>The current style as a picture. Choosing among them all is the gallery's job.</summary>
    private Control StyleRow(StageWindow stage)
    {
        var picture = new Image { Stretch = Stretch.UniformToFill };
        var name = new TextBlock { FontWeight = FontWeight.Medium, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0) };
        var change = new Button { Content = "Change style", VerticalAlignment = VerticalAlignment.Center };
        change.Click += (_, _) => stage.ShowGallery();
        void Fill()
        {
            var e = Catalogue.All.First(s => s.Id == stage.CurrentStyle);
            name.Text = e.Name;
            picture.Source = GalleryWindow.Thumb(e.Id);
        }
        Fill();
        Activated += (_, _) => Fill();
        Grid.SetColumn(name, 1);
        Grid.SetColumn(change, 2);
        return new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"), Margin = new Thickness(0, 12),
            Children = { new Border { Width = 128, Height = 72, CornerRadius = new CornerRadius(8), ClipToBounds = true, Child = picture }, name, change }
        };
    }

    private static Control Shortcuts()
    {
        (string Key, string What)[] keys =
        {
            ("S", "Next style"), ("G", "Style gallery"), ("R", "Rim light"), ("N", "Mini player"), ("B", "Next background"),
            ("T", "Next font"), ("F", "Fullscreen"), ("← →", "Lyric timing"), ("M", "Menu"), ("Esc", "Close")
        };
        var grid = new UniformGrid { Columns = 2 };
        foreach (var (key, what) in keys)
            grid.Children.Add(new StackPanel
            {
                Orientation = Orientation.Horizontal, Spacing = 10, Margin = new Thickness(0, 4),
                Children =
                {
                    new Border
                    {
                        MinWidth = 30, Height = 24, CornerRadius = new CornerRadius(6), Background = Ui.Brush("Fill2"), Padding = new Thickness(7, 0),
                        Child = new TextBlock { Text = key, FontSize = 12, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
                    },
                    new TextBlock { Text = what, Foreground = Ui.Brush("Ink2"), VerticalAlignment = VerticalAlignment.Center }
                }
            });
        return grid;
    }
}
