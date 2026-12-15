using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Settings;
using Bugadillo.Tests.Fakes;

namespace Bugadillo.Core.Tests.Settings;

public sealed class YamlSettingsFileTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    [Fact]
    public void Get_ReadsDottedKeys_AndLists()
    {
        var file = YamlSettingsFile.Parse("x.yaml", "saving:\n  autoSave: true\nrecent:\n- a\n- b\n");

        Assert.Equal("true", file.Get("saving.autoSave"));
        Assert.Null(file.Get("saving.missing"));
        Assert.Null(file.Get("saving"));
        Assert.Equal(["a", "b"], file.GetList("recent"));
        Assert.Empty(file.GetList("saving.autoSave"));
        Assert.Null(file.Error);
    }

    [Fact]
    public void Set_KeepsKeysItDoesNotKnow_AndRemoveDropsEmptySections()
    {
        var file = YamlSettingsFile.Parse("x.yaml", "views:\n  defaultFolderView: cards\n");

        file.Set("saving.autoSave", "true");
        file.SetList("recent", ["a"]);
        Assert.Equal("views:\n  defaultFolderView: cards\nsaving:\n  autoSave: true\nrecent:\n- a\n", file.ToText());

        file.Remove("saving.autoSave");
        file.Remove("missing.key");
        file.Remove("views.missing");
        Assert.Equal("views:\n  defaultFolderView: cards\nrecent:\n- a\n", file.ToText());
    }

    [Theory]
    [InlineData("a: [unclosed", "isn't valid YAML")]
    [InlineData("- a list\n", "isn't a YAML mapping")]
    public async Task ABrokenFile_ReadsAsEmpty_AndIsNeverWrittenOver(string text, string error)
    {
        var path = folder.File("x.yaml");
        await File.WriteAllTextAsync(path, text);

        var file = await YamlSettingsFile.LoadAsync(path);
        file.Set("a", "b");

        Assert.Contains(error, file.Error);
        await Assert.ThrowsAsync<InvalidOperationException>(file.SaveAsync);
        Assert.Equal(text, await File.ReadAllTextAsync(path));
    }

    [Fact]
    public async Task Load_OfAMissingOrEmptyFile_IsEmpty_AndSaveCreatesItsFolder()
    {
        var missing = await YamlSettingsFile.LoadAsync(Path.Combine(folder.Path, "sub", "x.yaml"));
        Assert.False(missing.Exists);
        Assert.Null(missing.Error);

        missing.Set("a", "1");
        await missing.SaveAsync();
        Assert.Equal("a: 1\n", await File.ReadAllTextAsync(missing.Path));

        Assert.Null(YamlSettingsFile.Parse("x.yaml", "").Get("a"));
    }

    [Fact]
    public async Task Load_ReportsAFileThatCantBeRead()
    {
        var path = folder.File("locked.yaml");
        await File.WriteAllTextAsync(path, "a: 1");
        await using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        var file = await YamlSettingsFile.LoadAsync(path);

        Assert.Contains("couldn't be read", file.Error);
    }

    public void Dispose() => folder.Dispose();
}

public sealed class NoteSettingsTests
{
    private static readonly SettingDefinitions Definitions = new(new SavingSettings());

    private static YamlSettingsFile Yaml(string text) => YamlSettingsFile.Parse("x.yaml", text);

    [Fact]
    public void BuiltInDefaults_ApplyWhenNothingIsSet()
    {
        var settings = NoteSettings.Resolve(Definitions, program: null, project: null);

        Assert.False(settings.AutoSave);
        Assert.Equal(TimeSpan.FromSeconds(1), settings.Delay);
        Assert.Equal(TimeSpan.FromSeconds(60), settings.MaximumInterval);
        Assert.True(settings.SaveOnFocusLoss);
        Assert.True(settings.RecoveryCopies);
        Assert.Equal(LineEnding.Lf, settings.LineEnding);
        Assert.Equal(FootnoteDeletionBehavior.Comment, settings.FootnoteDeletion);
        Assert.Equal(TableCellSeparator.Space, settings.TableCellSeparator);
        Assert.Equal(6, settings.LowestTitleHeadingLevel);
        Assert.All(settings.All, setting => Assert.Equal(SettingSource.BuiltIn, setting.Source));
        Assert.Empty(settings.Problems);
    }

    [Fact]
    public void TheProjectOverridesTheProgram_WhichOverridesTheDefault()
    {
        var program = Yaml("saving:\n  autoSave: true\n  lineEnding: CRLF\nfootnotes:\n  onDelete: delete\n");
        var project = Yaml("saving:\n  autoSave: false\nclearFormatting:\n  tableCellSeparator: tab\nfootnotes:\n  onDelete: nothing\nnotes:\n  lowestTitleHeadingLevel: 2\n");

        var settings = NoteSettings.Resolve(Definitions, program, project);

        Assert.False(settings.AutoSave);
        Assert.Equal(SettingSource.Project, settings[SettingDefinitions.AutoSave].Source);
        Assert.Equal("true", settings[SettingDefinitions.AutoSave].InheritedValue);
        Assert.Equal(LineEnding.CrLf, settings.LineEnding);
        Assert.Equal(SettingSource.Program, settings[SettingDefinitions.LineEnding].Source);
        Assert.Equal(TableCellSeparator.Tab, settings.TableCellSeparator);
        Assert.Equal(TableCellSeparator.AlignedSpaces,
            NoteSettings.Resolve(Definitions, Yaml("clearFormatting:\n  tableCellSeparator: aligned\n"), null).TableCellSeparator);
        Assert.Equal(FootnoteDeletionBehavior.Nothing, settings.FootnoteDeletion);
        Assert.Equal(2, settings.LowestTitleHeadingLevel);
        Assert.Equal(FootnoteDeletionBehavior.Delete, NoteSettings.Resolve(Definitions, program, null).FootnoteDeletion);
    }

    [Fact]
    public void InvalidValues_AreSkipped_AndReported()
    {
        var program = Yaml("saving:\n  delayMilliseconds: 5\n");
        var project = Yaml("saving:\n  autoSave: maybe\n  maximumIntervalSeconds: 30\n");

        var settings = NoteSettings.Resolve(Definitions, program, project);

        Assert.Equal(TimeSpan.FromSeconds(1), settings.Delay);
        Assert.False(settings.AutoSave);
        Assert.Equal(TimeSpan.FromSeconds(30), settings.MaximumInterval);
        Assert.Equal(2, settings.Problems.Count);
        Assert.Contains(settings.Problems, problem => problem.Contains("saving.autoSave: maybe"));
    }

    [Theory]
    [InlineData("0")]
    [InlineData("7")]
    public void TitleHeadingLevels_OutsideOneToSix_AreSkipped(string level)
    {
        var settings = NoteSettings.Resolve(Definitions, null, Yaml($"notes:\n  lowestTitleHeadingLevel: {level}\n"));

        Assert.Equal(6, settings.LowestTitleHeadingLevel);
        Assert.Single(settings.Problems);
    }

    [Fact]
    public void AnInvalidEnvironmentDefault_FallsBackToAValidValue()
    {
        var definitions = new SettingDefinitions(new SavingSettings { LineEnding = "cr", DelayMilliseconds = 1 });

        var settings = NoteSettings.Resolve(definitions, null, null);

        Assert.Equal(LineEnding.Lf, settings.LineEnding);
        Assert.Equal(TimeSpan.FromMilliseconds(100), settings.Delay);
        Assert.Equal(2, settings.Problems.Count);
    }

    [Fact]
    public void Definitions_ValidateAndNormalizeValues()
    {
        var autoSave = Definitions.Find(SettingDefinitions.AutoSave);
        var delay = Definitions.Find(SettingDefinitions.DelayMilliseconds);
        var lineEnding = Definitions.Find(SettingDefinitions.LineEnding);

        Assert.Equal("true", autoSave.Normalize("True"));
        Assert.False(autoSave.IsValid("yes"));
        Assert.False(autoSave.IsValid(null));
        Assert.Equal("250", delay.Normalize("0250"));
        Assert.False(delay.IsValid("60001"));
        Assert.Equal("crlf", lineEnding.Normalize("CrLf"));
        Assert.False(lineEnding.IsValid("cr"));
    }

    [Fact]
    public void NumberRanges_ComeFromTheEnvironmentFile()
    {
        var definitions = new SettingDefinitions(new SavingSettings { ShortestDelayMilliseconds = 500, LongestMaximumIntervalSeconds = 120 });

        Assert.Equal(500, definitions.Find(SettingDefinitions.DelayMilliseconds).Minimum);
        Assert.Equal(120, definitions.Find(SettingDefinitions.MaximumIntervalSeconds).Maximum);
    }
}

public sealed class UserDataTests : IDisposable
{
    private readonly TemporaryFolder folder = new();

    [Fact]
    public async Task Load_ReadsBothFiles_AndReportsTheirProblems()
    {
        await File.WriteAllTextAsync(folder.File("settings.yaml"), "zoom:\n  percent: 120\neditor:\n  wordWrap: false\n");
        await File.WriteAllTextAsync(folder.File("state.yaml"), "[broken");

        var userData = await UserData.LoadAsync(folder.Path);

        Assert.Equal(120, UserData.ReadNumber(userData.Settings, UserData.ZoomKey));
        Assert.False(UserData.ReadBool(userData.Settings, UserData.WordWrapKey));
        Assert.Null(UserData.ReadBool(userData.State, UserData.StatusBarKey));
        Assert.Single(userData.Problems);
        Assert.Equal(Path.Combine(folder.Path, "recovery"), userData.RecoveryFolder);
    }

    [Fact]
    public async Task Write_StoresValuesAsYamlWritesThem()
    {
        var userData = await UserData.LoadAsync(folder.Path);

        UserData.WriteBool(userData.State, UserData.StatusBarKey, false);
        UserData.WriteNumber(userData.Settings, UserData.ZoomKey, 90);

        Assert.Equal("false", userData.State.Get(UserData.StatusBarKey));
        Assert.Equal("90", userData.Settings.Get(UserData.ZoomKey));
    }

    public void Dispose() => folder.Dispose();
}
