using Avalonia;
using Avalonia.Headless;
using Eendraad.UiTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Eendraad.UiTests;

public class TestAppBuilder
{
    // Skia + real drawing so tests can capture rendered frames.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<Eendraad.App.App>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
