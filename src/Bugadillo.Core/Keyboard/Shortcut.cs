namespace Bugadillo.Core.Keyboard;

public enum ShortcutScope
{
    Editor,
    Application,
    Native,

    // Keys the project explorer's tree handles while it has focus, in place of what they do elsewhere (Ctrl + N
    // makes a file there rather than a tab).
    Explorer,
}

// Prefix, when given, is pressed first, like Ctrl + K in "Ctrl+K Left": the chords then mean the key after it.
public sealed record Shortcut(string Command, ShortcutScope Scope, IReadOnlyList<KeyChord> Chords, KeyChord? Prefix = null)
{
    public string Label => Prefix is null ? Chords[0].Label : $"{Prefix.Label} {Chords[0].Label}";
}
