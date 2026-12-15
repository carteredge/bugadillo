namespace Bugadillo.Core.Files;

// Most recent first, without duplicates, and at most limit entries. Paths compare without regard to case, as
// Windows paths do.
public static class RecentItems
{
    public static IReadOnlyList<string> Add(IReadOnlyList<string> items, string path, int limit) =>
        [path, .. items.Where(item => !SamePath(item, path)).Take(Math.Max(limit, 1) - 1)];

    public static IReadOnlyList<string> Remove(IReadOnlyList<string> items, string path) =>
        items.Where(item => !SamePath(item, path)).ToList();

    public static bool SamePath(string first, string second) =>
        string.Equals(Path.GetFullPath(first), Path.GetFullPath(second), StringComparison.OrdinalIgnoreCase);
}
