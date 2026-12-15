using System;
using System.IO;
using System.Runtime.InteropServices;

namespace CheckSheetMaker
{
    internal static class ExplorerFolderDialog
    {
        const uint FileMustExist = 0x1000, ForceFileSystem = 0x40, PathMustExist = 0x800, DontAddToRecent = 0x02000000;
        const uint FileSystemPath = 0x80058000;
        const int Cancelled = unchecked((int)0x800704C7);

        internal static string Choose(IntPtr owner, string initialFolder)
        {
            var dialog = (IFileDialog)new FileOpenDialog();
            try
            {
                Configure(dialog, initialFolder);
                int result = dialog.Show(owner);
                if (result == Cancelled)
                    return null;
                Marshal.ThrowExceptionForHR(result);
                IShellItem item;
                dialog.GetResult(out item);
                try
                {
                    string path;
                    item.GetDisplayName(FileSystemPath, out path);
                    if (File.Exists(path) && string.Equals(Path.GetExtension(path), ".log", StringComparison.OrdinalIgnoreCase))
                        return path;
                    return Directory.Exists(path) ? path : Path.GetDirectoryName(path);
                }
                finally { Marshal.ReleaseComObject(item); }
            }
            finally { Marshal.ReleaseComObject(dialog); }
        }

        static void Configure(IFileDialog dialog, string initialFolder)
        {
            uint options;
            dialog.GetOptions(out options);
            // Folder-only mode hides files. Allow the default name to confirm the current directory.
            dialog.SetOptions((options & ~FileMustExist) | ForceFileSystem | PathMustExist | DontAddToRecent);
            dialog.SetFileTypes(1, new[] { new Filter { Name = "로그 파일 (*.log)", Pattern = "*.log" } });
            dialog.SetFileNameLabel("폴더 또는 로그");
            dialog.SetFileName("현재 폴더 선택");
            dialog.SetTitle("로그 파일 또는 폴더 선택");
            dialog.SetOkButtonLabel("선택");
            if (!Directory.Exists(initialFolder))
                return;
            Guid id = typeof(IShellItem).GUID;
            IShellItem folder;
            SHCreateItemFromParsingName(initialFolder, IntPtr.Zero, ref id, out folder);
            try
            {
                dialog.SetFolder(folder);
            }
            finally { Marshal.ReleaseComObject(folder); }
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode, ExactSpelling = true, PreserveSig = false)]
        static extern void SHCreateItemFromParsingName(string path, IntPtr context, ref Guid iid, out IShellItem item);

        [ComImport, Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
        class FileOpenDialog
        {
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct Filter
        {
            [MarshalAs(UnmanagedType.LPWStr)] public string Name;
            [MarshalAs(UnmanagedType.LPWStr)] public string Pattern;
        }

        // Keep unused slots in native COM interface order.
        [ComImport, Guid("42F85136-DB7E-439C-85F1-E4075D135FC8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IFileDialog
        {
            [PreserveSig] int Show(IntPtr owner);
            void SetFileTypes(uint count, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 0)] Filter[] filters);
            void SetFileTypeIndex();
            void GetFileTypeIndex();
            void Advise();
            void Unadvise();
            void SetOptions(uint options);
            void GetOptions(out uint options);
            void SetDefaultFolder();
            void SetFolder(IShellItem item);
            void GetFolder(out IShellItem item);
            void GetCurrentSelection();
            void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);
            void GetFileName();
            void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);
            void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);
            void GetResult(out IShellItem item);
        }

        [ComImport, Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IShellItem
        {
            void BindToHandler();
            void GetParent();
            void GetDisplayName(uint format, [MarshalAs(UnmanagedType.LPWStr)] out string name);
        }
    }
}
