using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Documents;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Settings;

// Changes made on the Project Settings page. Each change is written at once. The project file is created beside
// the note only when a setting first differs from what the project would inherit; an untitled note is saved
// first, so the file has a folder. Setting a value back to the inherited one removes the override, and restoring
// all defaults removes every override while keeping the rest of the file. Other open notes in the same folder pick
// up the change too.
public sealed class ProjectSettingsEditor(NoteDocument note, DialogService dialogs, OpenNotes notes, ILogger logger)
{
    private const string VersionKey = "version";
    private const string CurrentVersion = "1";
    private const string SaveFirstReason = "Project settings are kept in a project file next to the note, so the note needs a folder.";

    public Task<bool> SetAsync(string key, string value) => SetAsync(key, value, keepWhenInherited: false);

    // Writes the value into the project even when it matches what the project would inherit, so the project keeps
    // its own value. File > Auto Save uses this once the project sets Auto Save.
    public Task<bool> SetInProjectAsync(string key, string value) => SetAsync(key, value, keepWhenInherited: true);

    private async Task<bool> SetAsync(string key, string value, bool keepWhenInherited)
    {
        var definition = note.Definitions.Find(key);
        if (!definition.IsValid(value))
        {
            return false;
        }

        var normalized = definition.Normalize(value);
        var current = note.Settings[key];
        if (normalized == current.InheritedValue && !keepWhenInherited)
        {
            return await ResetAsync(key);
        }

        if (normalized == current.Value && current.Source == SettingSource.Project)
        {
            return true;
        }

        if (!await note.EnsureSavedAsync(SaveFirstReason) || await note.ProjectFileAsync() is not { } project || !await IsWritableAsync(project))
        {
            return false;
        }

        if (!project.Exists)
        {
            project.Set(VersionKey, CurrentVersion);
        }

        project.Set(key, normalized);
        return await WriteAsync(project);
    }

    public async Task<bool> ResetAsync(string key)
    {
        var project = note.Project;
        if (project is null || !project.Exists || project.Get(key) is null)
        {
            return true;
        }

        if (!await IsWritableAsync(project))
        {
            return false;
        }

        project.Remove(key);
        return await WriteAsync(project);
    }

    // Invalid values the project sets count too, so restoring clears them as well.
    public bool HasProjectSettings => SetKeys(note.Project).Count > 0;

    public async Task<bool> RestoreAllDefaultsAsync()
    {
        var project = note.Project;
        var keys = SetKeys(project);
        if (keys.Count == 0)
        {
            return true;
        }

        if (!SettingsDialogs.ToRestoreAllDefaults(await dialogs.ShowAsync(SettingsDialogs.RestoreAllDefaults())))
        {
            return false;
        }

        foreach (var key in keys)
        {
            project!.Remove(key);
        }

        return await WriteAsync(project!);
    }

    private List<string> SetKeys(YamlSettingsFile? project) => project is { Exists: true }
        ? note.Definitions.Project.Select(definition => definition.Key).Where(key => project.Get(key) is not null).ToList()
        : [];

    private async Task<bool> IsWritableAsync(YamlSettingsFile project)
    {
        if (project.Error is null)
        {
            return true;
        }

        await dialogs.ShowAsync(FileDialogs.Message("Project File Not Changed", $"{project.Error} Fix or remove it to change project settings here."));
        return false;
    }

    private async Task<bool> WriteAsync(YamlSettingsFile project)
    {
        if (await UserFiles.SaveAsync(project, dialogs, logger))
        {
            note.ApplySettings();
            foreach (var sibling in notes.All.Where(other => other != note && other.SharesProjectWith(note)).ToList())
            {
                await sibling.RefreshProjectAsync();
            }

            return true;
        }

        await note.ReloadProjectAsync();
        return false;
    }
}
