using System;
using Avalonia;

namespace AvaloniaUI;

internal sealed class Program {
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main (string[] args) => BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp () {
        AppBuilder builder = AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();
        /// Windows renders through Avalonia's Skia software backend so the
        /// ANGLE native OpenGL library is not needed (keeps the publish
        /// smaller). Other platforms keep their default GPU backend.
        if (OperatingSystem.IsWindows()) {
            builder = builder.With(new Win32PlatformOptions {
                RenderingMode = new[] { Win32RenderingMode.Software },
            });
        }
        return builder;
    }
}
