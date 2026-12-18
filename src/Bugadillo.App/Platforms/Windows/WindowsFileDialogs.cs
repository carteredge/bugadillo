using System.Runtime.InteropServices;
using Bugadillo.App.Hosting;
using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Platforms.Windows;

// The Windows open and save dialogs, through comdlg32, because WinRT's pickers can't show named filters such as
// "Markdown (*.md, *.markdown)". Folders use the shell's IFileOpenDialog set to pick folders, since WinRT's folder
// picker fails in an unpackaged app after a folder is chosen. A dialog belongs to the active window, the one whose
// command opened it.
public sealed class WindowsFileDialogs(AppWindows windows) : ISystemFileDialogs
{
    private const string OpenFilter = "Markdown (*.md, *.markdown)\0*.md;*.markdown\0Text (*.txt)\0*.txt\0All Files (*.*)\0*.*\0\0";

    // Save As writes the note's text as it is, as Markdown or plain text; other types (such as HTML) are future work.
    private const string SaveFilter = "Markdown (*.md)\0*.md\0Text (*.txt)\0*.txt\0\0";
    private const int TextFilterIndex = 2;
    private const string TextExtension = ".txt";
    private const string DefaultExtension = "md";
    private const int PathBufferLength = 32_768;
    private const int FileMustExist = 0x00001000;
    private const int PathMustExist = 0x00000800;
    private const int OverwritePrompt = 0x00000002;
    private const int NoChangeDirectory = 0x00000008;
    private const int Explorer = 0x00080000;
    private const uint PickFolders = 0x00000020;
    private const uint ForceFileSystem = 0x00000040;
    private const uint PathMustExistOption = 0x00000800;
    private const uint FileSystemPath = 0x80058000;

    public Task<string?> PickFileToOpenAsync() =>
        Task.FromResult(Show(save: false, suggestedName: "", startFolder: null, Explorer | FileMustExist | PathMustExist | NoChangeDirectory));

    public Task<string?> PickFileToSaveAsync(string suggestedName, string? startFolder) =>
        Task.FromResult(Show(save: true, suggestedName, startFolder, Explorer | OverwritePrompt | PathMustExist | NoChangeDirectory));

    public Task<string?> PickFolderToOpenAsync() => Task.FromResult(ShowFolderDialog());

    // Null when canceled, or when the dialog couldn't be shown.
    private string? ShowFolderDialog()
    {
        var dialog = (IFileOpenDialog)new FileOpenDialogClass();
        try
        {
            dialog.GetOptions(out var options);
            dialog.SetOptions(options | PickFolders | ForceFileSystem | PathMustExistOption);
            if (dialog.Show(windows.ActiveHandle) != 0)
            {
                return null;
            }

            dialog.GetResult(out var item);
            item.GetDisplayName(FileSystemPath, out var path);
            return path;
        }
        finally
        {
            Marshal.ReleaseComObject(dialog);
        }
    }

    private string? Show(bool save, string suggestedName, string? startFolder, int flags)
    {
        var buffer = Marshal.AllocHGlobal(PathBufferLength * sizeof(char));
        var filter = Marshal.StringToHGlobalUni(save ? SaveFilter : OpenFilter);
        var extension = Marshal.StringToHGlobalUni(DefaultExtension);
        var folder = startFolder is null ? IntPtr.Zero : Marshal.StringToHGlobalUni(startFolder);
        try
        {
            var name = (suggestedName + "\0").ToCharArray();
            Marshal.Copy(name, 0, buffer, Math.Min(name.Length, PathBufferLength - 1));
            var options = new OpenFileName
            {
                StructSize = Marshal.SizeOf<OpenFileName>(),
                Owner = windows.ActiveHandle,
                Filter = filter,
                // A text file's Save As starts on Text, so its extension stays .txt.
                FilterIndex = save && Path.GetExtension(suggestedName).Equals(TextExtension, StringComparison.OrdinalIgnoreCase) ? TextFilterIndex : 1,
                File = buffer,
                MaxFile = PathBufferLength,
                InitialDirectory = folder,
                Flags = flags,
                DefaultExtension = extension,
            };
            var chosen = save ? GetSaveFileName(ref options) : GetOpenFileName(ref options);
            return chosen ? Marshal.PtrToStringUni(buffer) : null;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
            Marshal.FreeHGlobal(filter);
            Marshal.FreeHGlobal(extension);
            if (folder != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(folder);
            }
        }
    }

    [DllImport("comdlg32.dll", EntryPoint = "GetOpenFileNameW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetOpenFileName(ref OpenFileName options);

    [DllImport("comdlg32.dll", EntryPoint = "GetSaveFileNameW", CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSaveFileName(ref OpenFileName options);

    [StructLayout(LayoutKind.Sequential)]
    private struct OpenFileName
    {
        public int StructSize;
        public IntPtr Owner;
        public IntPtr Instance;
        public IntPtr Filter;
        public IntPtr CustomFilter;
        public int MaxCustomFilter;
        public int FilterIndex;
        public IntPtr File;
        public int MaxFile;
        public IntPtr FileTitle;
        public int MaxFileTitle;
        public IntPtr InitialDirectory;
        public IntPtr Title;
        public int Flags;
        public short FileOffset;
        public short FileExtension;
        public IntPtr DefaultExtension;
        public IntPtr CustomData;
        public IntPtr Hook;
        public IntPtr TemplateName;
        public IntPtr Reserved;
        public int ReservedNumber;
        public int FlagsEx;
    }

    [ComImport]
    [Guid("DC1C5A9C-E88A-4dde-A5A1-60F82A20AEF7")]
    private class FileOpenDialogClass
    {
    }

    // IFileOpenDialog with its bases (IModalWindow, IFileDialog), in their vtable order; only the methods used are
    // given real signatures.
    [ComImport]
    [Guid("d57c7288-d4ad-4768-be02-9d969532d960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IFileOpenDialog
    {
        [PreserveSig]
        int Show(IntPtr owner);

        void SetFileTypes(uint count, IntPtr filters);

        void SetFileTypeIndex(uint index);

        void GetFileTypeIndex(out uint index);

        void Advise(IntPtr events, out uint cookie);

        void Unadvise(uint cookie);

        void SetOptions(uint options);

        void GetOptions(out uint options);

        void SetDefaultFolder(IntPtr item);

        void SetFolder(IntPtr item);

        void GetFolder(out IntPtr item);

        void GetCurrentSelection(out IntPtr item);

        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string name);

        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string name);

        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string title);

        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string text);

        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string label);

        void GetResult(out IShellItem item);

        void AddPlace(IntPtr item, int place);

        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string extension);

        void Close(int result);

        void SetClientGuid(ref Guid guid);

        void ClearClientData();

        void SetFilter(IntPtr filter);

        void GetResults(out IntPtr items);

        void GetSelectedItems(out IntPtr items);
    }

    [ComImport]
    [Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItem
    {
        void BindToHandler(IntPtr context, ref Guid handler, ref Guid interfaceId, out IntPtr result);

        void GetParent(out IShellItem parent);

        void GetDisplayName(uint form, [MarshalAs(UnmanagedType.LPWStr)] out string name);

        void GetAttributes(uint mask, out uint attributes);

        void Compare(IShellItem other, uint hint, out int order);
    }
}
