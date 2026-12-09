using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Display;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Markdown;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.UI.Tests;

public sealed class FakeClipboard : ISystemClipboard
{
    public string? Text { get; set; }

    public Task<string?> GetTextAsync() => Task.FromResult(Text);

    public Task SetTextAsync(string text)
    {
        Text = text;
        return Task.CompletedTask;
    }
}

public sealed class FakeLifetime : IApplicationLifetime
{
    public bool Exited { get; private set; }

    public void Exit() => Exited = true;
}

// Registers the services the components use. JavaScript runs in loose mode: calls nobody set up return defaults,
// and calls that return JavaScript objects return objects that are loose too.
public abstract class UiTestContext : BunitContext
{
    protected UiTestContext()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddSingleton(Settings);
        Services.AddSingleton(new ZoomSettings());
        Services.AddSingleton(Clipboard);
        Services.AddSingleton<ISystemClipboard>(Clipboard);
        Services.AddSingleton(Lifetime);
        Services.AddSingleton<IApplicationLifetime>(Lifetime);
        Services.AddSingleton<MarkdownRenderer>();
        Services.AddScoped<DocumentZoom>();
        Services.AddScoped<WindowLayout>();
        Services.AddScoped<DialogService>();
        Services.AddScoped<ApplicationCommands>();
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
    }

    protected EditorSettings Settings { get; } = new();

    protected FakeClipboard Clipboard { get; } = new();

    protected FakeLifetime Lifetime { get; } = new();

    protected WindowLayout Layout => Services.GetRequiredService<WindowLayout>();

    protected DialogService Dialogs => Services.GetRequiredService<DialogService>();
}
