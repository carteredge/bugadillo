using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Display;
using Bugadillo.Core.Files;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Spelling;
using Bugadillo.Core.Tabs;
using Bugadillo.Tests.Fakes;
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
        RecycleBin = new FakeRecycleBin(UserFolder.File("bin"));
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
        Services.AddSingleton(new SavingSettings());
        Services.AddSingleton(UserData.LoadAsync(UserFolder.Path).GetAwaiter().GetResult());
        Services.AddSingleton<TimeProvider>(Clock);
        Services.AddSingleton<ISystemFileDialogs>(FileDialogs);
        Services.AddSingleton<IWindowHost>(Window);
        Services.AddSingleton<IFileWatcher>(Watcher);
        Services.AddSingleton<IFileDrops>(Drops);
        Projects.Add(UserFolder.Path);
        Services.AddSingleton(Projects);
        Services.AddSingleton<OpenNotes>();
        Services.AddSingleton<OpenWindows>();
        Services.AddSingleton(new SessionSettings());
        Services.AddSingleton(SessionFile.In(UserFolder.Path));
        Services.AddSingleton(new SessionRestore(null, reopenFiles: false));
        Services.AddSingleton<SessionRecorder>();
        Services.AddSingleton<IWindowOpener>(Opener);
        Services.AddScoped<WindowConnection>();
        Services.AddSingleton<IFolderWatcher>(FolderWatcher);
        Services.AddScoped<ExplorerTree>();
        Services.AddSingleton<ProjectHistories>();
        Services.AddSingleton<IRecycleBin>(RecycleBin);
        Services.AddSingleton<IFileClipboard>(FileClipboard);
        Services.AddScoped<ExplorerOperations>();
        Services.AddScoped<Workspace>();
        Services.AddSingleton<IShellLauncher>(Shell);
        Services.AddScoped<LinkFollower>();
        Services.AddSingleton<NoteTexts>();
        Services.AddSingleton<LinkSuggestions>();
        Services.AddSingleton<BrokenLinks>();
        Services.AddSingleton(new SpellingSettings());
        Services.AddScoped<SpellChecker>();
        Services.AddScoped(services => new RememberedPreferences(
            services.GetRequiredService<UserData>(),
            services.GetRequiredService<DocumentZoom>(),
            services.GetRequiredService<WindowLayout>(),
            file => UserFiles.SaveAsync(file, services.GetRequiredService<DialogService>(), NullLogger.Instance)));
    }

    protected TemporaryFolder UserFolder { get; } = new();

    protected ManualClock Clock { get; } = new();

    protected FakeSystemFileDialogs FileDialogs { get; } = new();

    protected FakeWindowHost Window { get; } = new();

    protected FakeFileWatcher Watcher { get; } = new();

    protected FakeFileDrops Drops { get; } = new();

    protected FakeFileClipboard FileClipboard { get; } = new();

    protected FakeRecycleBin RecycleBin { get; }

    protected FakeWindowOpener Opener { get; } = new();

    protected FakeShellLauncher Shell { get; } = new();

    protected FakeFolderWatcher FolderWatcher { get; } = new();

    // The test user folder, where notes are written, counts as an open project, as most component tests expect.
    protected OpenProjects Projects { get; } = new();

    protected Workspace Workspace => Services.GetRequiredService<Workspace>();

    protected OpenNotes OpenNotes => Services.GetRequiredService<OpenNotes>();

    protected EditorSettings Settings { get; } = new();

    protected FakeClipboard Clipboard { get; } = new();

    protected FakeLifetime Lifetime { get; } = new();

    protected WindowLayout Layout => Services.GetRequiredService<WindowLayout>();

    // Starts the window's workspace if needed and opens a note in a tab, as File > Open File would.
    protected async Task<Tab> OpenNoteTabAsync(string name, string text)
    {
        await StartWorkspaceAsync();
        var path = UserFolder.File(name);
        await File.WriteAllTextAsync(path, text);
        await Workspace.OpenAsync(path);
        return Workspace.ActiveTab!;
    }

    // An untitled note in a new tab, holding the given text.
    protected Tab NewNoteTab(string text = "")
    {
        StartWorkspaceAsync().GetAwaiter().GetResult();
        Workspace.NewNote();
        var tab = Workspace.ActiveTab!;
        if (text.Length > 0)
        {
            Type(tab.Document!, text);
        }

        return tab;
    }

    // Replaces a note's text as an editor would, through its shared text.
    protected static void Type(NoteDocument note, string text) =>
        Assert.True(note.Text.Push(note.Text.Version, [new TextUpdate("test", ChangeSetJson.ReplaceAll(note.Text.Text.Length, text))]));

    protected async Task StartWorkspaceAsync()
    {
        if (Workspace.ActiveTab is null)
        {
            await Workspace.StartAsync(work => work());
        }
    }

    protected DialogService Dialogs => Services.GetRequiredService<DialogService>();

    protected SpellChecker Spelling => Services.GetRequiredService<SpellChecker>();

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing)
        {
            UserFolder.Dispose();
        }
    }
}
