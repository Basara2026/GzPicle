using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace GzPicle;

/// <summary>タイトルバーの右クリックメニューの先頭に項目を追加する。</summary>
public static class SystemMenu
{
    private const int WM_SYSCOMMAND = 0x0112;
    private const uint MF_BYPOSITION = 0x400, MF_SEPARATOR = 0x800;
    private const int AboutId = 0x1000; // 標準の項目(0xF000以降)と重ならない値

    [DllImport("user32.dll")]
    private static extern IntPtr GetSystemMenu(IntPtr hwnd, bool revert);

    [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "InsertMenuW")]
    private static extern bool InsertMenu(IntPtr menu, uint position, uint flags, IntPtr id, string? text);

    public static void AddAbout(Window window) => window.SourceInitialized += (_, _) =>
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        var menu = GetSystemMenu(hwnd, false);
        InsertMenu(menu, 0, MF_BYPOSITION, AboutId, "バージョン情報");
        InsertMenu(menu, 1, MF_BYPOSITION | MF_SEPARATOR, IntPtr.Zero, null);

        HwndSource.FromHwnd(hwnd)!.AddHook((IntPtr _, int msg, IntPtr wParam, IntPtr _, ref bool handled) =>
        {
            if (msg == WM_SYSCOMMAND && (wParam.ToInt64() & 0xFFF0) == AboutId)
            {
                handled = true;
                window.Dispatcher.BeginInvoke(() => new AboutDialog { Owner = window }.ShowDialog());
            }
            return IntPtr.Zero;
        });
    };
}
