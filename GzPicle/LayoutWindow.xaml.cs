using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.IO.Path;

namespace GzPicle;

public partial class LayoutWindow : Window
{
    private const int MaxImages = 4;
    private static readonly int[] Divisions = [0, 2, 3, 4, 6, 8, 12, 16];
    private static readonly Brush[] Backgrounds = [Brushes.Black, Brushes.White, Brushes.Gray, Brushes.MidnightBlue];

    private readonly List<LayoutItem> _items = []; // 後ろほど前面
    private LayoutItem? _active;
    private Point _start;
    private Rect _startBounds;
    private bool _moving, _ready;
    private int _hx, _hy; // つかんだ位置。-1:左/上 1:右/下 両方0:本体
    private int _pending;

    private Wallpaper.Monitor Monitor => (Wallpaper.Monitor)Monitors.SelectedItem;
    private double W => Board.Width;
    private double H => Board.Height;

    public LayoutWindow(string? initialPath)
    {
        InitializeComponent();
        WindowPlacement.Track(this, "Layout");
        var s = App.Settings;
        var monitors = Wallpaper.GetMonitors();
        if (monitors.Count == 0)
            monitors.Add(new(1, "", 1920, 1080));
        foreach (var d in Divisions) Grids.Items.Add(d == 0 ? "なし" : $"{d}分割");
        foreach (var c in new[] { "黒", "白", "灰", "紺" }) Colors.Items.Add(c);
        Monitors.ItemsSource = monitors;
        Monitors.SelectedIndex = 0;
        Grids.SelectedIndex = Math.Max(0, Array.IndexOf(Divisions, s.GridDivision));
        Colors.SelectedIndex = Math.Clamp(s.BackgroundIndex, 0, Backgrounds.Length - 1);
        SnapBox.IsChecked = s.Snap;
        ColorButton.IsChecked = s.ShowColorPanel;
        OnColorPanel(this, null);
        _ready = true;
        OnMonitorChanged(this, null);
        OnOptionChanged(this, null);
        Frame.SizeChanged += (_, _) => Redraw();
        Loaded += (_, _) =>
        {
            Redraw();
            // 表示中の画像は画面全体に収まる大きさで中央に置く
            if (initialPath != null) _ = AddAsync([initialPath], null, true);
        };
        Closing += (_, _) => s.Snap = SnapBox.IsChecked == true;
    }

    // ---- 追加・削除 ----
    private void SelectFiles()
    {
        var dlg = ImageLoader.CreateDialog(true);
        dlg.Title = "背景に使う画像を選択(最大4つ)";
        if (dlg.ShowDialog(this) == true) _ = AddAsync(dlg.FileNames, null);
    }

    public void AddImage(string path) => _ = AddAsync([path], null, _items.Count + _pending == 0);

    private async Task AddAsync(string[] paths, Point? at, bool fill = false)
    {
        var room = MaxImages - _items.Count - _pending;
        if (paths.Length > room)
            MessageDialog.Show(this, $"配置できる画像は{MaxImages}つまでです。");
        foreach (var path in paths.Take(Math.Max(room, 0)))
        {
            _pending++;
            try
            {
                var item = new LayoutItem(await ImageLoader.LoadAsync(path));
                var b = item.Visible;
                var part = fill ? 1.0 : 0.5;
                var scale = Math.Min(W * part / b.PixelWidth, H * part / b.PixelHeight);
                double w = b.PixelWidth * scale, h = b.PixelHeight * scale;
                var n = _items.Count;
                // 指定がなければ4分割の位置へ順に置く
                var center = at ?? (fill ? new Point(W / 2, H / 2) : new Point(W * (n % 2 == 0 ? 0.25 : 0.75), H * (n < 2 ? 0.25 : 0.75)));
                item.Place(new Rect(center.X - w / 2, center.Y - h / 2, w, h));
                _items.Add(item);
                Surface.Children.Add(item.View);
                _active = item;
                App.Settings.LastFolder = Path.GetDirectoryName(path)!;
                Redraw();
            }
            catch (Exception ex)
            {
                MessageDialog.Show(this, $"{Path.GetFileName(path)} を読み込めませんでした。\n{ex.Message}");
            }
            finally { _pending--; }
        }
    }

    private void OnAdd(object sender, RoutedEventArgs e) => SelectFiles();

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
            _ = AddAsync(files.Where(File.Exists).ToArray(), e.GetPosition(Board));
    }

    private void OnRemove(object sender, RoutedEventArgs e)
    {
        if (_active == null) return;
        _items.Remove(_active);
        Surface.Children.Remove(_active.View);
        _active = _items.LastOrDefault();
        Redraw();
    }

    private void Reorder(bool front)
    {
        if (_active == null) return;
        _items.Remove(_active);
        Surface.Children.Remove(_active.View);
        var i = front ? _items.Count : 0;
        _items.Insert(i, _active);
        Surface.Children.Insert(i, _active.View);
    }

    private void OnFront(object sender, RoutedEventArgs e) => Reorder(true);
    private void OnBack(object sender, RoutedEventArgs e) => Reorder(false);

    private void OnCrop(object sender, RoutedEventArgs e)
    {
        if (_active == null) return;
        var dlg = new CropWindow(_active.AdjustedOriginal, _active.Crop) { Owner = this };
        if (dlg.ShowDialog() == true) _active.SetCrop(dlg.Result);
        Redraw();
    }

    // ---- 設定 ----
    private void OnMonitorChanged(object sender, SelectionChangedEventArgs? e)
    {
        if (!_ready) return;
        var (oldW, oldH) = (W, H);
        Board.Width = Surface.Width = Overlay.Width = Monitor.Width;
        Board.Height = Surface.Height = Overlay.Height = Monitor.Height;
        if (oldW > 0 && oldH > 0) // 別解像度へは相対位置を保つ
        {
            var k = Math.Min(W / oldW, H / oldH);
            foreach (var it in _items)
                it.Place(new Rect(it.Bounds.X * W / oldW, it.Bounds.Y * H / oldH, it.Bounds.Width * k, it.Bounds.Height * k));
        }
    }

    private void OnBoardSize(object sender, SizeChangedEventArgs e) => Redraw();

    private void OnOptionChanged(object sender, SelectionChangedEventArgs? e)
    {
        if (!_ready || Grids.SelectedIndex < 0 || Colors.SelectedIndex < 0) return;
        App.Settings.GridDivision = Divisions[Grids.SelectedIndex];
        App.Settings.BackgroundIndex = Colors.SelectedIndex;
        Board.Background = Backgrounds[Colors.SelectedIndex];
        Redraw();
    }

    // ---- 色調整 ----
    private LayoutItem? _colorItem; // スライダーに値を表示している画像
    private bool _syncing;

    private void OnColorPanel(object sender, RoutedEventArgs? e)
    {
        var show = ColorButton.IsChecked == true;
        App.Settings.ShowColorPanel = show;
        ColorPanel.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SyncColorPanel()
    {
        ColorControls.IsEnabled = _active != null;
        if (_colorItem == _active) return;
        _colorItem = _active;
        SetSliders(_active?.Hue ?? 0, _active?.Temperature ?? 0, _active?.Brightness ?? 0);
    }

    private void SetSliders(double hue, double temperature, double brightness)
    {
        _syncing = true;
        (HueSlider.Value, TemperatureSlider.Value, BrightnessSlider.Value) = (hue, temperature, brightness);
        _syncing = false;
        ShowValues();
    }

    private void ShowValues()
    {
        HueText.Text = HueSlider.Value.ToString("+0;-0;0");
        TemperatureText.Text = TemperatureSlider.Value.ToString("+0;-0;0");
        BrightnessText.Text = BrightnessSlider.Value.ToString("+0;-0;0");
    }

    private void OnColorChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_syncing || !_ready) return;
        ShowValues();
        _active?.SetColor(HueSlider.Value, TemperatureSlider.Value, BrightnessSlider.Value);
    }

    private void OnSliderDoubleClick(object sender, MouseButtonEventArgs e)
    {
        ((Slider)sender).Value = 0;
        e.Handled = true;
    }

    private void OnColorReset(object sender, RoutedEventArgs e)
    {
        SetSliders(0, 0, 0);
        _active?.SetColor(0, 0, 0);
    }

    // ---- 補助線と枠 ----
    /// <summary>画面上の1ピクセルがボード上で何単位か。</summary>
    private double Unit
    {
        get
        {
            if (!Board.IsLoaded || W <= 0) return 1;
            var shown = Board.TransformToAncestor(Frame).TransformBounds(new Rect(0, 0, W, H)).Width;
            return shown > 0 ? W / shown : 1;
        }
    }

    private void Redraw()
    {
        if (!_ready) return;
        SyncColorPanel();
        Overlay.Children.Clear();
        var u = Unit;
        var n = App.Settings.GridDivision;
        for (var i = 1; i < n; i++)
        {
            AddLine(W * i / n, 0, W * i / n, H, u);
            AddLine(0, H * i / n, W, H * i / n, u);
        }
        if (_active == null) return;
        var r = _active.Bounds;
        AddBox(r, Brushes.YellowGreen, null, 3 * u);
        foreach (var c in new[] { r.TopLeft, r.TopRight, r.BottomLeft, r.BottomRight })
            AddBox(new Rect(c.X - 5 * u, c.Y - 5 * u, 10 * u, 10 * u), Brushes.YellowGreen, Brushes.YellowGreen, u);
    }

    private void AddLine(double x1, double y1, double x2, double y2, double u) =>
        Overlay.Children.Add(new Line
        {
            X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, StrokeThickness = u,
            Stroke = new SolidColorBrush(Color.FromArgb(150, 128, 160, 192)), StrokeDashArray = [6, 4]
        });

    private void AddBox(Rect r, Brush stroke, Brush? fill, double thickness)
    {
        var box = new Rectangle { Width = r.Width, Height = r.Height, Stroke = stroke, Fill = fill, StrokeThickness = thickness };
        Canvas.SetLeft(box, r.X);
        Canvas.SetTop(box, r.Y);
        Overlay.Children.Add(box);
    }

    // ---- 吸着 ----
    private bool SnapEnabled => SnapBox.IsChecked == true && !Keyboard.Modifiers.HasFlag(ModifierKeys.Alt);

    private IEnumerable<double> Targets(bool horizontal)
    {
        var size = horizontal ? W : H;
        var n = Math.Max(App.Settings.GridDivision, 1);
        for (var i = 0; i <= n; i++) yield return size * i / n;
        foreach (var it in _items.Where(x => x != _active))
        {
            yield return horizontal ? it.Bounds.Left : it.Bounds.Top;
            yield return horizontal ? it.Bounds.Right : it.Bounds.Bottom;
        }
    }

    /// <summary>edges のどれかが吸着先に近ければ、その補正量を返す。</summary>
    private double? SnapDelta(bool horizontal, params double[] edges)
    {
        double? best = null;
        var limit = 10 * Unit;
        foreach (var t in Targets(horizontal))
            foreach (var edge in edges)
                if (Math.Abs(t - edge) <= limit && (best == null || Math.Abs(t - edge) < Math.Abs(best.Value)))
                    best = t - edge;
        return best;
    }

    // ---- マウス・キー ----
    /// <summary>ポインタ下の画像と、つかめる辺・角を返す。アクティブな画像の角と辺を優先する。</summary>
    private (LayoutItem? Item, int X, int Y) Hit(Point p)
    {
        if (_active != null && Edges(_active.Bounds, p) is var (ax, ay) && (ax != 0 || ay != 0))
            return (_active, ax, ay);
        var t = 8 * Unit;
        var item = _items.LastOrDefault(i => Rect.Inflate(i.Bounds, t, t).Contains(p));
        if (item == null) return (null, 0, 0);
        var (x, y) = Edges(item.Bounds, p);
        return (item, x, y);
    }

    private (int X, int Y) Edges(Rect r, Point p)
    {
        // 角は辺より少し広めに判定する
        double corner = 12 * Unit, edge = 8 * Unit;
        int Side(double v, double min, double max, double t) =>
            Math.Abs(v - min) <= t ? -1 : Math.Abs(v - max) <= t ? 1 : 0;

        int cx = Side(p.X, r.Left, r.Right, corner), cy = Side(p.Y, r.Top, r.Bottom, corner);
        if (cx != 0 && cy != 0) return (cx, cy);
        if (p.Y >= r.Top && p.Y <= r.Bottom && Side(p.X, r.Left, r.Right, edge) is var x && x != 0) return (x, 0);
        if (p.X >= r.Left && p.X <= r.Right && Side(p.Y, r.Top, r.Bottom, edge) is var y && y != 0) return (0, y);
        return (0, 0);
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        var p = e.GetPosition(Board);
        (_active, _hx, _hy) = Hit(p);
        if (_active != null) Reorder(true);
        Redraw();
        Keyboard.ClearFocus();
        if (_active == null) return;
        if (e.ClickCount == 2) { OnCrop(this, e); return; }
        _start = p;
        _startBounds = _active.Bounds;
        _moving = true;
        Board.CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(Board);
        if (!_moving || _active == null)
        {
            var (item, x, y) = Hit(p);
            Board.Cursor = item == null ? null
                : x != 0 && y != 0 ? (x == y ? Cursors.SizeNWSE : Cursors.SizeNESW)
                : x != 0 ? Cursors.SizeWE
                : y != 0 ? Cursors.SizeNS
                : Cursors.SizeAll;
            return;
        }
        var r = _startBounds;
        var d = p - _start;
        if (_hx == 0 && _hy == 0)
        {
            r.Offset(d);
            if (SnapEnabled)
                r.Offset(SnapDelta(true, r.Left, r.Right) ?? 0, SnapDelta(false, r.Top, r.Bottom) ?? 0);
        }
        else
        {
            // 縦横比を保つ。角は対角を固定、辺は反対側の辺の中央を固定
            var aspect = r.Width / r.Height;
            double ax = _hx < 0 ? r.Right : r.Left, ay = _hy < 0 ? r.Bottom : r.Top;
            var fromX = r.Width + _hx * d.X;
            var fromY = (r.Height + _hy * d.Y) * aspect;
            var w = _hy == 0 ? fromX : _hx == 0 ? fromY : Math.Max(fromX, fromY);
            if (SnapEnabled)
            {
                if (_hx != 0 && SnapDelta(true, ax + _hx * w) is { } dx) w += _hx * dx;
                else if (_hy != 0 && SnapDelta(false, ay + _hy * w / aspect) is { } dy) w += _hy * dy * aspect;
            }
            w = Math.Max(w, 40);
            var h = w / aspect;
            var left = _hx == 0 ? r.X + (r.Width - w) / 2 : _hx < 0 ? ax - w : ax;
            var top = _hy == 0 ? r.Y + (r.Height - h) / 2 : _hy < 0 ? ay - h : ay;
            r = new Rect(left, top, w, h);
        }
        _active.Place(r);
        Redraw();
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        _moving = false;
        Board.ReleaseMouseCapture();
    }

    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        var p = e.GetPosition(Board);
        var item = _items.LastOrDefault(i => i.Bounds.Contains(p));
        if (item == null || _moving) return;
        _active = item;
        var r = item.Bounds;
        var k = Math.Pow(1.08, e.Delta / 120.0);
        k = Math.Clamp(r.Width * k, 40, W * 5) / r.Width;
        item.Place(new Rect(p.X - (p.X - r.X) * k, p.Y - (p.Y - r.Y) * k, r.Width * k, r.Height * k));
        Redraw();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (_active == null || Keyboard.FocusedElement is ComboBox or ComboBoxItem) return;
        if (Keyboard.FocusedElement is Slider && e.Key != Key.Delete) return;
        var step = Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) ? 10 : 1;
        var r = _active.Bounds;
        switch (e.Key)
        {
            case Key.Delete: OnRemove(this, e); e.Handled = true; return;
            case Key.Left: r.X -= step; break;
            case Key.Right: r.X += step; break;
            case Key.Up: r.Y -= step; break;
            case Key.Down: r.Y += step; break;
            default: return;
        }
        _active.Place(r);
        Redraw();
        e.Handled = true;
    }

    // ---- 壁紙の書き出しと設定 ----
    private void OnApply(object sender, RoutedEventArgs e)
    {
        if (_items.Count == 0 || _pending > 0) return;
        var monitor = Monitor;
        if (monitor.Id == "") return;
        if (!MessageDialog.Show(this, $"{monitor} の背景に設定します。", true))
            return;

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Board.Background, null, new Rect(0, 0, W, H));
            foreach (var it in _items) dc.DrawImage(it.Rendered, it.Bounds);
        }
        var target = new RenderTargetBitmap(monitor.Width, monitor.Height, 96, 96, PixelFormats.Pbgra32);
        target.Render(visual);

        var folder = Path.Combine(AppContext.BaseDirectory, "wallpaper");
        Directory.CreateDirectory(folder);
        // 同じ名前だとWindowsが更新しないことがあるので毎回変える
        var file = Path.Combine(folder, $"monitor{monitor.Number}_{DateTime.Now:yyyyMMddHHmmssfff}.png");
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using (var fs = File.Create(file)) encoder.Save(fs);
        Wallpaper.Set(monitor, file);

        foreach (var old in Directory.GetFiles(folder, $"monitor{monitor.Number}_*.png").Where(f => f != file))
        {
            try { File.Delete(old); }
            catch (IOException) { }
        }
        foreach (var it in _items) it.Bake();
        MessageDialog.Show(this, "背景に設定しました。");
    }
}
