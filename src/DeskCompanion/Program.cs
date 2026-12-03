using Avalonia;
using Avalonia.Controls;

namespace DeskCompanion;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using var single = new Mutex(true, "DeskCompanion.SingleInstance", out bool first);
        if (!first) return 0;
        return AppBuilder.Configure<App>().UsePlatformDetect()
            .With(new MacOSPlatformOptions { ShowInDock = false })
            .StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }
}
