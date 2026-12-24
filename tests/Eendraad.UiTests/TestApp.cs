using Avalonia;
using Avalonia.Headless;
using Eendraad.UiTests;

[assembly: AvaloniaTestApplication(typeof(TestAppBuilder))]

namespace Eendraad.UiTests;

/// <summary>The app, but in English and light whatever the settings of whoever runs the tests say.</summary>
public class TestApp : Eendraad.App.App
{
    public override void OnFrameworkInitializationCompleted()
    {
        base.OnFrameworkInitializationCompleted();
        Eendraad.Core.Services.Loc.Set("en");
        Eendraad.App.Views.MainView.ApplyTheme("light");
    }
}

public class TestAppBuilder
{
    // Skia + real drawing so tests can capture rendered frames.
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
