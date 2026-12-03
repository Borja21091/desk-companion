using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using DeskCompanion.Core.Sprites;
using DeskCompanion.Core.World;

namespace DeskCompanion.Platforms;

/// <summary>
/// macOS: one transparent, non-activating NSPanel per sprite. A panel ignores the mouse unless the cursor is over an opaque
/// pixel, so clicks elsewhere reach the app below. The mouse is read by polling; no accessibility or screen-recording
/// permission is needed. Units are points with the origin at the top left of the main screen.
/// </summary>
[SupportedOSPlatform("macos")]
public sealed unsafe class MacPlatform : IPlatform
{
    private sealed class Sprite
    {
        public nint Panel, Layer;
        public SpriteView View;
        public PixelImage? Image;
        public bool Ignores;
    }

    private static MacPlatform? s_instance;
    private readonly Dictionary<int, Sprite> _sprites = [];
    private readonly nint _colourSpace = CGColorSpaceCreateDeviceRGB();
    private readonly nint _keyNumber = CFString("kCGWindowNumber"), _keyPid = CFString("kCGWindowOwnerPID"), _keyLayer = CFString("kCGWindowLayer"),
        _keyAlpha = CFString("kCGWindowAlpha"), _keyBounds = CFString("kCGWindowBounds"), _keyLocked = CFString("CGSSessionScreenIsLocked");
    private readonly nint _nearest = CFString("nearest");
    private nint _hotkeyRef, _hotkeyHandler;
    private Action? _hotkey;
    private int _pressed;
    private CGPoint _last;
    private uint _downCount, _rightCount;
    private long _lastWindows, _lastQuiet;
    private List<WindowInfo> _windows = [];
    private List<ScreenInfo> _screens = [];
    private QuietReason _quiet;
    private bool _locked;

    public event Action<PointerInput>? Pointer;

    public MacPlatform()
    {
        s_instance = this;
        _downCount = CGEventSourceCounterForEventType(0, 1);
        _rightCount = CGEventSourceCounterForEventType(0, 3);
    }

    // ---- sprites ---------------------------------------------------------------------------------------------------
    public void Show(IReadOnlyList<SpriteView> sprites, bool clickThrough)
    {
        nint pool = objc_autoreleasePoolPush();
        foreach (var id in _sprites.Keys.Where(k => sprites.All(s => s.Id != k)).ToList())
        {
            Close(_sprites[id]);
            _sprites.Remove(id);
            if (_pressed == id) _pressed = 0;
        }
        double height = CGDisplayBounds(CGMainDisplayID()).H;
        nint transaction = Class("CATransaction");
        Send(transaction, "begin");
        SendBool(transaction, "setDisableActions:", true);
        foreach (var v in sprites)
        {
            var rect = new CGRect { X = v.Left, Y = height - v.Top - v.Image.Height, W = v.Image.Width, H = v.Image.Height };
            bool isNew = !_sprites.TryGetValue(v.Id, out var s);
            if (isNew) _sprites[v.Id] = s = Create(rect);
            if (isNew || s!.View.Left != v.Left || s.View.Top != v.Top || s.View.Image.Height != v.Image.Height || s.View.Image.Width != v.Image.Width)
                SendRectBool(s!.Panel, "setFrame:display:", rect, true);
            if (!ReferenceEquals(s!.Image, v.Image))
            {
                nint image = MakeImage(v.Image);
                SendPtr(s.Layer, "setContents:", image);
                CGImageRelease(image);
                s.Image = v.Image;
            }
            s.View = v;
            if (isNew) Send(s.Panel, "orderFrontRegardless");
        }
        Send(transaction, "commit");
        Mouse(clickThrough);
        objc_autoreleasePoolPop(pool);
    }

    private Sprite Create(CGRect rect)
    {
        nint panel = SendInit(Send(Class("NSPanel"), "alloc"), "initWithContentRect:styleMask:backing:defer:", rect, 128 /* non-activating */, 2, false);
        SendBool(panel, "setReleasedWhenClosed:", false);
        SendBool(panel, "setOpaque:", false);
        SendPtr(panel, "setBackgroundColor:", Send(Class("NSColor"), "clearColor"));
        SendBool(panel, "setHasShadow:", false);
        SendBool(panel, "setHidesOnDeactivate:", false);
        SendBool(panel, "setIgnoresMouseEvents:", true);
        SendPtr(panel, "setLevel:", 25);              // NSStatusWindowLevel, above the Dock
        SendPtr(panel, "setCollectionBehavior:", 1 | 16 | 64); // all spaces, stationary, not in the window cycle
        nint view = Send(panel, "contentView");
        SendBool(view, "setWantsLayer:", true);
        nint layer = Send(view, "layer");
        SendPtr(layer, "setMagnificationFilter:", _nearest);
        return new Sprite { Panel = panel, Layer = layer, Ignores = true };
    }

    private static void Close(Sprite s)
    {
        Send(s.Panel, "orderOut:", 0);
        Send(s.Panel, "close");
        Send(s.Panel, "release");
    }

    private nint MakeImage(PixelImage im)
    {
        nint data;
        fixed (uint* p = im.Pixels) data = CFDataCreate(0, (byte*)p, im.Pixels.Length * 4);
        nint provider = CGDataProviderCreateWithCFData(data);
        nint image = CGImageCreate((nuint)im.Width, (nuint)im.Height, 8, 32, (nuint)im.Width * 4, _colourSpace, 2 | 2 << 12 /* premultiplied ARGB, little endian */, provider, 0, false, 0);
        CGDataProviderRelease(provider);
        CFRelease(data);
        return image;
    }

    private void Mouse(bool clickThrough)
    {
        var p = Cursor();
        bool down = CGEventSourceButtonState(0, 0);
        uint count = CGEventSourceCounterForEventType(0, 1 /* left mouse down */);
        bool clicked = count != _downCount;
        _downCount = count;
        uint right = CGEventSourceCounterForEventType(0, 3 /* right mouse down */);
        bool rightClicked = right != _rightCount;
        _rightCount = right;
        int over = 0;
        foreach (var (id, s) in _sprites.OrderBy(q => q.Key)) // the companion has the lowest id and is checked first
        {
            bool hit = !clickThrough && s.View.Interactive && s.View.Image.AlphaAt((int)(p.X - s.View.Left), (int)(p.Y - s.View.Top)) > 40;
            if (hit && over == 0) over = id;
            bool ignore = !(hit || _pressed == id);
            if (ignore != s.Ignores)
            {
                s.Ignores = ignore;
                SendBool(s.Panel, "setIgnoresMouseEvents:", ignore);
            }
        }
        double dx = p.X - _last.X, dy = p.Y - _last.Y;
        _last = p;
        if (_pressed != 0)
        {
            int id = _pressed;
            if (dx != 0 || dy != 0) Pointer?.Invoke(new(PointerKind.Move, id, p.X, p.Y, dx, dy, true));
            if (!down)
            {
                _pressed = 0;
                Pointer?.Invoke(new(PointerKind.Up, id, p.X, p.Y, 0, 0, false));
            }
        }
        else if (over != 0)
        {
            if (rightClicked) Pointer?.Invoke(new(PointerKind.Secondary, over, p.X, p.Y, 0, 0, false));
            else if (clicked)
            {
                Pointer?.Invoke(new(PointerKind.Down, over, p.X, p.Y, 0, 0, true));
                if (down) _pressed = over;
                else Pointer?.Invoke(new(PointerKind.Up, over, p.X, p.Y, 0, 0, false)); // a click shorter than one tick
            }
            else if (!down && (dx != 0 || dy != 0) && Math.Abs(dx) + Math.Abs(dy) < 120) Pointer?.Invoke(new(PointerKind.Move, over, p.X, p.Y, dx, dy, false));
        }
    }

    private static CGPoint Cursor()
    {
        nint e = CGEventCreate(0);
        var p = CGEventGetLocation(e);
        CFRelease(e);
        return p;
    }

    // ---- desktop -----------------------------------------------------------------------------------------------------
    public DesktopSnapshot Snapshot(bool active)
    {
        nint pool = objc_autoreleasePoolPush();
        long now = Environment.TickCount64;
        if (now - _lastQuiet > 1000 || _screens.Count == 0)
        {
            _lastQuiet = now;
            _screens = Screens();
            _locked = IsLocked();
            if (!active) ReadWindows(); // for the fullscreen check
        }
        if (active && now - _lastWindows > 60)
        {
            _lastWindows = now;
            ReadWindows();
        }
        var p = Cursor();
        objc_autoreleasePoolPop(pool);
        // Counts and times only; no key is read, and no permission is asked for.
        return new DesktopSnapshot { Screens = _screens, Windows = active ? _windows : [], CursorX = p.X, CursorY = p.Y, Quiet = _locked ? QuietReason.Locked : _quiet, LocalTime = DateTime.Now,
            KeyPresses = CGEventSourceCounterForEventType(0, 10 /* key down */), IdleSeconds = CGEventSourceSecondsSinceLastEventType(0, uint.MaxValue /* any input */) };
    }

    private static List<ScreenInfo> Screens()
    {
        var list = new List<ScreenInfo>();
        double height = CGDisplayBounds(CGMainDisplayID()).H;
        nint screens = Send(Class("NSScreen"), "screens");
        long n = Send(screens, "count");
        for (long i = 0; i < n; i++)
        {
            nint s = SendPtr(screens, "objectAtIndex:", (nint)i);
            list.Add(new ScreenInfo(Flip(GetRect(s, "frame"), height), Flip(GetRect(s, "visibleFrame"), height)));
        }
        return list;
    }

    private static RectD Flip(CGRect r, double height) => new(r.X, height - r.Y - r.H, r.X + r.W, height - r.Y);

    private void ReadWindows()
    {
        var list = new List<WindowInfo>();
        var quiet = QuietReason.None;
        nint array = CGWindowListCopyWindowInfo(1 | 16 /* on screen, no desktop elements */, 0);
        if (array == 0) return;
        long n = CFArrayGetCount(array);
        for (long i = 0; i < n; i++)
        {
            nint d = CFArrayGetValueAtIndex(array, (nint)i);
            if (Number(d, _keyLayer) != 0 || Number(d, _keyPid) == Environment.ProcessId || NumberD(d, _keyAlpha) < .05) continue;
            nint b = CFDictionaryGetValue(d, _keyBounds);
            CGRect r;
            if (b == 0 || !CGRectMakeWithDictionaryRepresentation(b, &r) || r.W < 60 || r.H < 40) continue;
            var rect = new RectD(r.X, r.Y, r.X + r.W, r.Y + r.H);
            bool fills = _screens.Any(s => rect.Left <= s.Bounds.Left && rect.Top <= s.Bounds.Top && rect.Right >= s.Bounds.Right && rect.Bottom >= s.Bounds.Bottom);
            if (fills) quiet = QuietReason.Fullscreen;
            bool maximised = _screens.Any(s => rect.Left <= s.WorkArea.Left && rect.Top <= s.WorkArea.Top && rect.Right >= s.WorkArea.Right && rect.Bottom >= s.WorkArea.Bottom);
            list.Add(new WindowInfo(Number(d, _keyNumber), rect, maximised));
        }
        CFRelease(array);
        (_windows, _quiet) = (list, quiet);
    }

    private bool IsLocked()
    {
        nint d = CGSessionCopyCurrentDictionary();
        if (d == 0) return false;
        nint v = CFDictionaryGetValue(d, _keyLocked);
        bool locked = v != 0 && CFBooleanGetValue(v);
        CFRelease(d);
        return locked;
    }

    private static long Number(nint dictionary, nint key)
    {
        long v = 0;
        nint n = CFDictionaryGetValue(dictionary, key);
        if (n != 0) CFNumberGetValue(n, 4, &v);
        return v;
    }

    private static double NumberD(nint dictionary, nint key)
    {
        double v = 1;
        nint n = CFDictionaryGetValue(dictionary, key);
        if (n != 0) CFNumberGetValue(n, 13, &v);
        return v;
    }

    // ---- hotkey and start ----------------------------------------------------------------------------------------------
    private static readonly Dictionary<string, uint> KeyCodes = new()
    {
        ["A"] = 0, ["S"] = 1, ["D"] = 2, ["F"] = 3, ["H"] = 4, ["G"] = 5, ["Z"] = 6, ["X"] = 7, ["C"] = 8, ["V"] = 9, ["B"] = 11, ["Q"] = 12, ["W"] = 13, ["E"] = 14, ["R"] = 15, ["Y"] = 16, ["T"] = 17,
        ["1"] = 18, ["2"] = 19, ["3"] = 20, ["4"] = 21, ["6"] = 22, ["5"] = 23, ["9"] = 25, ["7"] = 26, ["8"] = 28, ["0"] = 29, ["O"] = 31, ["U"] = 32, ["I"] = 34, ["P"] = 35, ["L"] = 37, ["J"] = 38, ["K"] = 40,
        ["N"] = 45, ["M"] = 46, ["F1"] = 122, ["F2"] = 120, ["F3"] = 99, ["F4"] = 118, ["F5"] = 96, ["F6"] = 97, ["F7"] = 98, ["F8"] = 100, ["F9"] = 101, ["F10"] = 109, ["F11"] = 103, ["F12"] = 111,
    };

    public bool SetHotkey(Hotkey? k, Action pressed)
    {
        _hotkey = pressed;
        if (_hotkeyRef != 0) UnregisterEventHotKey(_hotkeyRef);
        _hotkeyRef = 0;
        if (k is null) return true;
        if (_hotkeyHandler == 0)
        {
            var spec = new EventTypeSpec { Class = 0x6b657962 /* 'keyb' */, Kind = 5 };
            nint handler;
            InstallEventHandler(GetApplicationEventTarget(), &OnHotkey, 1, &spec, 0, &handler);
            _hotkeyHandler = handler;
        }
        uint mods = (k.Meta ? 0x100u : 0) | (k.Shift ? 0x200u : 0) | (k.Alt ? 0x800u : 0) | (k.Ctrl ? 0x1000u : 0);
        nint reference;
        int status = RegisterEventHotKey(KeyCodes[k.Key], mods, new EventHotKeyID { Signature = 0x44436d70, Id = 1 }, GetApplicationEventTarget(), 0, &reference);
        if (status == 0) _hotkeyRef = reference;
        return status == 0;
    }

    [UnmanagedCallersOnly]
    private static int OnHotkey(nint next, nint e, nint data)
    {
        try { s_instance?._hotkey?.Invoke(); }
        catch (Exception x) { Console.Error.WriteLine(x); }
        return 0;
    }

    public void SetAutoStart(bool enabled)
    {
        string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library", "LaunchAgents");
        string file = Path.Combine(dir, "local.deskcompanion.plist");
        if (!enabled) { File.Delete(file); return; }
        if (Environment.ProcessPath is not { } exe) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(file, $"""
            <?xml version="1.0" encoding="UTF-8"?>
            <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
            <plist version="1.0"><dict>
              <key>Label</key><string>local.deskcompanion</string>
              <key>ProgramArguments</key><array><string>{System.Security.SecurityElement.Escape(exe)}</string></array>
              <key>RunAtLoad</key><true/>
              <key>ProcessType</key><string>Interactive</string>
            </dict></plist>
            """);
    }

    public void Dispose()
    {
        if (_hotkeyRef != 0) UnregisterEventHotKey(_hotkeyRef);
        foreach (var s in _sprites.Values) Close(s);
        _sprites.Clear();
        s_instance = null;
    }

    // ---- native ----------------------------------------------------------------------------------------------------------
    private const string ObjC = "/usr/lib/libobjc.A.dylib", CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation",
        CG = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics", Carbon = "/System/Library/Frameworks/Carbon.framework/Carbon";

#pragma warning disable CS0649 // filled by native code
    private struct CGPoint { public double X, Y; }
#pragma warning restore CS0649
    private struct CGRect { public double X, Y, W, H; }
    private struct EventTypeSpec { public uint Class, Kind; }
    private struct EventHotKeyID { public uint Signature, Id; }

    private static readonly Dictionary<string, nint> Selectors = [], Classes = [];
    private static nint Sel(string s) => Selectors.TryGetValue(s, out var v) ? v : Selectors[s] = sel_registerName(s);
    private static nint Class(string s) => Classes.TryGetValue(s, out var v) ? v : Classes[s] = objc_getClass(s);
    private static nint CFString(string s) => CFStringCreateWithCString(0, s, 0x08000100);

    private static nint Send(nint o, string sel) => MsgSend(o, Sel(sel));
    private static nint Send(nint o, string sel, nint a) => MsgSend(o, Sel(sel), a);
    private static nint SendPtr(nint o, string sel, nint a) => MsgSend(o, Sel(sel), a);
    private static void SendBool(nint o, string sel, bool a) => MsgSendBool(o, Sel(sel), a);
    private static void SendRectBool(nint o, string sel, CGRect r, bool a) => MsgSendRectBool(o, Sel(sel), r, a);
    private static nint SendInit(nint o, string sel, CGRect r, nuint style, nuint backing, bool defer) => MsgSendInit(o, Sel(sel), r, style, backing, defer);

    private static CGRect GetRect(nint o, string sel)
    {
        if (RuntimeInformation.ProcessArchitecture == Architecture.Arm64) return MsgSendRect(o, Sel(sel));
        CGRect r;
        MsgSendStret(&r, o, Sel(sel)); // Intel returns large structs through a pointer
        return r;
    }

    [DllImport(ObjC)] private static extern nint objc_getClass(string name);
    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC)] private static extern nint objc_autoreleasePoolPush();
    [DllImport(ObjC)] private static extern void objc_autoreleasePoolPop(nint pool);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint MsgSend(nint o, nint sel);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint MsgSend(nint o, nint sel, nint a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void MsgSendBool(nint o, nint sel, [MarshalAs(UnmanagedType.I1)] bool a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void MsgSendRectBool(nint o, nint sel, CGRect r, [MarshalAs(UnmanagedType.I1)] bool a);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint MsgSendInit(nint o, nint sel, CGRect r, nuint style, nuint backing, [MarshalAs(UnmanagedType.I1)] bool defer);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern CGRect MsgSendRect(nint o, nint sel);
    [DllImport(ObjC, EntryPoint = "objc_msgSend_stret")] private static extern void MsgSendStret(CGRect* r, nint o, nint sel);
    [DllImport(CF)] private static extern nint CFStringCreateWithCString(nint allocator, string s, uint encoding);
    [DllImport(CF)] private static extern nint CFDataCreate(nint allocator, byte* bytes, nint length);
    [DllImport(CF)] private static extern void CFRelease(nint o);
    [DllImport(CF)] private static extern nint CFArrayGetCount(nint a);
    [DllImport(CF)] private static extern nint CFArrayGetValueAtIndex(nint a, nint i);
    [DllImport(CF)] private static extern nint CFDictionaryGetValue(nint d, nint k);
    [DllImport(CF)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CFNumberGetValue(nint n, nint type, void* v);
    [DllImport(CF)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CFBooleanGetValue(nint b);
    [DllImport(CG)] private static extern nint CGColorSpaceCreateDeviceRGB();
    [DllImport(CG)] private static extern nint CGDataProviderCreateWithCFData(nint d);
    [DllImport(CG)] private static extern void CGDataProviderRelease(nint p);
    [DllImport(CG)] private static extern nint CGImageCreate(nuint w, nuint h, nuint bpc, nuint bpp, nuint stride, nint space, uint info, nint provider, nint decode, [MarshalAs(UnmanagedType.I1)] bool interpolate, int intent);
    [DllImport(CG)] private static extern void CGImageRelease(nint i);
    [DllImport(CG)] private static extern uint CGMainDisplayID();
    [DllImport(CG)] private static extern CGRect CGDisplayBounds(uint d);
    [DllImport(CG)] private static extern nint CGEventCreate(nint source);
    [DllImport(CG)] private static extern CGPoint CGEventGetLocation(nint e);
    [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGEventSourceButtonState(int state, uint button);
    [DllImport(CG)] private static extern uint CGEventSourceCounterForEventType(int state, uint type);
    [DllImport(CG)] private static extern double CGEventSourceSecondsSinceLastEventType(int state, uint type);
    [DllImport(CG)] private static extern nint CGWindowListCopyWindowInfo(uint option, uint relativeTo);
    [DllImport(CG)] [return: MarshalAs(UnmanagedType.I1)] private static extern bool CGRectMakeWithDictionaryRepresentation(nint d, CGRect* r);
    [DllImport(CG)] private static extern nint CGSessionCopyCurrentDictionary();
    [DllImport(Carbon)] private static extern nint GetApplicationEventTarget();
    [DllImport(Carbon)] private static extern int InstallEventHandler(nint target, delegate* unmanaged<nint, nint, nint, int> f, nuint n, EventTypeSpec* types, nint data, nint* handler);
    [DllImport(Carbon)] private static extern int RegisterEventHotKey(uint code, uint mods, EventHotKeyID id, nint target, uint options, nint* reference);
    [DllImport(Carbon)] private static extern int UnregisterEventHotKey(nint reference);
}
