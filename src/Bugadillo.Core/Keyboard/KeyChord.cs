namespace Bugadillo.Core.Keyboard;

// Key is a KeyboardEvent.key value: a lowercase letter, a single character such as "/" or "+", or a named key
// such as "ArrowUp" or "F3". For single characters other than letters, the character typed already reflects
// Shift (Shift + "=" types "+"), so Shift is not checked for them, matching CodeMirror.
public sealed record KeyChord(string Key, bool Control = false, bool Shift = false, bool Alt = false)
{
    private static readonly Dictionary<string, string> KeyLabels = new()
    {
        ["+"] = "Plus",
        ["-"] = "Minus",
        ["ArrowUp"] = "Up",
        ["ArrowDown"] = "Down",
        ["ArrowLeft"] = "Left",
        ["ArrowRight"] = "Right",
    };

    public static KeyChord Ctrl(string key) => new(key, Control: true);

    public static KeyChord CtrlShift(string key) => new(key, Control: true, Shift: true);

    public string Label => string.Join("+", Modifiers().Select(modifier => modifier.Label).Append(KeyLabel));

    public string CodeMirrorName => string.Join("-", Modifiers().Select(modifier => modifier.CodeMirrorName).Append(Key));

    private string KeyLabel => KeyLabels.TryGetValue(Key, out var label) ? label : Key.Length == 1 ? Key.ToUpperInvariant() : Key;

    private IEnumerable<(string Label, string CodeMirrorName)> Modifiers()
    {
        if (Control)
        {
            yield return ("Ctrl", "Ctrl");
        }

        if (Shift)
        {
            yield return ("Shift", "Shift");
        }

        if (Alt)
        {
            yield return ("Alt", "Alt");
        }
    }
}
