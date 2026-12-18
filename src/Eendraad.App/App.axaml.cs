using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Eendraad.App.Views;

namespace Eendraad.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var settings = AppSettings.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad", "settings.json"));
            // first run: follow the system language; afterwards the saved choice wins
            Loc.Set(settings.Existed && settings.Language != null ? settings.Language : Loc.FromCulture(System.Globalization.CultureInfo.CurrentUICulture));
            MainWindow.ApplyTheme(settings.Theme);
            desktop.MainWindow = new MainWindow { Settings = settings };
        }

        base.OnFrameworkInitializationCompleted();
    }
}