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
        View.Source = Visible;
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
