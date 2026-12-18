namespace Bugadillo.Core.Dialogs;

// The dialogs following a link asks, and how their answers turn into values.
public static class LinkDialogs
{
    private const string Run = "run";
    private const string Cancel = "cancel";

    public static DialogRequest RunProgram(string path) => RunProgramQuestion($"This link runs \"{Path.GetFileName(path)}\" ({path}). Run it only if you trust where this note came from.");

    // Opening a program from the project explorer.
    public static DialogRequest RunProjectProgram(string path) =>
        RunProgramQuestion($"This runs \"{Path.GetFileName(path)}\" ({path}). Run it only if you trust where this project came from.");

    private static DialogRequest RunProgramQuestion(string message) => new(
        "Run a Program?",
        message,
        [new(Run, "Run"), new(Cancel, "Cancel", IsDefault: true)]);

    public static bool ToRunProgram(DialogResult? result) => result?.Choice == Run;

    public static DialogRequest Missing(string path) =>
        FileDialogs.Message("File Not Found", $"\"{path}\" doesn't exist.");

    public static DialogRequest Unsupported(string link) =>
        FileDialogs.Message("Link Not Opened", $"Bugadillo only opens web, email, and file links, so \"{link}\" wasn't opened.");

    public static DialogRequest CouldNotOpen(string target) =>
        FileDialogs.Message("Couldn't Open Link", $"Windows couldn't open \"{target}\".");

    public static DialogRequest HeadingNotFound(string heading) =>
        FileDialogs.Message("Heading Not Found", $"The note has no heading \"#{heading}\".");
}
