namespace Bugadillo.Core.Hosting;

// The system clipboard, provided by the host app. Menu commands use it; keyboard cut, copy, and paste are
// handled by the web view itself.
public interface ISystemClipboard
{
    Task<string?> GetTextAsync();

    Task SetTextAsync(string text);
}
