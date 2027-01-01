using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace GzPicle;

/// <summary>エクスプローラーの「プログラムから開く」と同様のサブメニューを作る。</summary>
public static class OpenWith
{
    public static void Populate(MenuItem parent, string path, Window owner)
    {
        parent.Items.Clear();
        var ext = Path.GetExtension(path);
        try
        {
            SHAssocEnumHandlers(ext, 1 /* おすすめのアプリ */, out var handlers);
            var apps = new List<(string Name, IAssocHandler Handler)>();
            while (handlers.Next(1, out var handler, out var fetched) == 0 && fetched == 1)
                if (handler.GetUIName(out var name) == 0 && apps.All(a => a.Name != name))
                    apps.Add((name, handler));

            foreach (var (name, handler) in apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                // "_" はアクセスキーと解釈されるので重ねる
                var item = new MenuItem { Header = name.Replace("_", "__") };
                if (Icon(handler) is { } icon) item.Icon = new Image { Source = icon, Width = 16, Height = 16 };
                item.Click += (_, _) => Run(owner, () => Invoke(handler, path));
                parent.Items.Add(item);
            }
        }
        catch (Exception ex) when (ex is COMException or ArgumentException) { }

        if (parent.Items.Count > 0) parent.Items.Add(new Separator());

        var store = new MenuItem { Header = "Microsoft Store を検索する" };
        store.Click += (_, _) => Run(owner, () => Process.Start(new ProcessStartInfo(
            $"ms-windows-store://assoc/?FileExt={ext.TrimStart('.')}") { UseShellExecute = true }));
        parent.Items.Add(store);

        var choose = new MenuItem { Header = "別のプログラムを選択" };
        choose.Click += (_, _) => Run(owner, () =>
        {
            var info = new OpenAsInfo { File = path, Flags = 0x1 | 0x4 }; // 常に使う指定を許可し、選択後に開く
            SHOpenWithDialog(new WindowInteropHelper(owner).Handle, ref info); // 取り消しは何もしない
        });
        parent.Items.Add(choose);
    }

    private static void Run(Window owner, Action action)
    {
        try { action(); }
        catch (Exception ex) { MessageDialog.Show(owner, "起動できませんでした。\n" + ex.Message); }
    }

    private static void Invoke(IAssocHandler handler, string path)
    {
        var itemId = typeof(IShellItem).GUID;
        SHCreateItemFromParsingName(path, IntPtr.Zero, ref itemId, out var item);
        var bhid = new Guid("B8C0BD9F-ED24-455C-83E6-D5390C4FE8C4"); // BHID_DataObject
        var dataId = new Guid("0000010E-0000-0000-C000-000000000046"); // IID_IDataObject
        item.BindToHandler(IntPtr.Zero, ref bhid, ref dataId, out var data);
        handler.Invoke(data);
    }

    private static ImageSource? Icon(IAssocHandler handler)
    {
        try
        {
            if (handler.GetIconLocation(out var location, out var index) != 0) return null;
            if (location.StartsWith('@'))
            {
                // ストアアプリはリソース指定なので、画像ファイルのパスに変換する
                var buffer = new StringBuilder(1024);
                if (SHLoadIndirectString(location, buffer, (uint)buffer.Capacity, IntPtr.Zero) != 0) return null;
                location = buffer.ToString();
            }
            location = Environment.ExpandEnvironmentVariables(location);
            if (location.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                return new BitmapImage(new Uri(location));

            if (SHDefExtractIcon(location, index, 0, out var hicon, IntPtr.Zero, 32) != 0) return null;
            try { return Imaging.CreateBitmapSourceFromHIcon(hicon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()); }
            finally { DestroyIcon(hicon); }
        }
        catch (Exception) { return null; } // アイコンがなくても項目は表示する
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHAssocEnumHandlers(string extension, int filter, out IEnumAssocHandlers handlers);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid riid, out IShellItem item);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct OpenAsInfo
    {
        public string File;
        public string? Class;
        public int Flags;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHOpenWithDialog(IntPtr owner, ref OpenAsInfo info);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHDefExtractIconW")]
    private static extern int SHDefExtractIcon(string file, int index, uint flags, out IntPtr large, IntPtr small, uint size);

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern int SHLoadIndirectString(string source, StringBuilder buffer, uint length, IntPtr reserved);

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr icon);

    // 以下はvtableの順序どおりに宣言する
    [ComImport, Guid("973810AE-9599-4B88-9E4D-6EE98C9552DA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IEnumAssocHandlers
    {
        [PreserveSig] int Next(uint count, out IAssocHandler handler, out uint fetched);
    }

    [ComImport, Guid("F04061AC-1659-4A3F-A954-775AA57FC083"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAssocHandler
    {
        [PreserveSig] int GetName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int GetUIName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        [PreserveSig] int GetIconLocation([MarshalAs(UnmanagedType.LPWStr)] out string path, out int index);
        [PreserveSig] int IsRecommended();
        void MakeDefault([MarshalAs(UnmanagedType.LPWStr)] string description);
        void Invoke([MarshalAs(UnmanagedType.IUnknown)] object dataObject);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr context, ref Guid bhid, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }
}
