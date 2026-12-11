using Avalonia;
using Avalonia.Headless;
using ContabilDesk.UI;
using ContabilDesk.UI.Tests;

[assembly: AvaloniaTestApplication(typeof(TestApp))]

namespace ContabilDesk.UI.Tests;

public static class TestApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .WithInterFont()
        .UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
