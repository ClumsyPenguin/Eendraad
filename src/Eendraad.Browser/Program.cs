using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Eendraad.App;
using Eendraad.App.Session;
using Eendraad.Browser;

[assembly: SupportedOSPlatform("browser")]

internal sealed partial class Program
{
    private static Task Main(string[] args)
    {
        FileDelivery.Handler = Download.Deliver;          // saved and exported files become downloads
        return BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Eendraad.App.App>();
}
