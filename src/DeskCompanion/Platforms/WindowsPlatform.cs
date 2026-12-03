using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.World;
using Microsoft.Win32;

namespace DeskCompanion.Platforms;

/// <summary>
/// Windows: one layered window per sprite (UpdateLayeredWindow). Windows passes clicks on fully transparent pixels of such
/// windows to whatever is below. The windows never take the focus and are not in Alt+Tab. Units are physical pixels.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed unsafe partial class WindowsPlatform : IPlatform
{
    private sealed class Sprite
    {
        public nint Handle;
        public PixelImage? Image;
        public int Left, Top;
        public bool Through, Visible;
    }

    private const int HotkeyId = 1;
    private static WindowsPlatform? s_instance;
    private readonly Dictionary<int, Sprite> _sprites = [];
    private readonly Dictionary<nint, int> _ids = [];
    private readonly nint _module, _message;
    private Action? _hotkey;
    private int _pressed;       // sprite id under the pressed button, or 0
    private POINT _last;
    private long _lastTopmost, _lastWindows, _lastQuiet;
    private List<nint> _windows = [];
    private QuietReason _quiet;
    private uint _lastInput;
    private POINT _inputCursor;
    private long _keys;

    public event Action<PointerInput>? Pointer;

    public WindowsPlatform()
    {
        s_instance = this;
        _module = GetModuleHandleW(null);
        fixed (char* name = "DeskCompanionSprite")
        {
            var c = new WNDCLASSEXW { cbSize = (uint)sizeof(WNDCLASSEXW), lpfnWndProc = &WndProc, hInstance = _module, hCursor = LoadCursorW(0, 32649 /* hand */), lpszClassName = name };
            RegisterClassExW(&c);
        }
        _message = CreateWindowExW(0, "DeskCompanionSprite", "", 0, 0, 0, 0, 0, -3 /* message only */, 0, _module, 0);
    }

    // ---- sprites ---------------------------------------------------------------------------------------------------
    public void Show(IReadOnlyList<SpriteView> sprites, bool clickThrough)
    {
        foreach (var id in _sprites.Keys.Where(k => sprites.All(s => s.Id != k)).ToList())
        {
            _ids.Remove(_sprites[id].Handle);
            DestroyWindow(_sprites[id].Handle);
            _sprites.Remove(id);
            if (_pressed == id) _pressed = 0;
        }
        long now = Environment.TickCount64;
        bool raise = now - _lastTopmost > 1000;
        if (raise) _lastTopmost = now;
        foreach (var v in sprites)
        {
            bool through = clickThrough || !v.Interactive;
            if (!_sprites.TryGetValue(v.Id, out var s))
            {
                s = new Sprite { Through = through };
                s.Handle = CreateWindowExW(Style(through), "DeskCompanionSprite", "Desk Companion", 0x80000000 /* WS_POPUP */, v.Left, v.Top, 1, 1, 0, 0, _module, 0);
                if (s.Handle == 0) continue;
                _sprites[v.Id] = s;
                _ids[s.Handle] = v.Id;
            }
            if (s.Through != through)
            {
                s.Through = through;
                SetWindowLongPtrW(s.Handle, -20, (nint)Style(through));
            }
            if (!ReferenceEquals(s.Image, v.Image)) Draw(s, v);
            else if (s.Left != v.Left || s.Top != v.Top) SetWindowPos(s.Handle, 0, v.Left, v.Top, 0, 0, 0x1 | 0x4 | 0x10 /* NOSIZE NOZORDER NOACTIVATE */);
            (s.Left, s.Top) = (v.Left, v.Top);
            if (!s.Visible)
            {
                s.Visible = true;
                ShowWindow(s.Handle, 4 /* SW_SHOWNOACTIVATE */);
            }
            if (raise) SetWindowPos(s.Handle, -1 /* HWND_TOPMOST */, 0, 0, 0, 0, 0x1 | 0x2 | 0x10);
        }
    }

    private static uint Style(bool through) => 0x80000u /* LAYERED */ | 0x8 /* TOPMOST */ | 0x80 /* TOOLWINDOW */ | 0x8000000 /* NOACTIVATE */ | (through ? 0x20u : 0);

    private static void Draw(Sprite s, SpriteView v)
    {
        var im = v.Image;
        nint screen = GetDC(0), memory = CreateCompatibleDC(screen);
        var info = new BITMAPINFOHEADER { biSize = (uint)sizeof(BITMAPINFOHEADER), biWidth = im.Width, biHeight = -im.Height, biPlanes = 1, biBitCount = 32 };
        void* bits;
        nint bitmap = CreateDIBSection(screen, &info, 0, &bits, 0, 0);
        if (bitmap != 0)
        {
            im.Pixels.AsSpan().CopyTo(new Span<uint>(bits, im.Pixels.Length));
            nint old = SelectObject(memory, bitmap);
            var pos = new POINT { X = v.Left, Y = v.Top };
            var size = new POINT { X = im.Width, Y = im.Height };
            var zero = default(POINT);
            uint blend = 0x01FF0000; // AC_SRC_OVER, full opacity, per-pixel alpha
            if (UpdateLayeredWindow(s.Handle, screen, &pos, &size, memory, &zero, 0, &blend, 2 /* ULW_ALPHA */) != 0) s.Image = im;
            SelectObject(memory, old);
            DeleteObject(bitmap);
        }
        DeleteDC(memory);
        ReleaseDC(0, screen);
    }

    [UnmanagedCallersOnly]
    private static nint WndProc(nint window, uint message, nint w, nint l)
    {
        try
        {
            if (s_instance?.Handle(window, message, w) is { } r) return r;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e); // an exception must not cross into native code
        }
        return DefWindowProcW(window, message, w, l);
    }

    private nint? Handle(nint window, uint message, nint w)
    {
        if (message == 0x312 && w == HotkeyId) { _hotkey?.Invoke(); return 0; }
        if (message == 0x21) return 3; // WM_MOUSEACTIVATE: MA_NOACTIVATE
        if (!_ids.TryGetValue(window, out int id)) return null;
        POINT p;
        GetCursorPos(&p);
        switch (message)
        {
            case 0x201: // WM_LBUTTONDOWN
                _pressed = id;
                _last = p;
                SetCapture(window);
                Pointer?.Invoke(new(PointerKind.Down, id, p.X, p.Y, 0, 0, true));
                return 0;
            case 0x200: // WM_MOUSEMOVE
                if (p.X != _last.X || p.Y != _last.Y)
                {
                    var (dx, dy) = (p.X - _last.X, p.Y - _last.Y);
                    if (_pressed == 0 && Math.Abs(dx) + Math.Abs(dy) > 60) (dx, dy) = (0, 0); // the cursor came from elsewhere
                    _last = p;
                    Pointer?.Invoke(new(PointerKind.Move, id, p.X, p.Y, dx, dy, _pressed == id));
                }
                return 0;
            case 0x202: // WM_LBUTTONUP
                if (_pressed == id)
                {
                    _pressed = 0;
                    ReleaseCapture();
                    Pointer?.Invoke(new(PointerKind.Up, id, p.X, p.Y, 0, 0, false));
                }
                return 0;
            case 0x204: // WM_RBUTTONDOWN
                return 0;
            case 0x205: // WM_RBUTTONUP
                Pointer?.Invoke(new(PointerKind.Secondary, id, p.X, p.Y, 0, 0, false));
                return 0;
            case 0x215: // WM_CAPTURECHANGED
                if (_pressed == id)
                {
                    _pressed = 0;
                    Pointer?.Invoke(new(PointerKind.Up, id, p.X, p.Y, 0, 0, false));
                }
                return 0;
        }
        return null;
    }

    // ---- desktop -----------------------------------------------------------------------------------------------------
    [ThreadStatic] private static List<ScreenInfo>? t_screens;
    [ThreadStatic] private static List<nint>? t_windows;

    public DesktopSnapshot Snapshot(bool active)
    {
        long now = Environment.TickCount64;
        t_screens = [];
        EnumDisplayMonitors(0, null, &OnMonitor, 0);
        var screens = t_screens;
        POINT p;
        GetCursorPos(&p);
        if (now - _lastQuiet > 1000)
        {
            _lastQuiet = now;
            int state;
            _quiet = SHQueryUserNotificationState(&state) != 0 ? QuietReason.None : state switch
            {
                1 => QuietReason.Locked,
                2 or 3 => QuietReason.Fullscreen,
                4 => QuietReason.Presentation,
                _ => QuietReason.None,
            };
        }
        var windows = new List<WindowInfo>();
        if (active)
        {
            if (now - _lastWindows > 250)
            {
                _lastWindows = now;
                t_windows = [];
                EnumWindows(&OnWindow, 0);
                _windows = t_windows;
            }
            foreach (var h in _windows)
                if (Rect(h) is { } r) windows.Add(new WindowInfo(h, r, IsZoomed(h) != 0));
        }
        // Windows tells only the time of the last input. Input without a cursor move or button counts as a key press;
        // the wheel also counts. Which key was pressed is never known.
        var input = new LASTINPUTINFO { cbSize = (uint)sizeof(LASTINPUTINFO) };
        double idle = 0;
        if (GetLastInputInfo(&input) != 0)
        {
            bool buttons = GetAsyncKeyState(1) < 0 || GetAsyncKeyState(2) < 0;
            if (input.dwTime != _lastInput && p.X == _inputCursor.X && p.Y == _inputCursor.Y && !buttons) _keys++;
            _lastInput = input.dwTime;
            idle = (uint)(Environment.TickCount - (int)input.dwTime) / 1000.0;
        }
        _inputCursor = p;
        return new DesktopSnapshot { Screens = screens, Windows = windows, CursorX = p.X, CursorY = p.Y, Quiet = _quiet, Caret = active ? Caret() : null, LocalTime = DateTime.Now,
            KeyPresses = _keys, IdleSeconds = idle };
    }

    [UnmanagedCallersOnly]
    private static int OnMonitor(nint monitor, nint dc, RECT* rect, nint data)
    {
        var m = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (GetMonitorInfoW(monitor, &m) != 0) t_screens!.Add(new ScreenInfo(m.rcMonitor.ToRect(), m.rcWork.ToRect()));
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int OnWindow(nint h, nint data)
    {
        if (IsWindowVisible(h) == 0 || IsIconic(h) != 0 || GetWindowTextLengthW(h) == 0) return 1;
        long ex = GetWindowLongPtrW(h, -20);
        if ((ex & 0x80) != 0 || (ex & 0x20) != 0 || (ex & 0x8000000) != 0) return 1; // tool, transparent, or no-activate window
        uint pid;
        GetWindowThreadProcessId(h, &pid);
        if (pid == Environment.ProcessId) return 1;
        int cloaked = 0;
        if (DwmGetWindowAttribute(h, 14, &cloaked, 4) == 0 && cloaked != 0) return 1; // another virtual desktop, suspended app
        char* name = stackalloc char[64];
        int n = GetClassNameW(h, name, 64);
        if (new string(name, 0, n) is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd") return 1;
        t_windows!.Add(h);
        return 1;
    }

    private static RectD? Rect(nint h)
    {
        RECT r;
        if (IsWindowVisible(h) == 0 || IsIconic(h) != 0) return null;
        if (DwmGetWindowAttribute(h, 9, &r, sizeof(RECT)) != 0 && GetWindowRect(h, &r) == 0) return null;
        return r.Right - r.Left < 60 || r.Bottom - r.Top < 40 ? null : r.ToRect();
    }

    private static RectD? Caret()
    {
        var g = new GUITHREADINFO { cbSize = (uint)sizeof(GUITHREADINFO) };
        if (GetGUIThreadInfo(0, &g) == 0 || g.hwndCaret == 0 || g.rcCaret.Bottom <= g.rcCaret.Top) return null;
        var p = new POINT { X = g.rcCaret.Left, Y = g.rcCaret.Top };
        if (ClientToScreen(g.hwndCaret, &p) == 0) return null;
        return new RectD(p.X, p.Y, p.X + Math.Max(1, g.rcCaret.Right - g.rcCaret.Left), p.Y + g.rcCaret.Bottom - g.rcCaret.Top);
    }

    // ---- hotkey and start ----------------------------------------------------------------------------------------------
    public bool SetHotkey(Hotkey? k, Action pressed)
    {
        UnregisterHotKey(_message, HotkeyId);
        _hotkey = pressed;
        if (k is null) return true;
        uint mods = 0x4000u /* no repeat */ | (k.Alt ? 1u : 0) | (k.Ctrl ? 2u : 0) | (k.Shift ? 4u : 0) | (k.Meta ? 8u : 0);
        uint key = k.Key.Length == 1 ? k.Key[0] : 0x70u + uint.Parse(k.Key.AsSpan(1)) - 1;
        return RegisterHotKey(_message, HotkeyId, mods, key) != 0;
    }

    public void SetAutoStart(bool enabled)
    {
        using var run = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
        if (enabled && Environment.ProcessPath is { } exe) run.SetValue("DeskCompanion", $"\"{exe}\"");
        else run.DeleteValue("DeskCompanion", false);
    }

    public void Dispose()
    {
        UnregisterHotKey(_message, HotkeyId);
        foreach (var s in _sprites.Values) DestroyWindow(s.Handle);
        _sprites.Clear();
        _ids.Clear();
        DestroyWindow(_message);
        s_instance = null;
    }

    // ---- native ----------------------------------------------------------------------------------------------------------
    private struct POINT { public int X, Y; }

    private struct RECT
    {
        public int Left, Top, Right, Bottom;
        public readonly RectD ToRect() => new(Left, Top, Right, Bottom);
    }

    private struct LASTINPUTINFO { public uint cbSize, dwTime; }
    private struct MONITORINFO { public uint cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    private struct GUITHREADINFO { public uint cbSize, flags; public nint hwndActive, hwndFocus, hwndCapture, hwndMenuOwner, hwndMoveSize, hwndCaret; public RECT rcCaret; }
    private struct BITMAPINFOHEADER { public uint biSize; public int biWidth, biHeight; public ushort biPlanes, biBitCount; public uint biCompression, biSizeImage; public int x, y; public uint used, important; }

    private struct WNDCLASSEXW
    {
        public uint cbSize, style;
        public delegate* unmanaged<nint, uint, nint, nint, nint> lpfnWndProc;
        public int cbClsExtra, cbWndExtra;
        public nint hInstance, hIcon, hCursor, hbrBackground;
        public char* lpszMenuName, lpszClassName;
        public nint hIconSm;
    }

    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)] private static partial nint GetModuleHandleW(string? name);
    [LibraryImport("user32")] private static partial ushort RegisterClassExW(WNDCLASSEXW* c);
    [LibraryImport("user32")] private static partial nint LoadCursorW(nint instance, nint id);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial nint CreateWindowExW(uint ex, string cls, string title, uint style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);
    [LibraryImport("user32")] private static partial int DestroyWindow(nint h);
    [LibraryImport("user32")] private static partial nint DefWindowProcW(nint h, uint m, nint w, nint l);
    [LibraryImport("user32")] private static partial int ShowWindow(nint h, int cmd);
    [LibraryImport("user32")] private static partial int SetWindowPos(nint h, nint after, int x, int y, int w, int hgt, uint flags);
    [LibraryImport("user32")] private static partial nint SetWindowLongPtrW(nint h, int i, nint v);
    [LibraryImport("user32")] private static partial nint GetWindowLongPtrW(nint h, int i);
    [LibraryImport("user32")] private static partial int UpdateLayeredWindow(nint h, nint dst, POINT* pos, POINT* size, nint src, POINT* srcPos, uint key, uint* blend, uint flags);
    [LibraryImport("user32")] private static partial nint GetDC(nint h);
    [LibraryImport("user32")] private static partial int ReleaseDC(nint h, nint dc);
    [LibraryImport("gdi32")] private static partial nint CreateCompatibleDC(nint dc);
    [LibraryImport("gdi32")] private static partial int DeleteDC(nint dc);
    [LibraryImport("gdi32")] private static partial nint CreateDIBSection(nint dc, BITMAPINFOHEADER* info, uint usage, void** bits, nint section, uint offset);
    [LibraryImport("gdi32")] private static partial nint SelectObject(nint dc, nint o);
    [LibraryImport("gdi32")] private static partial int DeleteObject(nint o);
    [LibraryImport("user32")] private static partial int GetCursorPos(POINT* p);
    [LibraryImport("user32")] private static partial int GetLastInputInfo(LASTINPUTINFO* i);
    [LibraryImport("user32")] private static partial short GetAsyncKeyState(int key);
    [LibraryImport("user32")] private static partial nint SetCapture(nint h);
    [LibraryImport("user32")] private static partial int ReleaseCapture();
    [LibraryImport("user32")] private static partial int EnumDisplayMonitors(nint dc, RECT* clip, delegate* unmanaged<nint, nint, RECT*, nint, int> f, nint data);
    [LibraryImport("user32")] private static partial int GetMonitorInfoW(nint m, MONITORINFO* i);
    [LibraryImport("user32")] private static partial int EnumWindows(delegate* unmanaged<nint, nint, int> f, nint data);
    [LibraryImport("user32")] private static partial int IsWindowVisible(nint h);
    [LibraryImport("user32")] private static partial int IsIconic(nint h);
    [LibraryImport("user32")] private static partial int IsZoomed(nint h);
    [LibraryImport("user32")] private static partial int GetWindowTextLengthW(nint h);
    [LibraryImport("user32")] private static partial int GetClassNameW(nint h, char* s, int n);
    [LibraryImport("user32")] private static partial uint GetWindowThreadProcessId(nint h, uint* pid);
    [LibraryImport("user32")] private static partial int GetWindowRect(nint h, RECT* r);
    [LibraryImport("dwmapi")] private static partial int DwmGetWindowAttribute(nint h, int attribute, void* v, int size);
    [LibraryImport("user32")] private static partial int GetGUIThreadInfo(uint thread, GUITHREADINFO* g);
    [LibraryImport("user32")] private static partial int ClientToScreen(nint h, POINT* p);
    [LibraryImport("shell32")] private static partial int SHQueryUserNotificationState(int* state);
    [LibraryImport("user32")] private static partial int RegisterHotKey(nint h, int id, uint mods, uint key);
    [LibraryImport("user32")] private static partial int UnregisterHotKey(nint h, int id);
}
