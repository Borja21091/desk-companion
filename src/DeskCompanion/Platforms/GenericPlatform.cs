using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using DeskCompanion.Core.World;

namespace DeskCompanion.Platforms;

/// <summary>For development on Linux only: plain Avalonia windows, no window tops, no hotkey. Not a supported platform.</summary>
public sealed class GenericPlatform : IPlatform
{
    private readonly Dictionary<int, (Window Window, Image Image)> _sprites = [];
    private readonly Window _probe = new();
    private PixelPoint _cursor;
    private int _pressed;

    public event Action<PointerInput>? Pointer;

    public DesktopSnapshot Snapshot(bool active) => new()
    {
        Screens = [.. _probe.Screens.All.Select(s => new ScreenInfo(Rect(s.Bounds), Rect(s.WorkingArea)))],
        CursorX = _cursor.X, CursorY = _cursor.Y, LocalTime = DateTime.Now,
    };

    private static RectD Rect(PixelRect r) => new(r.X, r.Y, r.Right, r.Bottom);

    public void Show(IReadOnlyList<SpriteView> sprites, bool clickThrough)
    {
        foreach (var id in _sprites.Keys.Where(k => sprites.All(s => s.Id != k)).ToList())
        {
            _sprites[id].Window.Close();
            _sprites.Remove(id);
        }
        foreach (var v in sprites)
        {
            if (!_sprites.TryGetValue(v.Id, out var s))
            {
                s.Image = new Image { Stretch = Stretch.None };
                s.Window = new Window
                {
                    WindowDecorations = WindowDecorations.None, ShowInTaskbar = false, ShowActivated = false, Topmost = true, CanResize = false, Content = s.Image,
                    Background = Brushes.Transparent, TransparencyLevelHint = [WindowTransparencyLevel.Transparent], SizeToContent = SizeToContent.WidthAndHeight,
                };
                int id = v.Id;
                void Input(PointerKind k, PointerEventArgs e)
                {
                    var p = s.Window.PointToScreen(e.GetPosition(s.Window));
                    var (dx, dy) = (p.X - _cursor.X, p.Y - _cursor.Y);
                    _cursor = p;
                    Pointer?.Invoke(new(k, id, p.X, p.Y, dx, dy, _pressed == id));
                }
                s.Window.PointerPressed += (_, e) => { _pressed = id; Input(PointerKind.Down, e); };
                s.Window.PointerMoved += (_, e) => Input(PointerKind.Move, e);
                s.Window.PointerReleased += (_, e) =>
                {
                    _pressed = 0;
                    Input(e.InitialPressMouseButton == MouseButton.Right ? PointerKind.Secondary : PointerKind.Up, e);
                };
                _sprites[id] = s;
                s.Window.Show();
            }
            s.Image.Source = Bitmaps.From(v.Image);
            s.Window.Position = new PixelPoint(v.Left, v.Top);
        }
    }

    public bool SetHotkey(Hotkey? hotkey, Action pressed) => true;
    public void SetAutoStart(bool enabled) { }

    public void Dispose()
    {
        foreach (var s in _sprites.Values) s.Window.Close();
        _probe.Close();
    }
}
