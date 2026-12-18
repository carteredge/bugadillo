using System.Security.Cryptography;
using System.Text;

namespace Bugadillo.Core.Projects;

// Paths within a project, compared as Windows compares them: without regard to case.
public static class ProjectPaths
{
    public static string Normalize(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    public static bool Same(string first, string second) => string.Equals(Normalize(first), Normalize(second), StringComparison.OrdinalIgnoreCase);

    // The folder itself counts as within it.
    public static bool IsWithin(string path, string folder)
    {
        var full = Normalize(path);
        var root = Normalize(folder);
        if (string.Equals(full, root, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // A drive's root (C:\) keeps its separator when normalized.
        var prefix = Path.EndsInDirectorySeparator(root) ? root : root + Path.DirectorySeparatorChar;
        return full.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    // A stable name for a project's per-user data folder: a hash of its full path, so nothing is written into the
    // project to identify it. See docs/file-structure.md, "User Application Data".
    public static string IdOf(string folder) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Normalize(folder).ToUpperInvariant())))[..16].ToLowerInvariant();
}
