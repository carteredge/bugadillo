using System.Runtime.InteropServices;
using Bugadillo.App.Hosting;
using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Platforms.Windows;

// The Windows open and save dialogs, through comdlg32, because WinRT's pickers can't show named filters such as
// "Markdown (*.md, *.markdown)". A dialog belongs to the active window, the one whose command opened it.
public sealed class WindowsFileDialogs(AppWindows windows) : ISystemFileDialogs
{
    private const string Filter = "Markdown (*.md, *.markdown)\0*.md;*.markdown\0Text (*.txt)\0*.txt\0All Files (*.*)\0*.*\0\0";
    private const string DefaultExtension = "md";
    private const int PathBufferLength = 32_768;
    private const int FileMustExist = 0x00001000;
    private const int PathMustExist = 0x00000800;
    private const int OverwritePrompt = 0x00000002;
    private const int NoChangeDirectory = 0x00000008;
    private const int Explorer = 0x00080000;

    public Task<string?> PickFileToOpenAsync() =>
        Task.FromResult(Show(save: false, suggestedName: "", startFolder: null, Explorer | FileMustExist | PathMustExist | NoChangeDirectory));

    public Task<string?> PickFileToSaveAsync(string suggestedName, string? startFolder) =>
        Task.FromResult(Show(save: true, suggestedName, startFolder, Explorer | OverwritePrompt | PathMustExist | NoChangeDirectory));

    private string? Show(bool save, string suggestedName, string? startFolder, int flags)
    {
        var buffer = Marshal.AllocHGlobal(PathBufferLength * sizeof(char));
        var filter = Marshal.StringToHGlobalUni(Filter);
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
                FilterIndex = 1,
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
}
