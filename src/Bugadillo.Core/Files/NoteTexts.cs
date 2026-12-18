using Bugadillo.Core.Documents;
using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Files;

// A note's text as the user sees it: an open note's current text, with unsaved changes, otherwise the file's.
public sealed class NoteTexts(OpenNotes notes, ILogger<NoteTexts> logger)
{
    // Null if the file can't be read.
    public async Task<string?> ReadAsync(string path)
    {
        if (notes.Find(path) is { } open)
        {
            return open.Text.Text;
        }

        try
        {
            return (await TextFile.ReadAsync(path)).Text;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(exception, "Couldn't read {Path} for its title or headings.", path);
            return null;
        }
    }
}
