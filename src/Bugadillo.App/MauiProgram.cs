using Microsoft.Extensions.Logging;
using Bugadillo.Core.Configuration;
using Bugadillo.Core.Logging;
using Bugadillo.Core.Markdown;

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

#if DEBUG
        builder.Services.AddBlazorWebViewDeveloperTools();
        builder.Logging.AddDebug();
#endif

        var app = builder.Build();
        app.Services.GetRequiredService<UnhandledExceptionLogger>().Register();
        LogStartupErrors(app.Services, configurationResult.Error, loggingResult.Error, editorResult.Error);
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
