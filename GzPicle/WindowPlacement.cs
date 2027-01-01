using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GzPicle;

/// <summary>ウィンドウの位置・サイズ・最大化状態を設定ファイルに記憶する。</summary>
public static class WindowPlacement
{
    public record Saved(int Left, int Top, int Right, int Bottom, bool Maximized);

    [StructLayout(LayoutKind.Sequential)]
    private struct Data
    {
        public int Length, Flags, ShowCmd;
        public int MinX, MinY, MaxX, MaxY;
        public int Left, Top, Right, Bottom;
    }

    [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref Data data);
    [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref Data data);

    public static void Track(Window window, string key, Func<bool>? canSave = null)
    {
        window.SourceInitialized += (_, _) => Restore(window, key);
        window.Closing += (_, _) =>
        {
            if (canSave?.Invoke() ?? true) Save(window, key);
        };
    }

    private static void Restore(Window window, string key)
    {
        if (!App.Settings.Windows.TryGetValue(key, out var s)) return;
        window.WindowStartupLocation = WindowStartupLocation.Manual;
        var data = new Data
        {
            Length = Marshal.SizeOf<Data>(),
            ShowCmd = 0, // 表示はWPFに任せる
            MinX = -1, MinY = -1, MaxX = -1, MaxY = -1,
            Left = s.Left, Top = s.Top, Right = s.Right, Bottom = s.Bottom
        };
        var hwnd = new WindowInteropHelper(window).Handle;
        // 拡大率の違うモニターへ移すと大きさが変わるので2回設定する
        SetWindowPlacement(hwnd, ref data);
        SetWindowPlacement(hwnd, ref data);
        if (s.Maximized) window.WindowState = WindowState.Maximized;
    }

    public static void Save(Window window, string key)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var data = new Data { Length = Marshal.SizeOf<Data>() };
        if (hwnd == IntPtr.Zero || !GetWindowPlacement(hwnd, ref data)) return;
        // 3:最大化 / Flags 2:最小化前が最大化
        var maximized = data.ShowCmd == 3 || (data.ShowCmd == 2 && (data.Flags & 2) != 0);
        App.Settings.Windows[key] = new Saved(data.Left, data.Top, data.Right, data.Bottom, maximized);
    }
}
