using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GzPicle;

/// <summary>色合い(色相)・色温度・明るさの調整。入力は Pbgra32(乗算済みアルファ)。</summary>
public static class ColorAdjust
{
    /// <param name="hue">色相の回転角 -180～180</param>
    /// <param name="temperature">色温度 -100(青み)～100(赤み)</param>
    /// <param name="brightness">明るさ -100～100</param>
    public static BitmapSource Apply(BitmapSource source, double hue, double temperature, double brightness)
    {
        if (source.Format != PixelFormats.Pbgra32)
            source = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        int width = source.PixelWidth, height = source.PixelHeight, stride = checked(width * 4);
        var pixels = new byte[checked(stride * height)];
        source.CopyPixels(pixels, stride, 0);

        var (sin, cos) = Math.SinCos(hue * Math.PI / 180);
        double rr = .213 + cos * .787 - sin * .213, rg = .715 - cos * .715 - sin * .715, rb = .072 - cos * .072 + sin * .928;
        double gr = .213 - cos * .213 + sin * .143, gg = .715 + cos * .285 + sin * .140, gb = .072 - cos * .072 - sin * .283;
        double br = .213 - cos * .213 - sin * .787, bg = .715 - cos * .715 + sin * .715, bb = .072 + cos * .928 + sin * .072;
        double red = 1 + temperature / 100 * .3, blue = 1 - temperature / 100 * .3;
        var offset = brightness / 100 * 128 / 255;

        Parallel.For(0, height, y =>
        {
            for (int i = y * stride, end = i + stride; i < end; i += 4)
            {
                double b = pixels[i], g = pixels[i + 1], r = pixels[i + 2], a = pixels[i + 3];
                // 明るさの加算量は透明度に合わせる
                var add = offset * a;
                pixels[i] = (byte)Math.Clamp((br * r + bg * g + bb * b) * blue + add + .5, 0, a);
                pixels[i + 1] = (byte)Math.Clamp(gr * r + gg * g + gb * b + add + .5, 0, a);
                pixels[i + 2] = (byte)Math.Clamp((rr * r + rg * g + rb * b) * red + add + .5, 0, a);
            }
        });

        var result = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    /// <summary>スライダー操作を軽くするための縮小版を作る。</summary>
    public static BitmapSource Shrink(BitmapSource source, int maxSize)
    {
        var scale = (double)maxSize / Math.Max(source.PixelWidth, source.PixelHeight);
        if (scale >= 1) return source;
        var small = new CachedBitmap(new TransformedBitmap(source, new ScaleTransform(scale, scale)),
            BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        small.Freeze();
        return small;
    }
}
