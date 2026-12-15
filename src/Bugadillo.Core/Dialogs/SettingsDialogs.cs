namespace Bugadillo.Core.Dialogs;

// The dialogs the Project Settings page asks, and how their answers turn into values. A null answer means cancelled.
public static class SettingsDialogs
{
    private const string Restore = "restore";
    private const string Cancel = "cancel";

    public static DialogRequest RestoreAllDefaults() => new(
        "Restore All Defaults",
        "Remove every setting this project sets, so it uses the defaults?",
        [new(Restore, "Restore All Defaults"), new(Cancel, "Cancel", IsDefault: true)]);

    public static bool ToRestoreAllDefaults(DialogResult? result) => result?.Choice == Restore;
}
