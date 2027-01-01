using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GzPicle;

public partial class CropWindow : Window
{
    private readonly Rect _full;
    private Rect _rect, _startRect;
    private Point _start;
    private bool _dragging, _left, _right, _top, _bottom, _move;

    public Int32Rect Result { get; private set; }

    public CropWindow(BitmapSource source, Int32Rect crop)
    {
        InitializeComponent();
        WindowPlacement.Track(this, "Crop");
        _full = new Rect(0, 0, source.PixelWidth, source.PixelHeight);
        _rect = new Rect(crop.X, crop.Y, crop.Width, crop.Height);
        Picture.Source = source;
        Area.Width = source.PixelWidth;
        Area.Height = source.PixelHeight;
        Frame.SizeChanged += (_, _) => Draw();
        Loaded += (_, _) => Draw();
    }

    private double Unit =>
        Area.IsLoaded ? _full.Width / Math.Max(1, Area.TransformToAncestor(Frame).TransformBounds(_full).Width) : 1;

    private void Draw()
    {
        Shade.Data = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(_full), new RectangleGeometry(_rect));
        Box.Width = _rect.Width;
        Box.Height = _rect.Height;
        Box.StrokeThickness = 3 * Unit;
        Canvas.SetLeft(Box, _rect.X);
        Canvas.SetTop(Box, _rect.Y);
    }

    private Point Clamp(Point p) => new(Math.Clamp(p.X, 0, _full.Width), Math.Clamp(p.Y, 0, _full.Height));

    /// <summary>その位置でできる操作(つかむ辺、または移動)を調べる。</summary>
    private (bool Left, bool Right, bool Top, bool Bottom, bool Move) Hit(Point p)
    {
        var t = 12 * Unit;
        var near = Rect.Inflate(_rect, t, t).Contains(p);
        var left = near && Math.Abs(p.X - _rect.Left) <= t;
        var right = near && !left && Math.Abs(p.X - _rect.Right) <= t;
        var top = near && Math.Abs(p.Y - _rect.Top) <= t;
        var bottom = near && !top && Math.Abs(p.Y - _rect.Bottom) <= t;
        // 枠の内側は移動。全体選択中と枠の外は新しい範囲を作る
        var move = !(left || right || top || bottom) && _rect.Contains(p) && _rect != _full;
        return (left, right, top, bottom, move);
    }

    private void UpdateCursor(Point p)
    {
        var h = Hit(p);
        Area.Cursor =
            (h.Left && h.Top) || (h.Right && h.Bottom) ? Cursors.SizeNWSE :
            (h.Right && h.Top) || (h.Left && h.Bottom) ? Cursors.SizeNESW :
            h.Left || h.Right ? Cursors.SizeWE :
            h.Top || h.Bottom ? Cursors.SizeNS :
            h.Move ? Cursors.SizeAll : Cursors.Cross;
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(Area);
        (_left, _right, _top, _bottom, _move) = Hit(p);
        _start = Clamp(p);
        _startRect = _rect;
        _dragging = true;
        Area.CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (!_dragging) { UpdateCursor(e.GetPosition(Area)); return; }
        var p = Clamp(e.GetPosition(Area));
        var r = _startRect;
        if (_move)
        {
            r.X = Math.Clamp(r.X + p.X - _start.X, 0, _full.Width - r.Width);
            r.Y = Math.Clamp(r.Y + p.Y - _start.Y, 0, _full.Height - r.Height);
        }
        else if (_left || _right || _top || _bottom)
        {
            double l = _left ? p.X : r.Left, rt = _right ? p.X : r.Right;
            double t = _top ? p.Y : r.Top, b = _bottom ? p.Y : r.Bottom;
            r = new Rect(new Point(l, t), new Point(rt, b));
        }
        else r = new Rect(_start, p);
        _rect = r;
        Draw();
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        _dragging = false;
        Area.ReleaseMouseCapture();
        if (_rect.Width < 4 || _rect.Height < 4) { _rect = _startRect; Draw(); }
    }

    private void OnReset(object sender, RoutedEventArgs e) { _rect = _full; Draw(); }

    private void OnOk(object sender, RoutedEventArgs e)
    {
        int x = (int)Math.Round(_rect.X), y = (int)Math.Round(_rect.Y);
        x = Math.Min(x, (int)_full.Width - 1);
        y = Math.Min(y, (int)_full.Height - 1);
        var w = Math.Clamp((int)Math.Round(_rect.Width), 1, (int)_full.Width - x);
        var h = Math.Clamp((int)Math.Round(_rect.Height), 1, (int)_full.Height - y);
        Result = new Int32Rect(x, y, w, h);
        DialogResult = true;
    }
}
