namespace Bugadillo.Core.Settings;

// Built-in defaults from the environment file. Program settings (settings.yaml) and project settings
// (project.bdproj) override them.
public sealed class SavingSettings
{
    public const string SectionName = "Saving";

    public bool AutoSave { get; set; }

    public int DelayMilliseconds { get; set; } = 1000;

    public int MaximumIntervalSeconds { get; set; } = 60;

    public bool SaveOnFocusLoss { get; set; } = true;

    public bool SaveOnTabSwitch { get; set; } = true;

    public bool RecoveryCopies { get; set; } = true;

    public string LineEnding { get; set; } = "lf";

    public int RecentItemLimit { get; set; } = 10;

    // The ranges the settings page and settings files accept.
    public int ShortestDelayMilliseconds { get; set; } = 100;

    public int LongestDelayMilliseconds { get; set; } = 60_000;

    public int ShortestMaximumIntervalSeconds { get; set; } = 1;

    public int LongestMaximumIntervalSeconds { get; set; } = 3600;
}
