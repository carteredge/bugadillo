using System.Text.Json;
using System.Text.Json.Serialization;
using Bugadillo.Core.Files;

namespace Bugadillo.Core.Sessions;

public sealed record SessionReadResult(SavedSession? Session, string? Error);

// session.json in the user data folder. JSON rather than YAML like the other user files: the session is nested,
// written only by the app, and System.Text.Json reads it back into records directly. Writing the same session
// again is skipped, since it's recorded every few seconds while the app runs.
public sealed class SessionFile(string path)
{
    public const string FileName = "session.json";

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

    public static SessionFile In(string folder) => new(System.IO.Path.Combine(folder, FileName));

    // No session and no error when there's no file yet.
    public async Task<SessionReadResult> ReadAsync()
    {
        if (!File.Exists(path))
        {
            return new SessionReadResult(null, null);
        }

        try
        {
            var text = (await TextFile.ReadAsync(path)).Text;
            var session = JsonSerializer.Deserialize<SavedSession>(text, Options);
            lastWritten = text;
            return new SessionReadResult(session is { Windows: not null } ? session : null, null);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            return new SessionReadResult(null, $"The session in '{path}' couldn't be read, so nothing was reopened: {exception.Message}");
        }
    }

    // Writes run one at a time, so an earlier, slower write can't land after a later one.
    public async Task WriteAsync(SavedSession session)
    {
        var text = JsonSerializer.Serialize(session, Options);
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
}
