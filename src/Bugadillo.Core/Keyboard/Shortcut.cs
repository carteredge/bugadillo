namespace Bugadillo.Core.Keyboard;

public enum ShortcutScope
{
    Editor,
    Application,
    Native,
}

public sealed record Shortcut(string Command, ShortcutScope Scope, IReadOnlyList<KeyChord> Chords)
{
    public string Label => Chords[0].Label;
}
