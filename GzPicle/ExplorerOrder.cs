using System.Runtime.InteropServices;

namespace GzPicle;

/// <summary>開いているエクスプローラー(タブを含む)から、画面の並び順のファイル一覧を取得する。</summary>
public static class ExplorerOrder
{
    /// <summary>path を表示中のウィンドウがなければ null。</summary>
    public static Task<List<string>?> GetAsync(string path)
    {
        // シェルのCOMはSTAが必要。件数が多くても画面が固まらないように専用スレッドで実行する
        var result = new TaskCompletionSource<List<string>?>();
        var thread = new Thread(() =>
        {
            try { result.SetResult(Find(path)); }
            catch (Exception) { result.SetResult(null); } // 取得できなければ名前順のまま
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return result.Task;
    }

    private static List<string>? Find(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        var type = Type.GetTypeFromCLSID(new Guid("9BA05972-F6A8-11CF-A442-00A0C90A8F39"))!; // ShellWindows
        dynamic windows = Activator.CreateInstance(type)!;
        var found = new Dictionary<IntPtr, List<string>>();
        int count = windows.Count;
        for (var i = 0; i < count; i++)
        {
            try
            {
                object? window = windows.Item(i);
                if (window == null) continue;
                var list = ViewItems(window);
                if (!list.Contains(path, StringComparer.OrdinalIgnoreCase)) continue;
                var hwnd = new IntPtr(Convert.ToInt64(((dynamic)window).HWND));
                found.TryAdd(hwnd, list
                    .Where(f => string.Equals(Path.GetDirectoryName(f), folder, StringComparison.OrdinalIgnoreCase)
                                && ImageLoader.IsSupported(f))
                    .ToList());
            }
            catch (Exception) { } // 閉じかけのウィンドウなどは飛ばす
        }
        if (found.Count == 0) return null;
        // 同じフォルダが複数開いていれば、手前のウィンドウを使う
        for (var h = GetTopWindow(IntPtr.Zero); h != IntPtr.Zero; h = GetWindow(h, 2))
            if (found.TryGetValue(h, out var list)) return list;
        return found.Values.First();
    }

    private static List<string> ViewItems(object window)
    {
        var service = new Guid("4C96BE40-915C-11CF-99D3-00AA004AE837"); // SID_STopLevelBrowser
        var browserId = typeof(IShellBrowser).GUID;
        ((IServiceProvider)window).QueryService(ref service, ref browserId, out var browser);
        ((IShellBrowser)browser).QueryActiveShellView(out var view);

        var arrayId = typeof(IShellItemArray).GUID;
        // SVGIO_ALLVIEW | SVGIO_FLAG_VIEWORDER
        ((IFolderView)view).Items(0x80000002, ref arrayId, out var items);
        var array = (IShellItemArray)items;
        array.GetCount(out var count);

        var list = new List<string>((int)count);
        for (uint i = 0; i < count; i++)
        {
            array.GetItemAt(i, out var item);
            // ファイルパスを持たない項目(仮想フォルダーなど)は飛ばす
            if (item.GetDisplayName(0x80058000, out var name) == 0) // SIGDN_FILESYSPATH
            {
                list.Add(Marshal.PtrToStringUni(name)!);
                Marshal.FreeCoTaskMem(name);
            }
        }
        return list;
    }

    [DllImport("user32.dll")] private static extern IntPtr GetTopWindow(IntPtr parent);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint command);

    // 以下はvtableの順序どおりに宣言する。_で始まるメソッドは順序合わせ用で呼び出さない
    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IServiceProvider
    {
        void QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("000214E2-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellBrowser
    {
        void _0(); void _1(); void _2(); void _3(); void _4(); void _5();
        void _6(); void _7(); void _8(); void _9(); void _10(); void _11();
        void QueryActiveShellView([MarshalAs(UnmanagedType.IUnknown)] out object view);
    }

    [ComImport, Guid("CDE725B0-CCC9-4519-917E-325D72FAB4CE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFolderView
    {
        void _0(); void _1(); void _2(); void _3(); void _4();
        void Items(uint flags, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object items);
    }

    [ComImport, Guid("B63EA76D-1F85-456F-A19C-48159EFA858B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemArray
    {
        void _0(); void _1(); void _2(); void _3();
        void GetCount(out uint count);
        void GetItemAt(uint index, out IShellItem item);
    }

    [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void _0(); void _1();
        [PreserveSig] int GetDisplayName(uint sigdn, out IntPtr name);
    }
}
