using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ImageMagick;
using Microsoft.Win32;

namespace GzPicle;

/// <summary>Windows標準コーデック(WIC)で読み込み、読めない形式は Magick.NET で読み込む。</summary>
public static class ImageLoader
{
    // WICだと埋め込みプレビューだけになる形式や、WIC非対応の形式
    private static readonly string[] MagickFirst =
        [".psd", ".psb", ".tga", ".svg", ".cr2", ".cr3", ".nef", ".arw", ".dng", ".orf", ".rw2", ".raf", ".pef", ".srw"];

    private static readonly string[] WicExtensions =
        [".jpg", ".jpeg", ".jfif", ".png", ".bmp", ".dib", ".gif", ".tif", ".tiff", ".ico", ".webp",
         ".heic", ".heif", ".avif", ".jxl", ".jxr", ".wdp", ".hdp", ".dds"];

    private static readonly string[] OtherExtensions = [".qoi", ".exr", ".hdr", ".jp2", ".j2k", ".pcx", ".ppm", ".pgm", ".pbm"];

    private static readonly HashSet<string> Extensions =
        new(WicExtensions.Concat(MagickFirst).Concat(OtherExtensions), StringComparer.OrdinalIgnoreCase);

    public static bool IsSupported(string path) => Extensions.Contains(Path.GetExtension(path));

    public static OpenFileDialog CreateDialog(bool multi) => new()
    {
        Multiselect = multi,
        InitialDirectory = App.Settings.LastFolder,
        Filter = "画像ファイル|" + string.Join(";", Extensions.Select(e => "*" + e)) + "|すべてのファイル|*.*"
    };

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int StrCmpLogicalW(string a, string b);

    /// <summary>同じフォルダの画像をエクスプローラーと同じ名前順で返す。</summary>
    public static List<string> FilesInFolder(string path)
    {
        var list = Directory.EnumerateFiles(Path.GetDirectoryName(path)!).Where(IsSupported).ToList();
        list.Sort(StrCmpLogicalW);
        return list;
    }

    public static Task<BitmapSource> LoadAsync(string path) => Task.Run(() => Load(path));

    private static BitmapSource Load(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (!MagickFirst.Contains(ext))
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                return Decode(fs);
            }
            catch (Exception ex) when (ex is NotSupportedException or FileFormatException or COMException or ArgumentException or OverflowException) { }
        }

        var settings = new MagickReadSettings();
        if (ext == ".svg")
        {
            settings.Density = new Density(192);
            settings.BackgroundColor = MagickColors.Transparent;
        }
        using var image = new MagickImage(path, settings);
        image.AutoOrient();
        image.Format = MagickFormat.Png;
        using var ms = new MemoryStream(image.ToByteArray());
        return Decode(ms);
    }

    private static BitmapSource Decode(Stream stream)
    {
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        // ICOは最大サイズを使う
        BitmapFrame frame = decoder is IconBitmapDecoder
            ? decoder.Frames.OrderByDescending(f => f.PixelWidth).First()
            : decoder.Frames[0];

        BitmapSource result = frame;
        var orientation = Orientation(decoder, frame);
        if (orientation is >= 2 and <= 8)
        {
            var t = new TransformGroup();
            if (orientation is 3) t.Children.Add(new RotateTransform(180));
            if (orientation is 5 or 6) t.Children.Add(new RotateTransform(90));
            if (orientation is 7 or 8) t.Children.Add(new RotateTransform(270));
            if (orientation is 2 or 5 or 7) t.Children.Add(new ScaleTransform(-1, 1));
            if (orientation is 4) t.Children.Add(new ScaleTransform(1, -1));
            result = new TransformedBitmap(frame, t);
        }
        return Detach(result);
    }

    /// <summary>
    /// デコーダーから切り離した画像にする。BitmapFrame は Freeze しても読み込んだスレッドに
    /// 依存する部分が残り、UIスレッドでトリミングすると例外になる。
    /// </summary>
    private static BitmapSource Detach(BitmapSource source)
    {
        var converted = new FormatConvertedBitmap(source, PixelFormats.Pbgra32, null, 0);
        int width = converted.PixelWidth, height = converted.PixelHeight;
        var stride = checked(width * 4);
        var pixels = new byte[checked(stride * height)];
        converted.CopyPixels(pixels, stride, 0);
        var copy = BitmapSource.Create(width, height, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        copy.Freeze();
        return copy;
    }

    private static int Orientation(BitmapDecoder decoder, BitmapFrame frame)
    {
        var query = decoder switch
        {
            JpegBitmapDecoder => "/app1/ifd/{ushort=274}",
            TiffBitmapDecoder => "/ifd/{ushort=274}",
            _ => null
        };
        try
        {
            if (query != null && frame.Metadata is BitmapMetadata m && m.GetQuery(query) is ushort v) return v;
        }
        catch (Exception ex) when (ex is NotSupportedException or COMException or ArgumentException) { }
        return 1;
    }
}
