using System.Text.Json;
using System.Text.Json.Serialization;
using Bugadillo.Core.Files;
using Bugadillo.Core.Projects;

namespace Bugadillo.Core.Sessions;

public sealed record SessionReadResult(SavedSession? Session, string? Error);

// A JSON file of the app's own state in the user data folder. JSON rather than YAML like the other user files: it's
// nested, written only by the app, and System.Text.Json reads it back into records directly. Writing the same value
// again is skipped, since the state is recorded every few seconds while the app runs.
public abstract class JsonStateFile<T>(string path)
    where T : class
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private readonly SemaphoreSlim writing = new(1, 1);
    private string? lastWritten;

    public string Path => path;

    // Writes run one at a time, so an earlier, slower write can't land after a later one.
    public async Task WriteAsync(T value)
    {
        var text = JsonSerializer.Serialize(value, Options);
        await writing.WaitAsync();
        try
        {
            if (text == lastWritten)
            {
                return;
            }

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(path))!);
            await TextFile.WriteAsync(path, text, LineEnding.Lf, byteOrderMark: false);
            lastWritten = text;
        }
        finally
        {
            writing.Release();
        }
    }

    // Null with no error when there's no file yet; null with the reason when it can't be read or understood.
    protected async Task<(T? Value, string? Error)> ReadValueAsync()
    {
        if (!File.Exists(path))
        {
            return (null, null);
        }

        try
        {
            var text = (await TextFile.ReadAsync(path)).Text;
            var value = JsonSerializer.Deserialize<T>(text, Options);
            lastWritten = text;
            return (value, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return (null, $"'{path}' couldn't be read, so it was ignored: {exception.Message}");
        }
    }
}

// session.json: the windows open when the app last recorded its session.
public sealed class SessionFile(string path) : JsonStateFile<SavedSession>(path)
{
    public const string FileName = "session.json";

    public static SessionFile In(string folder) => new(System.IO.Path.Combine(folder, FileName));

    public async Task<SessionReadResult> ReadAsync()
    {
        var (session, error) = await ReadValueAsync();
        return new SessionReadResult(session is { Windows: not null } ? session : null, error);
    }
}

// projects/<project-id>/state.json: how a project's window was left (its tabs, groups, and expanded folders), so
// opening the project again brings it back. Kept per user, outside the project.
public sealed class ProjectStateFile(string path) : JsonStateFile<SavedWindow>(path)
{
    public const string FolderName = "projects";
    public const string FileName = "state.json";

    public static ProjectStateFile For(string userDataFolder, string projectRoot) =>
        new(System.IO.Path.Combine(userDataFolder, FolderName, ProjectPaths.IdOf(projectRoot), FileName));

    public async Task<SavedWindow?> ReadAsync()
    {
        var (window, _) = await ReadValueAsync();
        return window is { Layout: not null } ? window : null;
    }
}
