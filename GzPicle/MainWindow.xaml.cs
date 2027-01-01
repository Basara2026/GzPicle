using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GzPicle;

public partial class MainWindow : Window
{
    private List<string> _files = [];
    private int _index = -1;
    private int _loadToken;
    private int _wheel;
    private double _scale = 1, _tx, _ty;
    private bool _fitted = true;
    private Point? _drag;
    private bool _fullScreen;
    private WindowState _previousState;
    private LayoutWindow? _layout;

    private string? CurrentPath => _index >= 0 && _index < _files.Count ? _files[_index] : null;

    public MainWindow(string? path)
    {
        InitializeComponent();
        // 全画面中は、全画面にする直前に保存した位置を残す
        WindowPlacement.Track(this, "Main", () => !_fullScreen);
        SystemMenu.AddAbout(this);
        var menu = (ContextMenu)Resources["NormalMenu"];
        View.ContextMenu = menu;
        var openWith = (MenuItem)menu.Items[4];
        var delete = (MenuItem)menu.Items[6];
        View.ContextMenuOpening += (_, _) =>
        {
            // 表示中のファイルに合わせてサブメニューを作り直す
            var file = CurrentPath is { } p && File.Exists(p) ? p : null;
            openWith.IsEnabled = delete.IsEnabled = file != null;
            openWith.Items.Clear();
            if (file != null) OpenWith.Populate(openWith, file, this);
        };
        Closed += (_, _) => Application.Current.Shutdown();
        if (path != null) Loaded += (_, _) => Open(path);
    }

    private void Open(string path)
    {
        path = Path.GetFullPath(path);
        if (!File.Exists(path)) return;
        _files = ImageLoader.FilesInFolder(path);
        _index = _files.FindIndex(f => string.Equals(f, path, StringComparison.OrdinalIgnoreCase));
        if (_index < 0) { _files.Insert(0, path); _index = 0; }
        App.Settings.LastFolder = Path.GetDirectoryName(path)!;
        _ = ShowCurrentAsync();
        _ = ApplyExplorerOrderAsync(path, _files);
    }

    /// <summary>まず名前順で表示し、エクスプローラーの並び順が取れたら差し替える。</summary>
    private async Task ApplyExplorerOrderAsync(string path, List<string> nameOrder)
    {
        var ordered = await ExplorerOrder.GetAsync(path);
        // 取得中に別の画像を開いた場合は使わない
        if (ordered == null || _files != nameOrder || CurrentPath is not { } current) return;
        var index = ordered.FindIndex(f => string.Equals(f, current, StringComparison.OrdinalIgnoreCase));
        if (index < 0) return;
        _files = ordered;
        _index = index;
        UpdateLabel(current);
    }

    private string UpdateLabel(string path)
    {
        var label = $"{Path.GetFileName(path)}  ({_index + 1}/{_files.Count})";
        Title = $"{label} - GzPicle";
        Info.Text = Picture.Source is BitmapSource b ? $"{label}  {b.PixelWidth}×{b.PixelHeight}" : label;
        return label;
    }

    private async Task ShowCurrentAsync()
    {
        if (CurrentPath is not { } path) return;
        var token = ++_loadToken;
        UpdateLabel(path);
        try
        {
            var image = await ImageLoader.LoadAsync(path);
            if (token != _loadToken) return;
            Picture.Source = image;
            Picture.Width = image.PixelWidth;
            Picture.Height = image.PixelHeight;
            Message.Text = "";
            UpdateLabel(path);
            Fit();
        }
        catch (Exception ex)
        {
            if (token != _loadToken) return;
            Picture.Source = null;
            UpdateLabel(path);
            Message.Text = "読み込めませんでした\n" + ex.Message;
        }
    }

    private void Step(int delta)
    {
        if (_files.Count == 0) return;
        _index = (_index + delta + _files.Count) % _files.Count;
        _ = ShowCurrentAsync();
    }

    // ---- 表示倍率と位置 ----
    private double OneToOne => 1.0 / VisualTreeHelper.GetDpi(this).DpiScaleX;

    private double FitScale(BitmapSource b) =>
        Math.Min(OneToOne, Math.Min(View.ActualWidth / b.PixelWidth, View.ActualHeight / b.PixelHeight));

    private void Fit()
    {
        if (Picture.Source is not BitmapSource b) return;
        _fitted = true;
        _scale = FitScale(b);
        _tx = (View.ActualWidth - b.PixelWidth * _scale) / 2;
        _ty = (View.ActualHeight - b.PixelHeight * _scale) / 2;
        Apply();
    }

    private void ZoomAt(Point p, double newScale)
    {
        if (Picture.Source is not BitmapSource b) return;
        newScale = Math.Clamp(newScale, Math.Min(FitScale(b), 0.05), 40);
        // ポインタ下の画素が動かないように平行移動量を決める
        _tx = p.X - (p.X - _tx) * newScale / _scale;
        _ty = p.Y - (p.Y - _ty) * newScale / _scale;
        _scale = newScale;
        _fitted = false;
        Apply();
    }

    private void Apply()
    {
        if (Picture.Source is BitmapSource b)
        {
            // 画像を画面外に見失わないようにする
            const double keep = 40;
            double w = b.PixelWidth * _scale, h = b.PixelHeight * _scale;
            _tx = Math.Clamp(_tx, Math.Min(keep - w, 0), Math.Max(View.ActualWidth - keep, 0));
            _ty = Math.Clamp(_ty, Math.Min(keep - h, 0), Math.Max(View.ActualHeight - keep, 0));
        }
        Picture.RenderTransform = new MatrixTransform(_scale, 0, 0, _scale, _tx, _ty);
    }

    private void OnViewSize(object sender, SizeChangedEventArgs e) { if (_fitted) Fit(); else Apply(); }

    // ---- マウス ----
    private void OnWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ZoomAt(e.GetPosition(View), _scale * Math.Pow(1.2, e.Delta / 120.0));
            return;
        }
        // 高精度ホイール・タッチパッドは1ノッチ分たまってから移動
        _wheel += e.Delta;
        if (Math.Abs(_wheel) < 120) return;
        Step(_wheel > 0 ? -1 : 1);
        _wheel = 0;
    }

    private void OnDown(object sender, MouseButtonEventArgs e)
    {
        if (Picture.Source is not BitmapSource b) return;
        if (e.ClickCount == 2)
        {
            _drag = null;
            View.ReleaseMouseCapture();
            if (_fitted) ZoomAt(e.GetPosition(View), Math.Max(FitScale(b) * 2.5, OneToOne));
            else Fit();
            return;
        }
        _drag = e.GetPosition(View);
        View.CaptureMouse();
    }

    private void OnMove(object sender, MouseEventArgs e)
    {
        if (_drag is not { } last || _fitted) return;
        var p = e.GetPosition(View);
        _tx += p.X - last.X;
        _ty += p.Y - last.Y;
        _drag = p;
        Apply();
    }

    private void OnUp(object sender, MouseButtonEventArgs e)
    {
        _drag = null;
        View.ReleaseMouseCapture();
    }

    // ---- コマンド ----
    private void OnOpen(object sender, RoutedEventArgs e)
    {
        var dlg = ImageLoader.CreateDialog(false);
        if (dlg.ShowDialog(this) == true) Open(dlg.FileName);
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] { Length: > 0 } f) Open(f[0]);
    }

    private void OnPrev(object sender, RoutedEventArgs e) => Step(-1);
    private void OnNext(object sender, RoutedEventArgs e) => Step(1);
    private void OnFullScreen(object sender, RoutedEventArgs e) => ToggleFullScreen();

    private void ToggleFullScreen()
    {
        _fullScreen = !_fullScreen;
        View.ContextMenu = (ContextMenu)Resources[_fullScreen ? "FullScreenMenu" : "NormalMenu"];
        if (_fullScreen)
        {
            WindowPlacement.Save(this, "Main");
            _previousState = WindowState;
            Bar.Visibility = Visibility.Collapsed;
            WindowState = WindowState.Normal;
            WindowStyle = WindowStyle.None;
            WindowState = WindowState.Maximized;
        }
        else
        {
            Bar.Visibility = Visibility.Visible;
            WindowStyle = WindowStyle.SingleBorderWindow;
            WindowState = _previousState;
        }
    }

    private void OnLayout(object sender, RoutedEventArgs e)
    {
        if (_layout != null)
        {
            // 開いているレイアウトには、今の画像を追加する
            if (_layout.WindowState == WindowState.Minimized) SystemCommands.RestoreWindow(_layout);
            _layout.Activate();
            if (CurrentPath is { } path) _layout.AddImage(path);
            return;
        }
        _layout = new LayoutWindow(CurrentPath);
        _layout.Closed += (_, _) => _layout = null;
        _layout.Show();
    }

    private void OnSlideshow(object sender, RoutedEventArgs e) => StartSlideshow();

    private void StartSlideshow()
    {
        if (CurrentPath == null) { OnOpen(this, new RoutedEventArgs()); }
        if (CurrentPath == null) return;
        var show = new SlideshowWindow(_files, _index) { Owner = this };
        show.ShowDialog();
        _index = show.Index;
        _ = ShowCurrentAsync();
    }

    private void OnDelete(object sender, RoutedEventArgs e)
    {
        if (CurrentPath is not { } path) return;
        if (!RecycleBin.Send(new WindowInteropHelper(this).Handle, path))
        {
            if (File.Exists(path)) MessageDialog.Show(this, "ごみ箱に入れられませんでした。");
            return;
        }
        // 別のリストにすることで、取得中の並び順は使われなくなる
        _files = _files.Where(f => f != path).ToList();
        if (_files.Count > 0)
        {
            _index %= _files.Count;
            _ = ShowCurrentAsync();
            return;
        }
        _index = -1;
        _loadToken++;
        Picture.Source = null;
        Info.Text = "";
        Title = "GzPicle";
        Message.Text = "画像をドロップするか「開く」を押してください";
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        var center = new Point(View.ActualWidth / 2, View.ActualHeight / 2);
        switch (e.Key)
        {
            case Key.Left: Step(-1); break;
            case Key.Right: Step(1); break;
            case Key.Add or Key.OemPlus: ZoomAt(center, _scale * 1.2); break;
            case Key.Subtract or Key.OemMinus: ZoomAt(center, _scale / 1.2); break;
            case Key.D0 or Key.NumPad0: Fit(); break;
            case Key.F11: ToggleFullScreen(); break;
            case Key.Escape when _fullScreen: ToggleFullScreen(); break;
            case Key.F5: StartSlideshow(); break;
            case Key.O when Keyboard.Modifiers == ModifierKeys.Control: OnOpen(this, new RoutedEventArgs()); break;
            default: return;
        }
        e.Handled = true;
    }
}
