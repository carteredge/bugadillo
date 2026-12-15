namespace Bugadillo.Core.Hosting;

// Paths of files dropped onto the editor. The browser side can't see paths, so the host reads them from the
// drop and raises Dropped.
public interface IFileDrops
{
    event Action<IReadOnlyList<string>>? Dropped;
}
