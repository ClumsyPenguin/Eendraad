using Avalonia;
using System;

using Eendraad.App;

namespace Eendraad.Desktop;

class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        // PDFs (an architect's plan) are read with PDFium on a desktop
        Eendraad.Core.Rendering.Plan.PdfImport.Rasterizer = new Eendraad.Pdf.PdfiumRasterizer();
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<Eendraad.App.App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
