namespace Bugadillo.Core.Projects;

// The projects open in the app's windows, one per window, so a note can tell which project it belongs to: the open
// project whose folder contains it. A note outside every open project has no project and uses program settings only.
public sealed class OpenProjects
{
    private readonly List<string> roots = [];

    public IReadOnlyList<string> Roots => roots;

    public void Add(string root) => roots.Add(ProjectPaths.Normalize(root));

    public void Remove(string root)
    {
        var index = roots.FindIndex(open => ProjectPaths.Same(open, root));
        if (index >= 0)
        {
            roots.RemoveAt(index);
        }
    }

    // The root of the innermost open project containing the path; null for an untitled note or one outside every open
    // project.
    public string? RootFor(string? path) => path is null
        ? null
        : roots.Where(root => ProjectPaths.IsWithin(path, root)).OrderByDescending(root => root.Length).FirstOrDefault();
}
