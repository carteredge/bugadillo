using Bugadillo.Core.Dialogs;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Settings;

// Writes a settings file (settings.yaml, state.yaml, or a project file), reporting a failure in a dialog.
public static class UserFiles
{
    public static async Task<bool> SaveAsync(YamlSettingsFile file, DialogService dialogs, ILogger logger)
    {
        try
        {
            await file.SaveAsync();
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            logger.LogError(exception, "Couldn't write {Path}.", file.Path);
            await dialogs.ShowAsync(FileDialogs.Message("Couldn't Save Settings", $"\"{file.Path}\" couldn't be written: {exception.Message}"));
            return false;
        }
    }
}
