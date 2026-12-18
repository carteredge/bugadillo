using Bugadillo.Core.Documents;
using Bugadillo.Core.Projects;
using Bugadillo.Core.Settings;
using Bugadillo.Core.Spelling;
using Bugadillo.Tests.Fakes;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bugadillo.Core.Tests.Spelling;

public sealed class SpellcheckSettingsTests : IAsyncLifetime
{
    private WorkspaceHarness harness = null!;

    public async Task InitializeAsync()
    {
        harness = await WorkspaceHarness.CreateAsync();
        await harness.StartAsync();
    }

    public Task DisposeAsync()
    {
        harness.Dispose();
        return Task.CompletedTask;
    }

    private async Task<NoteDocument> OpenAsync(string name, string? projectFile = null)
    {
        var folder = Path.Combine(harness.Notes.Path, Path.GetFileNameWithoutExtension(name));
        Directory.CreateDirectory(folder);
        harness.Projects.Add(folder);
        if (projectFile is not null)
        {
            await File.WriteAllTextAsync(Path.Combine(folder, ProjectFile.FileName), projectFile);
        }

        var path = Path.Combine(folder, name);
        await File.WriteAllTextAsync(path, "# Note");
        return await harness.OpenAsync(path);
    }

    [Fact]
    public void Defaults_CheckUSEnglish_SkippingOnlyWordsWithDigits()
    {
        harness.Workspace.NewNote();

        Assert.True(harness.Note.Settings.Spellcheck);
        Assert.Equal(SpellingOptions.Default, harness.Note.Settings.Spelling);
    }

    [Fact]
    public void AnUnknownLanguage_FallsBackToUSEnglish()
    {
        Assert.Equal(SpellingLanguages.Default, SpellingLanguages.Find("tlh"));
        Assert.Equal(SpellingLanguages.Default, SpellingLanguages.Find("EN-us"));
    }

    [Fact]
    public async Task ChangingTheProjectSetting_IsReported_ForTheOpenNote()
    {
        var note = await OpenAsync("a.md");
        var reports = 0;
        note.SpellcheckSettingChanged += () => reports++;
        var settings = new ProjectSettingsEditor(note, harness.Dialogs, harness.OpenNotes, NullLogger.Instance);

        await settings.SetAsync(SettingDefinitions.FootnoteOnDelete, "delete");
        await settings.SetAsync(SettingDefinitions.Spellcheck, "false");
        await settings.SetAsync(SettingDefinitions.Spellcheck, "false");

        Assert.Equal(1, reports);
    }

    [Fact]
    public async Task OpeningANoteWhoseProjectTurnsSpellcheckOff_IsNotAChange()
    {
        var reports = 0;
        harness.Workspace.Changed += () =>
        {
            if (harness.Workspace.ActiveNote is { } note)
            {
                note.SpellcheckSettingChanged += () => reports++;
            }
        };

        var off = await OpenAsync("a.md", "spellcheck:\n  enabled: false\n");
        var on = await OpenAsync("b.md");

        Assert.Equal(0, reports);
        Assert.False(off.Settings.Spellcheck);
        Assert.True(on.Settings.Spellcheck);
    }
}
