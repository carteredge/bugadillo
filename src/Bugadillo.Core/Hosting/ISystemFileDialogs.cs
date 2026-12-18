namespace Bugadillo.Core.Hosting;

// The system's file dialogs. A null answer means the user canceled.
public interface ISystemFileDialogs
{
    Task<string?> PickFileToOpenAsync();

    Task<string?> PickFileToSaveAsync(string suggestedName, string? startFolder);

    Task<string?> PickFolderToOpenAsync();
}
