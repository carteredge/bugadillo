namespace Bugadillo.Core.Sessions;

// Built-in defaults from the environment file. "Reopen files on start" is a program setting: settings.yaml's
// startup.reopenFiles overrides ReopenFiles.
public sealed class SessionSettings
{
    public const string SectionName = "Session";
    public const string ReopenFilesKey = "startup.reopenFiles";

    public bool ReopenFiles { get; set; } = true;

    // How long after a change the session is recorded, so a burst of changes is written once.
    public int SaveDelayMilliseconds { get; set; } = 1000;

    // How often the session is recorded while the app runs, to keep cursor and scroll positions, which change
    // without notice.
    public int CaptureIntervalSeconds { get; set; } = 30;
}
