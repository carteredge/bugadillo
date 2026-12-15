using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Bugadillo.Core.Files;

// Which note a recovery copy belongs to: a saved note by its path, an untitled one by an ID made when it was
// created.
public sealed record RecoveryKey(string? NotePath, string Id)
{
    public static RecoveryKey ForNote(string path) =>
        new(path, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(path).ToUpperInvariant())))[..32]);

    public static RecoveryKey ForUntitled() => new(null, "untitled-" + Guid.NewGuid().ToString("N"));
}

public sealed record RecoveryCopy(RecoveryKey Key, string Text, DateTimeOffset SavedAt);

// Copies of unsaved work, kept in the application data folder. Each copy is a Markdown file with a small YAML
// file beside it naming the note it belongs to. Copies left at startup mean the app didn't close normally, since
// saving or closing a note without saving deletes its copy.
public sealed class RecoveryStore(string folder)
{
    private const string TextExtension = ".md";
    private const string InformationExtension = ".yaml";
    private const string PathKey = "path";
    private const string SavedKey = "saved";

    public async Task WriteAsync(RecoveryKey key, string text, DateTimeOffset now)
    {
        Directory.CreateDirectory(folder);
        await TextFile.WriteAsync(TextPath(key), text, LineEnding.Lf, byteOrderMark: false);
        var information = Settings.YamlSettingsFile.Parse(InformationPath(key), "");
        information.Set(PathKey, key.NotePath ?? "");
        information.Set(SavedKey, now.ToString("O", CultureInfo.InvariantCulture));
        await information.SaveAsync();
    }

    public void Delete(RecoveryKey key)
    {
        foreach (var path in new[] { TextPath(key), InformationPath(key) }.Where(File.Exists))
        {
            File.Delete(path);
        }
    }

    public async Task<RecoveryCopy?> NewestAsync()
    {
        if (!Directory.Exists(folder))
        {
            return null;
        }

        RecoveryCopy? newest = null;
        foreach (var informationPath in Directory.EnumerateFiles(folder, "*" + InformationExtension))
        {
            var copy = await ReadAsync(informationPath);
            if (copy is not null && (newest is null || copy.SavedAt > newest.SavedAt))
            {
                newest = copy;
            }
        }

        return newest;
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
        return new RecoveryCopy(key, (await TextFile.ReadAsync(textPath)).Text, savedAt);
    }

    private string TextPath(RecoveryKey key) => Path.Combine(folder, key.Id + TextExtension);

    private string InformationPath(RecoveryKey key) => Path.Combine(folder, key.Id + InformationExtension);
}
