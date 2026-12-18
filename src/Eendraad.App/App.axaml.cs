using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Eendraad.App.Views;
using SkiaSharp;

namespace Eendraad.App;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        var settings = AppSettings.Load(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Eendraad", "settings.json"));
        // first run: follow the system language; afterwards the saved choice wins
        Loc.Set(settings.Existed && settings.Language != null ? settings.Language : Loc.FromCulture(System.Globalization.CultureInfo.CurrentUICulture));
        MainView.ApplyTheme(settings.Theme);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow { Settings = settings };
        }
        else if (ApplicationLifetime is ISingleViewApplicationLifetime single)
        {
            // a browser (or a phone): one view, no windows
            if (OperatingSystem.IsBrowser()) UseBundledFonts();
            single.MainView = new MainView { Settings = settings };
        }

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>A browser has no system fonts: draw the preview and the PDF with the Inter font that ships with the application.</summary>
    static void UseBundledFonts()
    {
        try
        {
            SKTypeface? Load(string nameContains)
            {
                var uri = new Uri("avares://Avalonia.Fonts.Inter/");
                var asset = Avalonia.Platform.AssetLoader.GetAssets(uri, null)
                    .FirstOrDefault(a => a.AbsolutePath.Contains(nameContains, StringComparison.OrdinalIgnoreCase) && a.AbsolutePath.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase));
                return asset == null ? null : SKTypeface.FromStream(Avalonia.Platform.AssetLoader.Open(asset));
            }
            var regular = Load("Regular") ?? Load("Inter");
            var bold = Load("Bold") ?? regular;
            if (regular != null) Eendraad.Core.Rendering.Fonts.Use(regular, bold!);
        }
        catch (Exception) { /* keep the default typeface */ }
    }
}
