using Bugadillo.Core.Hosting;

namespace Bugadillo.App.Hosting;

public sealed class MauiClipboard : ISystemClipboard
{
    public Task<string?> GetTextAsync() => Clipboard.Default.GetTextAsync();

    public Task SetTextAsync(string text) => Clipboard.Default.SetTextAsync(text);
}
