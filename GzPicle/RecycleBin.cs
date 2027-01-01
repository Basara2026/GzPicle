using System.Runtime.InteropServices;

namespace GzPicle;

public static class RecycleBin
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOperation
    {
        public IntPtr Hwnd;
        public uint Func;
        public string From;
        public string? To;
        public ushort Flags;
        public int Aborted;
        public IntPtr NameMappings;
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, EntryPoint = "SHFileOperationW")]
    private static extern int SHFileOperation(ref FileOperation operation);

    /// <summary>ごみ箱に入れる。ごみ箱が使えず完全に削除される場合は Windows が確認する。</summary>
    public static bool Send(IntPtr owner, string path)
    {
        var operation = new FileOperation
        {
            Hwnd = owner,
            Func = 3, // FO_DELETE
            From = path + "\0\0",
            Flags = 0x40 | 0x10 | 0x4000 // ALLOWUNDO | NOCONFIRMATION | WANTNUKEWARNING
        };
        return SHFileOperation(ref operation) == 0 && operation.Aborted == 0 && !File.Exists(path);
    }
}
