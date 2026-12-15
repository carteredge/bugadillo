using System.Globalization;
using Bugadillo.Core.Files;
using Bugadillo.Core.Spelling;

namespace Bugadillo.Core.Settings;

public enum SettingKind
{
    Toggle,
    Number,
    Choice,
}

public sealed record SettingChoice(string Value, string Label);

// One setting as it appears in settings.yaml and project.bdproj (Key) and on the settings page.
public sealed record SettingDefinition(
    string Key,
    string Section,
    string Label,
    SettingKind Kind,
    string? Description = null,
    IReadOnlyList<SettingChoice>? Choices = null,
    int Minimum = 0,
    int Maximum = 0)
{
    public bool IsValid(string? value) => value is not null && Kind switch
    {
        SettingKind.Toggle => bool.TryParse(value, out _),
        SettingKind.Number => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) && number >= Minimum && number <= Maximum,
        _ => Choices!.Any(choice => string.Equals(choice.Value, value, StringComparison.OrdinalIgnoreCase)),
    };

    // Values are stored as YAML writes them: lowercase booleans and choices, invariant numbers.
    public string Normalize(string value) => Kind switch
    {
        SettingKind.Toggle => bool.Parse(value) ? "true" : "false",
        SettingKind.Number => int.Parse(value, NumberStyles.Integer, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture),
        _ => Choices!.First(choice => string.Equals(choice.Value, value, StringComparison.OrdinalIgnoreCase)).Value,
    };
}

// The settings a project can override, in the order the Project Settings page shows them. Only settings the app
// uses are listed; others join as their features arrive. Number ranges come from the environment file.
public sealed class SettingDefinitions(SavingSettings saving)
{
    public const string AutoSave = "saving.autoSave";
    public const string DelayMilliseconds = "saving.delayMilliseconds";
    public const string MaximumIntervalSeconds = "saving.maximumIntervalSeconds";
    public const string SaveOnFocusLoss = "saving.saveOnFocusLoss";
    public const string SaveOnTabSwitch = "saving.saveOnTabSwitch";
    public const string RecoveryCopies = "saving.recoveryCopies";
    public const string LineEnding = "saving.lineEnding";
    public const string FootnoteOnDelete = "footnotes.onDelete";
    public const string TableCellSeparator = "clearFormatting.tableCellSeparator";
    public const string LowestTitleHeadingLevel = "notes.lowestTitleHeadingLevel";
    public const string Spellcheck = "spellcheck.enabled";
    public const string SpellcheckLanguage = "spellcheck.language";
    public const string SpellcheckSkipWordsWithDigits = "spellcheck.skipWordsWithDigits";
    public const string SpellcheckSkipAllCaps = "spellcheck.skipAllCaps";
    public const string SpellcheckSkipComments = "spellcheck.skipComments";
    public const string SpellcheckSkipFrontMatter = "spellcheck.skipFrontMatter";
    public const string SpellcheckSkipAddresses = "spellcheck.skipAddresses";

    public IReadOnlyList<SettingDefinition> Project { get; } =
    [
        new(LowestTitleHeadingLevel, "Notes", "Lowest title heading level", SettingKind.Number,
            "A note's title is its first heading at this level or higher (1 is H1); without one, the file name is used.",
            Minimum: NoteTitle.HighestHeadingLevel, Maximum: NoteTitle.LowestHeadingLevel),
        new(AutoSave, "Saving", "Auto Save", SettingKind.Toggle),
        new(DelayMilliseconds, "Saving", "Auto save delay after typing stops (milliseconds)", SettingKind.Number,
            Minimum: saving.ShortestDelayMilliseconds, Maximum: saving.LongestDelayMilliseconds),
        new(MaximumIntervalSeconds, "Saving", "Auto save maximum interval while typing (seconds)", SettingKind.Number,
            Minimum: saving.ShortestMaximumIntervalSeconds, Maximum: saving.LongestMaximumIntervalSeconds),
        new(SaveOnFocusLoss, "Saving", "Auto save when the window loses focus", SettingKind.Toggle),
        new(SaveOnTabSwitch, "Saving", "Auto save when switching tabs", SettingKind.Toggle),
        new(RecoveryCopies, "Saving", "Save recovery back-ups", SettingKind.Toggle),
        new(LineEnding, "Saving", "Line endings", SettingKind.Choice,
            Choices: [new("lf", "LF (all platforms)"), new("crlf", "CRLF (older Windows tools)")]),
        new(FootnoteOnDelete, "Footnotes", "Partial footnote deletion action", SettingKind.Choice,
            "What happens to a footnote's remaining reference or definition.",
            [new("comment", "Comment it out"), new("delete", "Delete it"), new("nothing", "Leave it")]),
        new(TableCellSeparator, "Clear Formatting", "Table cell separator", SettingKind.Choice,
            "What separates a table's cells when Clear Formatting turns them into text.",
            [new("space", "Single Space"), new("aligned", "Spaces (Aligned)"), new("tab", "Tab")]),
        new(Spellcheck, "Spellcheck", "Spellcheck", SettingKind.Toggle),
        new(SpellcheckLanguage, "Spellcheck", "Language", SettingKind.Choice,
            Choices: SpellingLanguages.All.Select(language => new SettingChoice(language.Code, language.Name)).ToList()),
        new(SpellcheckSkipWordsWithDigits, "Spellcheck", "Skip words with digits", SettingKind.Toggle),
        new(SpellcheckSkipAllCaps, "Spellcheck", "Skip words in all capitals", SettingKind.Toggle),
        new(SpellcheckSkipComments, "Spellcheck", "Skip HTML comments", SettingKind.Toggle),
        new(SpellcheckSkipFrontMatter, "Spellcheck", "Skip front matter", SettingKind.Toggle),
        new(SpellcheckSkipAddresses, "Spellcheck", "Skip web and email addresses", SettingKind.Toggle),
    ];

    public SettingDefinition Find(string key) => Project.First(definition => definition.Key == key);

    public IReadOnlyDictionary<string, string> BuiltInDefaults { get; } = new Dictionary<string, string>
    {
        [AutoSave] = Bool(saving.AutoSave),
        [DelayMilliseconds] = saving.DelayMilliseconds.ToString(CultureInfo.InvariantCulture),
        [MaximumIntervalSeconds] = saving.MaximumIntervalSeconds.ToString(CultureInfo.InvariantCulture),
        [SaveOnFocusLoss] = Bool(saving.SaveOnFocusLoss),
        [SaveOnTabSwitch] = Bool(saving.SaveOnTabSwitch),
        [RecoveryCopies] = Bool(saving.RecoveryCopies),
        [LineEnding] = saving.LineEnding,
        [FootnoteOnDelete] = "comment",
        [TableCellSeparator] = "space",
        [LowestTitleHeadingLevel] = NoteTitle.LowestHeadingLevel.ToString(CultureInfo.InvariantCulture),
        [Spellcheck] = "true",
        [SpellcheckLanguage] = SpellingLanguages.Default.Code,
        [SpellcheckSkipWordsWithDigits] = "true",
        [SpellcheckSkipAllCaps] = "false",
        [SpellcheckSkipComments] = "false",
        [SpellcheckSkipFrontMatter] = "false",
        [SpellcheckSkipAddresses] = "false",
    };

    private static string Bool(bool value) => value ? "true" : "false";
}
