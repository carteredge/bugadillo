namespace Bugadillo.Core.Hosting;

// Paths of files dropped onto the editor, or onto a folder in the project explorer. The browser side can't see paths,
// so the host reads them from the drop and raises Dropped or DroppedOnExplorer (with the folder the page named).
public interface IFileDrops
{
    event Action<IReadOnlyList<string>>? Dropped;

    event Action<IReadOnlyList<string>, string>? DroppedOnExplorer;
}
