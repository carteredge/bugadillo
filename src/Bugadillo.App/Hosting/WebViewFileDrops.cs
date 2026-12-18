using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

// One window's dropped files. The editor posts them with WebView2's postMessageWithAdditionalObjects; their paths
// arrive here as the message's additional objects. The explorer's message is ExplorerMessagePrefix and the folder
// they were dropped on.
public sealed class WebViewFileDrops : IFileDrops
{
    public const string Message = "filesDropped";
    public const string ExplorerMessagePrefix = "explorerFilesDropped:";

    public event Action<IReadOnlyList<string>>? Dropped;

    public event Action<IReadOnlyList<string>, string>? DroppedOnExplorer;

    // The message says where the files go: the editor, or a folder in the explorer.
    public void Raise(string message, IReadOnlyList<string> paths)
    {
        if (paths.Count == 0)
        {
            return;
        }

        if (message == Message)
        {
            Dropped?.Invoke(paths);
        }
        else if (message.StartsWith(ExplorerMessagePrefix, StringComparison.Ordinal))
        {
            DroppedOnExplorer?.Invoke(paths, message[ExplorerMessagePrefix.Length..]);
        }
    }

#if WINDOWS
    public void Listen(Microsoft.Web.WebView2.Core.CoreWebView2 webView) => webView.WebMessageReceived += (_, args) =>
    {
        if (args.AdditionalObjects is not { Count: > 0 } || MessageText(args) is not { } message)
        {
            return;
        }

        Raise(message, args.AdditionalObjects.OfType<Microsoft.Web.WebView2.Core.CoreWebView2File>().Select(file => file.Path).ToList());
    };

    // Blazor's own messages travel on the same channel and aren't strings, so they're skipped.
    private static string? MessageText(Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            return args.TryGetWebMessageAsString();
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
#endif
}
