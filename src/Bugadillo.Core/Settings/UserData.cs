using System.Globalization;

namespace Bugadillo.Core.Settings;

// The user's settings.yaml (program settings) and state.yaml (recent items, window layout, remembered answers)
// in the application data folder. See docs/file-structure.md, "User Application Data".
public sealed class UserData
{
    public const string WordWrapKey = "editor.wordWrap";
    public const string ZoomKey = "zoom.percent";
    public const string RecentFilesKey = "recentFiles";
    public const string RecentProjectsKey = "recentProjects";
    public const string StatusBarKey = "window.statusBar";
    public const string ExplorerKey = "window.explorer";
    public const string ExplorerWidthKey = "window.explorerWidth";
    public const string ShowAllFilesKey = "explorer.showAllFiles";
    public const string LineEndingAnswerKey = "doNotAsk.lineEndings";
    public const string MixedLineEndingAnswerKey = "doNotAsk.mixedLineEndings";
    public const string RecycleWithoutAskingKey = "doNotAsk.moveToRecycleBin";
    public const string DeleteWithoutAskingKey = "doNotAsk.deletePermanently";

    private UserData(string folder, YamlSettingsFile settings, YamlSettingsFile state)
    {
        Folder = folder;
        Settings = settings;
        State = state;
    }

    public string Folder { get; }

    public YamlSettingsFile Settings { get; }

    public YamlSettingsFile State { get; }

    public string RecoveryFolder => Path.Combine(Folder, "recovery");

    public IEnumerable<string> Problems => new[] { Settings.Error, State.Error }.OfType<string>();

    public static async Task<UserData> LoadAsync(string folder) => new(
        folder,
        await YamlSettingsFile.LoadAsync(Path.Combine(folder, "settings.yaml")),
        await YamlSettingsFile.LoadAsync(Path.Combine(folder, "state.yaml")));

    public static bool? ReadBool(YamlSettingsFile file, string key) =>
        bool.TryParse(file.Get(key), out var value) ? value : null;

    public static int? ReadNumber(YamlSettingsFile file, string key) =>
        int.TryParse(file.Get(key), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : null;

    public static void WriteBool(YamlSettingsFile file, string key, bool value) => file.Set(key, value ? "true" : "false");

    public static void WriteNumber(YamlSettingsFile file, string key, int value) => file.Set(key, value.ToString(CultureInfo.InvariantCulture));
}
