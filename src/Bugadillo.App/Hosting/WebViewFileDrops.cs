using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

// One window's dropped files. The editor posts them with WebView2's postMessageWithAdditionalObjects; their paths
// arrive here as the message's additional objects.
public sealed class WebViewFileDrops : IFileDrops
{
    public const string Message = "filesDropped";

    public event Action<IReadOnlyList<string>>? Dropped;

    public void Raise(IReadOnlyList<string> paths)
    {
        if (paths.Count > 0)
        {
            Dropped?.Invoke(paths);
        }
    }

#if WINDOWS
    public void Listen(Microsoft.Web.WebView2.Core.CoreWebView2 webView) => webView.WebMessageReceived += (_, args) =>
    {        if (args.AdditionalObjects is not { Count: > 0 } || !IsDropMessage(args))
        {
            return;
        }

        Raise(args.AdditionalObjects.OfType<Microsoft.Web.WebView2.Core.CoreWebView2File>().Select(file => file.Path).ToList());
    };

    // Blazor's own messages travel on the same channel, so only this message is read.
    private static bool IsDropMessage(Microsoft.Web.WebView2.Core.CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            return args.TryGetWebMessageAsString() == Message;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
#endif
}
