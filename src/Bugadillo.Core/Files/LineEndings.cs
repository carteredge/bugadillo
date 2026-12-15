namespace Bugadillo.Core.Files;

public enum LineEnding
{
    Lf,
    CrLf,
}

// What a file on disk uses: None when it has a single line, Mixed when it has both kinds.
public enum DetectedLineEndings
{
    None,
    Lf,
    CrLf,
    Mixed,
}

public static class LineEndings
{
    public static DetectedLineEndings Detect(string text)
    {
        var crLfCount = 0;
        var lfCount = 0;
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] != '\n')
            {
                continue;
            }

            if (index > 0 && text[index - 1] == '\r')
            {
                crLfCount++;
            }
            else
            {
                lfCount++;
            }
        }

        return (lfCount, crLfCount) switch
        {
            (0, 0) => DetectedLineEndings.None,
            (_, 0) => DetectedLineEndings.Lf,
            (0, _) => DetectedLineEndings.CrLf,
            _ => DetectedLineEndings.Mixed,
        };
    }

    // The editor works in LF. A lone CR (classic Mac OS) also becomes LF.
    public static string ToLf(string text) => text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');

    public static string Apply(string lfText, LineEnding ending) =>
        ending == LineEnding.CrLf ? lfText.Replace("\n", "\r\n", StringComparison.Ordinal) : lfText;

    public static LineEnding? AsSingle(DetectedLineEndings detected) => detected switch
    {
        DetectedLineEndings.Lf => LineEnding.Lf,
        DetectedLineEndings.CrLf => LineEnding.CrLf,
        _ => null,
    };
}
