using System.Globalization;

namespace Bugadillo.Core.Files;

// Which note a recovery copy belongs to: its path, or null for an untitled note, and an ID made when the note was
// opened or created. Every opening gets its own ID, so a copy can't be overwritten by another copy of the same file,
// such as one written while an older copy waits in the recovery tab.
public sealed record RecoveryKey(string? NotePath, string Id)
{
    public static RecoveryKey For(string? notePath) => new(notePath, Guid.NewGuid().ToString("N"));
}

// IsUnedited marks the copy of a note whose file is gone but which has no unsaved edits: it's kept only so the note's
// tab can come back crossed out (docs/design.md, "Opening and saving").
public sealed record RecoveryCopy(RecoveryKey Key, string Text, DateTimeOffset SavedAt, bool IsUnedited = false);

// Copies of unsaved work, kept in the application data folder. Each copy is a Markdown file with a small YAML
// file beside it naming the note it belongs to. Copies left at startup mean the app didn't close normally, since
// saving or closing a note without saving deletes its copy.
public sealed class RecoveryStore(string folder)
{
    private const string TextExtension = ".md";
    private const string InformationExtension = ".yaml";
    private const string PathKey = "path";
    private const string SavedKey = "saved";
    private const string UneditedKey = "unedited";

    public Task WriteAsync(RecoveryCopy copy) => WriteAsync(copy.Key, copy.Text, copy.SavedAt, copy.IsUnedited);

    public async Task WriteAsync(RecoveryKey key, string text, DateTimeOffset now, bool isUnedited = false)
    {
        Directory.CreateDirectory(folder);
        await TextFile.WriteAsync(TextPath(key), text, LineEnding.Lf, byteOrderMark: false);
        var information = Settings.YamlSettingsFile.Parse(InformationPath(key), "");
        information.Set(PathKey, key.NotePath ?? "");
        information.Set(SavedKey, now.ToString("O", CultureInfo.InvariantCulture));
        if (isUnedited)
        {
            information.Set(UneditedKey, "true");
        }
        await information.SaveAsync();
    }

    public void Delete(RecoveryKey key)
    {
        foreach (var path in new[] { TextPath(key), InformationPath(key) }.Where(File.Exists))
        {
            File.Delete(path);
        }
    }

    // Every copy that can be read, newest first.
    public async Task<IReadOnlyList<RecoveryCopy>> AllAsync()
    {
        if (!Directory.Exists(folder))
        {
            return [];
        }

        var copies = new List<RecoveryCopy>();
        foreach (var informationPath in Directory.EnumerateFiles(folder, "*" + InformationExtension))
        {
            if (await ReadAsync(informationPath) is { } copy)
            {
                copies.Add(copy);
            }
        }

        return copies.OrderByDescending(copy => copy.SavedAt).ToList();
    }

    private async Task<RecoveryCopy?> ReadAsync(string informationPath)
    {
        var textPath = Path.ChangeExtension(informationPath, TextExtension);
        if (!File.Exists(textPath))
        {
            return null;
        }

        var information = await Settings.YamlSettingsFile.LoadAsync(informationPath);
        if (!DateTimeOffset.TryParse(information.Get(SavedKey), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var savedAt))
        {
            return null;
        }

        var notePath = information.Get(PathKey);
        var key = new RecoveryKey(string.IsNullOrEmpty(notePath) ? null : notePath, Path.GetFileNameWithoutExtension(informationPath));
        var isUnedited = information.Get(UneditedKey) == "true";
        return new RecoveryCopy(key, (await TextFile.ReadAsync(textPath)).Text, savedAt, isUnedited);
    }

    private string TextPath(RecoveryKey key) => Path.Combine(folder, key.Id + TextExtension);

    private string InformationPath(RecoveryKey key) => Path.Combine(folder, key.Id + InformationExtension);
}
