using System.Globalization;
using Bugadillo.Core.Files;
using Bugadillo.Core.Markdown;
using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Settings;

public enum SettingSource
{
    BuiltIn,
    Program,
    Project,
}

public sealed record ResolvedSetting(SettingDefinition Definition, string Value, SettingSource Source, string InheritedValue);

// The settings that apply to the open note: the project's value if it sets a valid one, otherwise the program's,
// otherwise the built-in default. Invalid values are skipped and reported in Problems.
public sealed class NoteSettings
{
    private readonly Dictionary<string, ResolvedSetting> resolved;

    private readonly SettingDefinitions definitions;

    private NoteSettings(SettingDefinitions definitions, Dictionary<string, ResolvedSetting> resolved, IReadOnlyList<string> problems)
    {
        this.definitions = definitions;
        this.resolved = resolved;
        Problems = problems;
    }

    public IReadOnlyList<string> Problems { get; }

    public bool AutoSave => Toggle(SettingDefinitions.AutoSave);

    public TimeSpan Delay => TimeSpan.FromMilliseconds(Number(SettingDefinitions.DelayMilliseconds));

    public TimeSpan MaximumInterval => TimeSpan.FromSeconds(Number(SettingDefinitions.MaximumIntervalSeconds));

    public bool SaveOnFocusLoss => Toggle(SettingDefinitions.SaveOnFocusLoss);

    public bool SaveOnTabSwitch => Toggle(SettingDefinitions.SaveOnTabSwitch);

    public bool RecoveryCopies => Toggle(SettingDefinitions.RecoveryCopies);

    public LineEnding LineEnding => Value(SettingDefinitions.LineEnding) == "crlf" ? LineEnding.CrLf : LineEnding.Lf;

    public FootnoteDeletionBehavior FootnoteDeletion => Value(SettingDefinitions.FootnoteOnDelete) switch
    {
        "delete" => FootnoteDeletionBehavior.Delete,
        "nothing" => FootnoteDeletionBehavior.Nothing,
        _ => FootnoteDeletionBehavior.Comment,
    };

    public TableCellSeparator TableCellSeparator => Value(SettingDefinitions.TableCellSeparator) switch
    {
        "aligned" => TableCellSeparator.AlignedSpaces,
        "tab" => TableCellSeparator.Tab,
        _ => TableCellSeparator.Space,
    };

    public int LowestTitleHeadingLevel => Number(SettingDefinitions.LowestTitleHeadingLevel);

    public bool Spellcheck => Toggle(SettingDefinitions.Spellcheck);

    public SpellingOptions Spelling => new(
        SpellingLanguages.Find(Value(SettingDefinitions.SpellcheckLanguage)),
        Toggle(SettingDefinitions.SpellcheckSkipWordsWithDigits),
        Toggle(SettingDefinitions.SpellcheckSkipAllCaps),
        Toggle(SettingDefinitions.SpellcheckSkipComments),
        Toggle(SettingDefinitions.SpellcheckSkipFrontMatter),
        Toggle(SettingDefinitions.SpellcheckSkipAddresses));

    public IReadOnlyList<ResolvedSetting> All => definitions.Project.Select(definition => resolved[definition.Key]).ToList();

    public ResolvedSetting this[string key] => resolved[key];

    public static NoteSettings Resolve(SettingDefinitions definitions, YamlSettingsFile? program, YamlSettingsFile? project)
    {
        var problems = new List<string>();
        var resolved = new Dictionary<string, ResolvedSetting>();
        foreach (var definition in definitions.Project)
        {
            var builtIn = definitions.BuiltInDefaults[definition.Key];
            var builtInValue = definition.IsValid(builtIn)
                ? definition.Normalize(builtIn)
                : Fallback(definition, problems, "the environment file");
            var inherited = ValidOrNull(definition, program, problems) ?? builtInValue;
            var programSets = ValidOrNull(definition, program, problems: null) is not null;
            var projectValue = ValidOrNull(definition, project, problems);
            resolved[definition.Key] = projectValue is not null
                ? new ResolvedSetting(definition, projectValue, SettingSource.Project, inherited)
                : new ResolvedSetting(definition, inherited, programSets ? SettingSource.Program : SettingSource.BuiltIn, inherited);
        }

        return new NoteSettings(definitions, resolved, problems);
    }

    private static string? ValidOrNull(SettingDefinition definition, YamlSettingsFile? file, List<string>? problems)
    {
        var value = file?.Get(definition.Key);
        if (value is null)
        {
            return null;
        }

        if (definition.IsValid(value))
        {
            return definition.Normalize(value);
        }

        problems?.Add($"'{definition.Key}: {value}' in '{file!.Path}' isn't a valid value, so it's ignored.");
        return null;
    }

    private static string Fallback(SettingDefinition definition, List<string> problems, string source)
    {
        problems.Add($"The default for '{definition.Key}' in {source} isn't valid, so '{FirstValid(definition)}' is used.");
        return FirstValid(definition);
    }

    private static string FirstValid(SettingDefinition definition) => definition.Kind switch
    {
        SettingKind.Toggle => "false",
        SettingKind.Number => definition.Minimum.ToString(CultureInfo.InvariantCulture),
        _ => definition.Choices![0].Value,
    };

    private string Value(string key) => resolved[key].Value;

    private bool Toggle(string key) => Value(key) == "true";

    private int Number(string key) => int.Parse(Value(key), CultureInfo.InvariantCulture);
}
