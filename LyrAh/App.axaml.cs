using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

namespace LyrAh;

public sealed partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            Config config = Config.Load();
            if (LaunchOptions.Style != null) config.Style = LaunchOptions.Style;
            if (LaunchOptions.Scene != null) config.Scene = LaunchOptions.Scene;
            if (LaunchOptions.Setup)
                desktop.MainWindow = new SetupWindow(config);
            else
                desktop.MainWindow = new StageWindow(config);
        }
        base.OnFrameworkInitializationCompleted();
    }
}
