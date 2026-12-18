using Microsoft.Extensions.Logging;
using Bugadillo.App.Hosting;
using Bugadillo.Core.Configuration;
using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Display;
using Bugadillo.Core.Documents;
using Bugadillo.Core.Files;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Keyboard;
using Bugadillo.Core.Logging;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Sessions;
using Bugadillo.Core.Spelling;
using Bugadillo.Core.Tabs;

namespace Bugadillo.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        builder.Services.AddMauiBlazorWebView();

        var configurationResult = EnvironmentConfiguration.Load(EnvironmentFiles.Open().ToList());
        var loggingResult = SettingsReader.Read<LoggingSettings>(configurationResult.Configuration, LoggingSettings.SectionName);
        builder.Logging.AddFileLogging(loggingResult.Settings, Path.Combine(FileSystem.AppDataDirectory, "logs"));
        builder.Services.AddSingleton(configurationResult.Configuration);
        builder.Services.AddSingleton<UnhandledExceptionLogger>();
        builder.Services.AddSingleton<MarkdownRenderer>();
        var editorResult = SettingsReader.Read<EditorSettings>(configurationResult.Configuration, EditorSettings.SectionName);
        builder.Services.AddSingleton(editorResult.Settings);
        var zoomResult = SettingsReader.Read<ZoomSettings>(configurationResult.Configuration, ZoomSettings.SectionName);
        builder.Services.AddSingleton(zoomResult.Settings);
        var spellingResult = SettingsReader.Read<SpellingSettings>(configurationResult.Configuration, SpellingSettings.SectionName);
        builder.Services.AddSingleton(spellingResult.Settings);
        var savingResult = SettingsReader.Read<SavingSettings>(configurationResult.Configuration, SavingSettings.SectionName);
        builder.Services.AddSingleton(savingResult.Settings);
        var sessionResult = SettingsReader.Read<SessionSettings>(configurationResult.Configuration, SessionSettings.SectionName);
        builder.Services.AddSingleton(sessionResult.Settings);
        // Loaded off the UI thread: waiting here on a read that resumes on the UI thread would deadlock startup.
        var appDataFolder = FileSystem.AppDataDirectory;
        var userData = Task.Run(() => UserData.LoadAsync(appDataFolder)).GetAwaiter().GetResult();
        builder.Services.AddSingleton(userData);
        var sessionFile = SessionFile.In(appDataFolder);
        var savedSession = Task.Run(sessionFile.ReadAsync).GetAwaiter().GetResult();
        builder.Services.AddSingleton(sessionFile);
        builder.Services.AddSingleton(new SessionRestore(savedSession.Session, SessionRestore.ReopenFiles(userData, sessionResult.Settings)));
        builder.Services.AddSingleton<SessionRecorder>();
        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddScoped<DocumentZoom>();
        builder.Services.AddScoped<WindowLayout>();
        builder.Services.AddScoped<DialogService>();
        builder.Services.AddScoped<ApplicationCommands>();
        builder.Services.AddSingleton<OpenProjects>();
        builder.Services.AddSingleton<OpenNotes>();
        builder.Services.AddSingleton<OpenWindows>();
        builder.Services.AddScoped<ExplorerTree>();
        builder.Services.AddSingleton<ProjectHistories>();
        builder.Services.AddScoped<ExplorerOperations>();
        builder.Services.AddScoped<Workspace>();
        builder.Services.AddScoped<LinkFollower>();
        builder.Services.AddSingleton<NoteTexts>();
        builder.Services.AddSingleton<LinkSuggestions>();
        builder.Services.AddSingleton<BrokenLinks>();
        builder.Services.AddScoped<SpellChecker>();
        builder.Services.AddScoped(services => new RememberedPreferences(
            services.GetRequiredService<UserData>(),
            services.GetRequiredService<DocumentZoom>(),
            services.GetRequiredService<WindowLayout>(),
            file => UserFiles.SaveAsync(file, services.GetRequiredService<DialogService>(), services.GetRequiredService<ILogger<RememberedPreferences>>())));
        builder.Services.AddSingleton<ISystemClipboard, MauiClipboard>();
        builder.Services.AddSingleton<IApplicationLifetime, MauiApplicationLifetime>();
        builder.Services.AddSingleton<AppWindows>();
        builder.Services.AddSingleton<IWindowOpener>(services => services.GetRequiredService<AppWindows>());
        builder.Services.AddScoped<WindowConnection>();
        builder.Services.AddScoped<IWindowHost>(services => services.GetRequiredService<WindowConnection>());
        builder.Services.AddScoped<IFileDrops>(services => services.GetRequiredService<WindowConnection>());
        builder.Services.AddSingleton<IFileWatcher, FileWatcher>();
        builder.Services.AddSingleton<IFolderWatcher, FolderWatcher>();
        builder.Services.AddSingleton<IShellLauncher, ShellLauncher>();
        builder.Services.AddSingleton<LocalImageServer>();
#if WINDOWS
        builder.Services.AddSingleton<ISystemFileDialogs, Platforms.Windows.WindowsFileDialogs>();
        builder.Services.AddSingleton<IRecycleBin, Platforms.Windows.WindowsRecycleBin>();
        builder.Services.AddSingleton<IFileClipboard, Platforms.Windows.WindowsFileClipboard>();
#endif

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        app.Services.GetRequiredService<UnhandledExceptionLogger>().Register();
        LogStartupErrors(app.Services, configurationResult.Error, loggingResult.Error, editorResult.Error, zoomResult.Error, zoomResult.Settings.ValidationError, spellingResult.Error, savingResult.Error, sessionResult.Error, savedSession.Error);
        return app;
    }

    private static void LogStartupErrors(IServiceProvider services, params string?[] errors)
    {
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(MauiProgram));
        foreach (var error in errors.OfType<string>())
        {
            logger.LogError("{Error}", error);
        }
    }
}
