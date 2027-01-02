using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GzPicle;

/// <summary>レイアウト上の1枚。座標はモニターの画素単位。トリミングは元画像を保持したまま行う。</summary>
public class LayoutItem
{
    public BitmapSource Original { get; private set; }
    public Int32Rect Crop { get; private set; }
    public BitmapSource Visible { get; private set; }
    public Rect Bounds { get; private set; }
    public double Hue { get; private set; }
    public double Temperature { get; private set; }
    public double Brightness { get; private set; }
    private bool Adjusted => Hue != 0 || Temperature != 0 || Brightness != 0;
    private BitmapSource? _preview;

    /// <summary>壁紙の書き出しに使う、色調整済みの画像(元の解像度)。</summary>
    public BitmapSource Rendered => Adjusted ? ColorAdjust.Apply(Visible, Hue, Temperature, Brightness) : Visible;

    /// <summary>トリミング画面に表示する、色調整済みの元画像全体。</summary>
    public BitmapSource AdjustedOriginal => Adjusted ? ColorAdjust.Apply(Original, Hue, Temperature, Brightness) : Original;

    public void SetColor(double hue, double temperature, double brightness)
    {
        (Hue, Temperature, Brightness) = (hue, temperature, brightness);
        Refresh();
    }

    private void Refresh() => View.Source = Adjusted
        ? ColorAdjust.Apply(_preview ??= ColorAdjust.Shrink(Visible, 2048), Hue, Temperature, Brightness)
        : Visible;

    public Image View { get; } = new() { Stretch = Stretch.Fill };

    public LayoutItem(BitmapSource source)
    {
        Original = Visible = source;
        Crop = new Int32Rect(0, 0, source.PixelWidth, source.PixelHeight);
        View.Source = source;
        RenderOptions.SetBitmapScalingMode(View, BitmapScalingMode.HighQuality);
    }

    public void Place(Rect r)
    {
        Bounds = r;
        View.Width = r.Width;
        View.Height = r.Height;
        Canvas.SetLeft(View, r.X);
        Canvas.SetTop(View, r.Y);
    }

    public void SetCrop(Int32Rect crop)
    {
        // 表示倍率と中心を保ったまま切り抜き範囲を差し替える
        var scale = Bounds.Width / Crop.Width;
        var center = new Point(Bounds.X + Bounds.Width / 2, Bounds.Y + Bounds.Height / 2);
        Crop = crop;
        Visible = new CroppedBitmap(Original, crop);
        Visible.Freeze();
        _preview = null;
        Refresh();
        double w = crop.Width * scale, h = crop.Height * scale;
        Place(new Rect(center.X - w / 2, center.Y - h / 2, w, h));
    }

    /// <summary>背景に設定した後はトリミングを確定する。</summary>
    public void Bake()
    {
        Original = Visible;
        Crop = new Int32Rect(0, 0, Original.PixelWidth, Original.PixelHeight);
    }
}
