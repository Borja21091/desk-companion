using DeskCompanion.Core.World;

namespace DeskCompanion.Platforms;

/// <summary>Secondary is a right click.</summary>
public enum PointerKind { Down, Move, Up, Secondary }

public readonly record struct PointerInput(PointerKind Kind, int Id, double X, double Y, double DX, double DY, bool Pressed);

/// <summary>What the app needs from the operating system. All calls come from the UI thread.</summary>
public interface IPlatform : IDisposable
{
    event Action<PointerInput>? Pointer;

    /// <param name="active">False while the companion is away; window details are then not needed.</param>
    DesktopSnapshot Snapshot(bool active);

    void Show(IReadOnlyList<SpriteView> sprites, bool clickThrough);

    /// <summary>Replaces the global hotkey. False when the combination is taken.</summary>
    bool SetHotkey(Hotkey? hotkey, Action pressed);

    void SetAutoStart(bool enabled);

    static IPlatform Create()
    {
        if (OperatingSystem.IsWindows()) return new WindowsPlatform();
        if (OperatingSystem.IsMacOS()) return new MacPlatform();
        return new GenericPlatform();
    }
}
