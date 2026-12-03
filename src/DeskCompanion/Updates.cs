using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using DeskCompanion.Core.Updates;
using Microsoft.Win32;

namespace DeskCompanion;

/// <summary>What the update differs in per system: how this copy was installed, and how a download is installed.</summary>
internal static class Updates
{
    public static Version Current { get; } =
        Release.ParseVersion(Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion?.Split('+')[0] ?? "")
        ?? Assembly.GetEntryAssembly()?.GetName().Version ?? new Version(0, 0, 0);

    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create), "DeskCompanion", "updates");

    public static bool Arm64 => RuntimeInformation.OSArchitecture == Architecture.Arm64;

    /// <summary>The macOS app bundle that runs, if any.</summary>
    private static string? Bundle =>
        Environment.ProcessPath is { } p && Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(p))) is { } b && b.EndsWith(".app") ? b : null;

    public static UpdateKind Detect()
    {
        if (OperatingSystem.IsWindows())
        {
            // Installed by the installer: the folder of this exe is the one that the installer wrote down.
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\DeskCompanion");
            string? dir = key?.GetValue("InstallDir") as string;
            return dir is not null && Same(dir, AppContext.BaseDirectory) ? UpdateKind.WindowsInstaller : UpdateKind.NotifyOnly;
        }
        if (OperatingSystem.IsMacOS() && Bundle is { } bundle && Writable(Path.GetDirectoryName(bundle)!)) return UpdateKind.MacApp;
        return UpdateKind.NotifyOnly;
    }

    private static bool Same(string a, string b) =>
        string.Equals(Path.GetFullPath(a).TrimEnd('\\', '/'), Path.GetFullPath(b).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private static bool Writable(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, $".dc-write-{Environment.ProcessId}");
            File.WriteAllText(probe, "");
            File.Delete(probe);
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    /// <summary>Starts the installation of a checked download. The app must quit right after; the update starts it again.</summary>
    public static void Install(UpdateKind kind, string file)
    {
        if (kind == UpdateKind.WindowsInstaller)
        {
            // The installer waits until this app has quit, installs silently, and starts the new version.
            Process.Start(new ProcessStartInfo(file, "/S /UPDATE") { UseShellExecute = false });
            return;
        }
        if (kind == UpdateKind.MacApp && Bundle is { } bundle)
        {
            string work = Path.Combine(Path.GetDirectoryName(file)!, "unpacked");
            // ditto keeps the signature and permissions of the app. Downloads made by the app carry no quarantine flag.
            string script = $$"""
                set -e
                rm -rf "$2"; mkdir -p "$2"
                /usr/bin/ditto -x -k "$1" "$2"
                new=$(find "$2" -maxdepth 1 -name '*.app' | head -n 1)
                [ -n "$new" ]
                while kill -0 {{Environment.ProcessId}} 2>/dev/null; do sleep 0.3; done
                rm -rf "$3.old"; mv "$3" "$3.old"; mv "$new" "$3"; rm -rf "$3.old" "$2"
                /usr/bin/open "$3"
                """;
            var p = new ProcessStartInfo("/bin/sh") { UseShellExecute = false };
            foreach (var a in new[] { "-c", script, "update", file, work, bundle }) p.ArgumentList.Add(a);
            Process.Start(p);
        }
    }

    public static void Open(string url)
    {
        try
        {
            if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            else Process.Start(OperatingSystem.IsMacOS() ? "open" : "xdg-open", url);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException) { }
    }
}
