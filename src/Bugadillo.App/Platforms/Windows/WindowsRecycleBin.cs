using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Platforms.Windows;

// Recycles with the shell's SHFileOperation, as Windows Explorer's Delete does. The Recycle Bin keeps each item as a
// $R file (or folder) beside a $I record holding its original path and when it was deleted, in
// $Recycle.Bin\<user SID> on its drive. The key for an item is its $I record, found just after recycling as the newest
// record for the path; restoring puts the $R item back and removes the record, which is what Windows Explorer's
// Restore does.
public sealed class WindowsRecycleBin : IRecycleBin
{
    private const uint DeleteOperation = 3;
    private const ushort AllowUndo = 0x40;
    private const ushort NoConfirmation = 0x10;
    private const ushort Silent = 0x4;
    private const ushort NoErrorUi = 0x400;

    // Without this, an item too large for the Recycle Bin would be deleted for good without a word.
    private const ushort WantNukeWarning = 0x4000;

    private const int DeletedAtOffset = 16;
    private const int VersionOneNameOffset = 24;
    private const int VersionTwoNameLengthOffset = 24;
    private const int VersionTwoNameOffset = 28;

    public string Recycle(string path)
    {
        var operation = new FileOperation
        {
            Function = DeleteOperation,
            From = Path.GetFullPath(path) + "\0\0",
            Flags = (ushort)(AllowUndo | NoConfirmation | Silent | NoErrorUi | WantNukeWarning),
        };

        var result = SHFileOperation(ref operation);
        if (result != 0 || operation.AnyOperationsAborted)
        {
            throw new IOException($"\"{Path.GetFileName(path)}\" couldn't be moved to the Recycle Bin (error {result}).");
        }

        return Latest(Path.GetFullPath(path))
            ?? throw new IOException($"\"{Path.GetFileName(path)}\" was deleted, but isn't in the Recycle Bin.");
    }

    // The key is the item's $I record.
    public bool Restore(string key)
    {
        if (Read(key) is not { } information || File.Exists(information.Path) || Directory.Exists(information.Path))
        {
            return false;
        }

        var recycled = Path.Combine(Path.GetDirectoryName(key)!, "$R" + Path.GetFileName(key)[2..]);
        Directory.CreateDirectory(Path.GetDirectoryName(information.Path)!);
        if (Directory.Exists(recycled))
        {
            Directory.Move(recycled, information.Path);
        }
        else if (File.Exists(recycled))
        {
            File.Move(recycled, information.Path);
        }
        else
        {
            return false;
        }

        File.Delete(key);
        return true;
    }

    // The $I record of the item most recently recycled from the path.
    private static string? Latest(string path)
    {
        var bin = Path.Combine(Path.GetPathRoot(path)!, "$Recycle.Bin", WindowsIdentity.GetCurrent().User!.Value);
        if (!Directory.Exists(bin))
        {
            return null;
        }

        return Directory.EnumerateFiles(bin, "$I*")
            .Select(record => (Record: record, Information: Read(record)))
            .Where(entry => entry.Information is { } information && string.Equals(information.Path, path, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(entry => entry.Information!.Value.DeletedAt)
            .Select(entry => entry.Record)
            .FirstOrDefault();
    }

    // Version 1 (Windows Vista to 8) has a fixed 260-character path; version 2 (Windows 10 on) gives its length.
    private static (string Path, long DeletedAt)? Read(string record)
    {
        try
        {
            var bytes = File.ReadAllBytes(record);
            var version = BitConverter.ToInt64(bytes, 0);
            var deletedAt = BitConverter.ToInt64(bytes, DeletedAtOffset);
            var name = version switch
            {
                1 => Encoding.Unicode.GetString(bytes, VersionOneNameOffset, bytes.Length - VersionOneNameOffset),
                2 => Encoding.Unicode.GetString(bytes, VersionTwoNameOffset, BitConverter.ToInt32(bytes, VersionTwoNameLengthOffset) * 2),
                _ => null,
            };
            return name is null ? null : (name.TrimEnd('\0').Split('\0')[0], deletedAt);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileOperation
    {
        public IntPtr Window;
        public uint Function;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string From;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? To;
        public ushort Flags;
        [MarshalAs(UnmanagedType.Bool)]
        public bool AnyOperationsAborted;
        public IntPtr NameMappings;
        [MarshalAs(UnmanagedType.LPWStr)]
        public string? ProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref FileOperation operation);
}
