using System.Text;

namespace Bugadillo.Core.Files;

// Text is in LF, as the editor uses it. A file that isn't valid UTF-8 is decoded with replacement characters, so
// saving it back would lose what they replaced.
public sealed record TextFileContent(string Text, DetectedLineEndings LineEndings, bool HasByteOrderMark, bool IsValidUtf8);

public static class TextFile
{
    private static readonly byte[] ByteOrderMark = [0xEF, 0xBB, 0xBF];
    private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);
    private static readonly UTF8Encoding LenientUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: false);

    public static async Task<TextFileContent> ReadAsync(string path)
    {
        var bytes = await File.ReadAllBytesAsync(path);
        return Decode(bytes);
    }

    public static TextFileContent Decode(byte[] bytes)
    {
        var hasByteOrderMark = bytes.AsSpan().StartsWith(ByteOrderMark);
        var body = hasByteOrderMark ? bytes.AsSpan(ByteOrderMark.Length) : bytes.AsSpan();
        string raw;
        var isValid = true;
        try
        {
            raw = StrictUtf8.GetString(body);
        }
        catch (DecoderFallbackException)
        {
            raw = LenientUtf8.GetString(body);
            isValid = false;
        }

        return new TextFileContent(LineEndings.ToLf(raw), LineEndings.Detect(raw), hasByteOrderMark, isValid);
    }

    // Writes to a temporary file beside the target, then moves it over the target, so a crash can't leave a
    // half-written file.
    public static async Task WriteAsync(string path, string lfText, LineEnding ending, bool byteOrderMark)
    {
        var folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var temporary = Path.Combine(folder, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        var content = LenientUtf8.GetBytes(LineEndings.Apply(lfText, ending));
        try
        {
            await using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                if (byteOrderMark)
                {
                    await stream.WriteAsync(ByteOrderMark);
                }

                await stream.WriteAsync(content);
                await stream.FlushAsync();
            }

            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporary))
            {
                File.Delete(temporary);
            }
        }
    }
}
