using Bugadillo.Core.Files;
using Microsoft.Extensions.Logging;

namespace Bugadillo.App.Hosting;

// Answers the preview's requests for local images (see LocalImages). Only image requests to LocalImages.Host
// reach it, and only image files are read.
public sealed class LocalImageServer(ILogger<LocalImageServer> logger)
{
#if WINDOWS
    public void Listen(Microsoft.Web.WebView2.Core.CoreWebView2 webView)
    {
        webView.AddWebResourceRequestedFilter(LocalImages.Origin + "/*", Microsoft.Web.WebView2.Core.CoreWebView2WebResourceContext.Image);
        webView.WebResourceRequested += async (_, args) =>
        {
            if (!Uri.TryCreate(args.Request.Uri, UriKind.Absolute, out var request) || !string.Equals(request.Host, LocalImages.Host, StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            var deferral = args.GetDeferral();
            try
            {
                args.Response = await RespondAsync(webView.Environment, request);
            }
            finally
            {
                deferral.Complete();
            }
        };
    }

    private async Task<Microsoft.Web.WebView2.Core.CoreWebView2WebResourceResponse> RespondAsync(
        Microsoft.Web.WebView2.Core.CoreWebView2Environment environment, Uri request)
    {
        if (LocalImages.PathFor(request) is not { } path)
        {
            return environment.CreateWebResourceResponse(null, 403, "Forbidden", "");
        }

        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            var stream = new MemoryStream(bytes).AsRandomAccessStream();
            return environment.CreateWebResourceResponse(stream, 200, "OK", $"Content-Type: {LocalImages.ContentType(path)}");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning("Couldn't read the image {Path}: {Message}", path, exception.Message);
            return environment.CreateWebResourceResponse(null, 404, "Not Found", "");
        }
    }
#endif
}
