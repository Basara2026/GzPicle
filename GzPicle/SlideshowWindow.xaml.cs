using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace GzPicle;

public partial class SlideshowWindow : Window
{
    [DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);

    private readonly List<string> _files;
    private readonly DispatcherTimer _next = new();
    private readonly DispatcherTimer _hide = new() { Interval = TimeSpan.FromSeconds(3) };
    private Image _front, _back;
    private bool _paused;
    private int _token, _failed;
    private Point _lastMouse;

    public int Index { get; private set; }

    public SlideshowWindow(List<string> files, int index)
    {
        InitializeComponent();
        _files = files;
        Index = index;
        _front = LayerA;
        _back = LayerB;
        KenBurns.IsChecked = App.Settings.SlideKenBurns;
        Seconds.ValueChanged += (_, _) => UpdateSpeed();
        Seconds.Value = App.Settings.SlideSeconds;
        UpdateSpeed();
        _next.Tick += (_, _) => Step(1);
        _hide.Tick += (_, _) => { Controls.Visibility = Visibility.Collapsed; Cursor = Cursors.None; _hide.Stop(); };
        Loaded += (_, _) =>
        {
            SetThreadExecutionState(0x80000003); // 表示中はスリープ・画面オフを防ぐ
            _hide.Start();
            _ = ShowAsync();
        };
        Closed += (_, _) =>
        {
            _next.Stop();
            _hide.Stop();
            _token++;
            SetThreadExecutionState(0x80000000);
        };
    }

    private void UpdateSpeed()
    {
        App.Settings.SlideSeconds = Seconds.Value;
        SecondsText.Text = $"{Seconds.Value:0}秒";
        _next.Interval = TimeSpan.FromSeconds(Seconds.Value);
    }

    private void Step(int delta)
    {
        _next.Stop();
        Index = (Index + delta + _files.Count) % _files.Count;
        _ = ShowAsync();
    }

    private async Task ShowAsync()
    {
        var token = ++_token;
        try
        {
            var image = await ImageLoader.LoadAsync(_files[Index]);
            if (token != _token) return;
            _failed = 0;

            (_front, _back) = (_back, _front);
            _front.Source = image;
            Panel.SetZIndex(_front, 1);
            Panel.SetZIndex(_back, 0);
            var fade = TimeSpan.FromSeconds(0.6);
            _front.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, fade));
            _back.BeginAnimation(OpacityProperty, new DoubleAnimation(_back.Opacity, 0, fade));
            Animate();
        }
        catch (Exception)
        {
            if (token != _token) return;
            // 読めないファイルは飛ばす。全部失敗したら終了
            if (++_failed >= _files.Count) Close();
            else Step(1);
            return;
        }
        if (!_paused) _next.Start();
    }

    private void Animate()
    {
        if (KenBurns.IsChecked != true) { _front.RenderTransform = Transform.Identity; return; }
        var random = Random.Shared;
        var scale = new ScaleTransform();
        _front.RenderTransformOrigin = new Point(0.2 + random.NextDouble() * 0.6, 0.2 + random.NextDouble() * 0.6);
        _front.RenderTransform = scale;
        double small = 1.0 + random.NextDouble() * 0.1, big = small + 0.15 + random.NextDouble() * 0.3;
        var zoomIn = random.Next(2) == 0;
        var animation = new DoubleAnimation(zoomIn ? small : big, zoomIn ? big : small, TimeSpan.FromSeconds(Seconds.Value + 0.8));
        scale.BeginAnimation(ScaleTransform.ScaleXProperty, animation);
        scale.BeginAnimation(ScaleTransform.ScaleYProperty, animation);
    }

    private void TogglePause()
    {
        _paused = !_paused;
        PauseButton.Content = _paused ? "再開" : "一時停止";
        if (_paused)
        {
            _next.Stop();
            if (_front.RenderTransform is ScaleTransform s && !s.IsFrozen)
            {
                double x = s.ScaleX, y = s.ScaleY;
                s.BeginAnimation(ScaleTransform.ScaleXProperty, null);
                s.BeginAnimation(ScaleTransform.ScaleYProperty, null);
                (s.ScaleX, s.ScaleY) = (x, y);
            }
        }
        else
        {
            Animate();
            _next.Start();
        }
    }

    private void OnModeChanged(object sender, RoutedEventArgs e)
    {
        App.Settings.SlideKenBurns = KenBurns.IsChecked == true;
        Animate();
    }

    private void OnPause(object sender, RoutedEventArgs e) => TogglePause();
    private void OnExit(object sender, RoutedEventArgs e) => Close();

    // メニュー表示中はマウスカーソルを消さない
    private void OnMenuOpened(object sender, RoutedEventArgs e)
    {
        _hide.Stop();
        Cursor = null;
    }

    private void OnMenuClosed(object sender, RoutedEventArgs e)
    {
        if (IsLoaded) _hide.Start();
    }

    private void OnMouseMoved(object sender, MouseEventArgs e)
    {
        var p = e.GetPosition(this);
        if ((p - _lastMouse).Length < 3) return;
        _lastMouse = p;
        Controls.Visibility = Visibility.Visible;
        Cursor = null;
        _hide.Stop();
        if (!Controls.IsMouseOver) _hide.Start();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape: Close(); break;
            case Key.Space: TogglePause(); break;
            case Key.Left: Step(-1); break;
            case Key.Right: Step(1); break;
            case Key.Up: Seconds.Value -= 1; break;   // 速く
            case Key.Down: Seconds.Value += 1; break; // 遅く
            case Key.M:
                KenBurns.IsChecked = KenBurns.IsChecked != true;
                OnModeChanged(this, e);
                break;
        }
    }
}
