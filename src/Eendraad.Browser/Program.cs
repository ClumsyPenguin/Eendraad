using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Browser;
using Eendraad.App;
using Eendraad.App.Session;
using Eendraad.Core.Services;
using Eendraad.Browser;

[assembly: SupportedOSPlatform("browser")]

internal static partial class Program
{
    private static async Task Main(string[] args)
    {
        Perf.Enabled = args.Any(a => a.Contains("perf=1"));      // ?perf=1 prints timings to the console
        FileDelivery.Handler = Download.Deliver;          // saved and exported files become downloads
        await PersistentFiles.RestoreAsync();             // settings, recent files, documents and the autosave come back
        PersistentFiles.Start();
        await BuildAvaloniaApp()
            .WithInterFont()
            .StartBrowserAppAsync("out");
    }

    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Eendraad.App.App>();
}
