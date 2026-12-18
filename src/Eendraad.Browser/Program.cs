using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Eendraad.App;
using Eendraad.App.Session;
using Eendraad.Browser;

[assembly: SupportedOSPlatform("browser")]

internal sealed partial class Program
{
    private static async Task Main(string[] args)
    {
        FileDelivery.Handler = Download.Deliver;          // saved and exported files become downloads
        await PersistentFiles.RestoreAsync();             // settings, recent files, documents and the autosave come back
        PersistentFiles.Start();
        await BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Eendraad.App.App>();
}
