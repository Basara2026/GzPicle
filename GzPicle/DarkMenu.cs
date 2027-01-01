using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace GzPicle;

/// <summary>
/// タイトルバーの右クリックメニューなど、Windows標準のメニューをシステムのテーマに合わせる。
/// uxtheme.dll の非公開関数(序数指定)を使う。
/// </summary>
public static class DarkMenu
{
    [DllImport("uxtheme.dll", EntryPoint = "#135")]
    private static extern int SetPreferredAppMode(int mode);

    [DllImport("uxtheme.dll", EntryPoint = "#136")]
    private static extern void FlushMenuThemes();

    public static void Enable()
    {
        try
        {
            SetPreferredAppMode(1); // AllowDark: システムがダークならダーク
            FlushMenuThemes();
            // 実行中にテーマが切り替わった場合も反映する
            SystemEvents.UserPreferenceChanged += OnChanged;
        }
        catch (EntryPointNotFoundException) { } // 将来のWindowsで関数がなくなった場合は標準の表示
    }

    public static void Disable() => SystemEvents.UserPreferenceChanged -= OnChanged;

    private static void OnChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General) FlushMenuThemes();
    }
}
