namespace Bugadillo.App;

public static class EnvironmentFiles
{
    private static readonly string[] ResourceNames = ["environment.json", "environment.Debug.json"];

    public static IEnumerable<Stream> Open()
    {
        var assembly = typeof(EnvironmentFiles).Assembly;
        foreach (var resourceName in ResourceNames)
        {
            var stream = assembly.GetManifestResourceStream(resourceName);
            if (stream is not null)
            {
                yield return stream;
            }
        }
    }
}
