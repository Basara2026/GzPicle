using System.Runtime.InteropServices;

namespace GzPicle;

/// <summary>IDesktopWallpaper によるモニター別の壁紙設定。</summary>
public static class Wallpaper
{
    public record Monitor(int Number, string Id, int Width, int Height)
    {
        public override string ToString() => $"モニター{Number} ({Width}×{Height})";
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    // vtableの順序どおりに宣言する
    [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IDesktopWallpaper
    {
        void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorId, [MarshalAs(UnmanagedType.LPWStr)] string path);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string monitorId);
        [return: MarshalAs(UnmanagedType.LPWStr)] string GetMonitorDevicePathAt(uint index);
        uint GetMonitorDevicePathCount();
        RECT GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId);
        void SetBackgroundColor(uint color);
        uint GetBackgroundColor();
        void SetPosition(int position);
    }

    [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
    private class DesktopWallpaperClass { }

    public static List<Monitor> GetMonitors()
    {
        var list = new List<Monitor>();
        var api = (IDesktopWallpaper)new DesktopWallpaperClass();
        for (uint i = 0; i < api.GetMonitorDevicePathCount(); i++)
        {
            try
            {
                var id = api.GetMonitorDevicePathAt(i);
                var r = api.GetMonitorRECT(id);
                if (r.Right > r.Left && r.Bottom > r.Top)
                    list.Add(new Monitor(list.Count + 1, id, r.Right - r.Left, r.Bottom - r.Top));
            }
            catch (COMException) { } // 切断中のモニター
        }
        return list;
    }

    public static void Set(Monitor monitor, string path)
    {
        var api = (IDesktopWallpaper)new DesktopWallpaperClass();
        api.SetPosition(4); // DWPOS_FILL
        api.SetWallpaper(monitor.Id, path);
    }
}
