using Bugadillo.Core.Dialogs;
using Bugadillo.Core.Hosting;
using Bugadillo.Core.Tabs;

namespace Bugadillo.Core.Files;

// Where a followed link ended up: the tab now showing the note, and the heading to show in it, if the link names one.
public sealed record FollowedLink(Tab Tab, string Heading);

// Follows a link clicked in the preview or Ctrl + clicked in the editor. Notes open in a new tab beside the one the
// link is in, or switch to a tab already showing them; web links, other files, and folders open as Windows would
// open them; programs and scripts ask first.
public sealed class LinkFollower(Workspace workspace, DialogService dialogs, IShellLauncher shell)
{
    private const string SaveFirstReason = "Links are relative to the note's folder, so the note needs to be saved to follow them.";

    // Null when there's no heading to show.
    public async Task<FollowedLink?> FollowAsync(Tab from, string link)
    {
        var note = from.Document!;
        var target = NoteLinks.Resolve(note.NotePath, link);
        switch (target.Kind)
        {
            case LinkKind.Heading:
                return Heading(from, target.Heading);
            case LinkKind.Note:
                return await workspace.OpenAsync(target.Target, beside: from) && workspace.ActiveTab is { } opened
                    ? Heading(opened, target.Heading)
                    : null;
            case LinkKind.Web or LinkKind.File or LinkKind.Folder:
                await OpenAsync(target.Target);
                return null;
            case LinkKind.Program:
                if (LinkDialogs.ToRunProgram(await dialogs.ShowAsync(LinkDialogs.RunProgram(target.Target))))
                {
                    await OpenAsync(target.Target);
                }

                return null;
            case LinkKind.Missing:
                await dialogs.ShowAsync(LinkDialogs.Missing(target.Target));
                return null;
            case LinkKind.NeedsSavedNote:
                return await note.EnsureSavedAsync(SaveFirstReason) ? await FollowAsync(from, link) : null;
            default:
                await dialogs.ShowAsync(LinkDialogs.Unsupported(link));
                return null;
        }
    }

    private async Task OpenAsync(string target)
    {
        if (!shell.Open(target))
        {
            await dialogs.ShowAsync(LinkDialogs.CouldNotOpen(target));
        }
    }

    private static FollowedLink? Heading(Tab tab, string? heading) =>
        string.IsNullOrEmpty(heading) ? null : new FollowedLink(tab, heading);
}
