using Bugadillo.Core.Hosting;
using Windows.Storage;
using Clipboard = Windows.ApplicationModel.DataTransfer.Clipboard;
using DataPackage = Windows.ApplicationModel.DataTransfer.DataPackage;
using DataPackageOperation = Windows.ApplicationModel.DataTransfer.DataPackageOperation;
using StandardDataFormats = Windows.ApplicationModel.DataTransfer.StandardDataFormats;

namespace Bugadillo.App.Platforms.Windows;

// Files on the Windows clipboard, the same way Windows Explorer copies and cuts them, so either can paste what the
// other put there. The clipboard is only used from the UI thread.
public sealed class WindowsFileClipboard : IFileClipboard
{
    public Task SetAsync(IReadOnlyList<string> paths, bool isCut) => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        var items = new List<IStorageItem>();
        foreach (var path in paths)
        {
            items.Add(Directory.Exists(path) ? await StorageFolder.GetFolderFromPathAsync(path) : await StorageFile.GetFileFromPathAsync(path));
        }

        var package = new DataPackage { RequestedOperation = isCut ? DataPackageOperation.Move : DataPackageOperation.Copy };
        package.SetStorageItems(items);
        Clipboard.SetContent(package);
        Clipboard.Flush();
    });

    public Task<ClipboardFiles?> GetAsync() => MainThread.InvokeOnMainThreadAsync(async () =>
    {
        var content = Clipboard.GetContent();
        if (!content.Contains(StandardDataFormats.StorageItems))
        {
            return null;
        }

        var paths = (await content.GetStorageItemsAsync()).Select(item => item.Path).Where(path => path.Length > 0).ToList();
        return paths.Count == 0 ? null : new ClipboardFiles(paths, content.RequestedOperation.HasFlag(DataPackageOperation.Move));
    });

    public Task ClearAsync() => MainThread.InvokeOnMainThreadAsync(Clipboard.Clear);
}
