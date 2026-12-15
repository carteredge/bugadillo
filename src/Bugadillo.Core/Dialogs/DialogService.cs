namespace Bugadillo.Core.Dialogs;

public sealed record DialogChoice(string Id, string Label, bool IsDefault = false);

public sealed record DialogField(string Id, string Label, int Value, int Minimum, int Maximum);

public sealed record DialogCheckbox(string Id, string Label, bool IsChecked);

// Buttons: a row of buttons under the message. Links: each choice a link on its own line, with a close button in
// the corner in place of a Cancel choice.
public enum DialogLayout
{
    Buttons,
    Links,
}

public sealed record DialogRequest(
    string Title,
    string? Message,
    IReadOnlyList<DialogChoice> Choices,
    IReadOnlyList<DialogField>? Fields = null,
    IReadOnlyList<DialogCheckbox>? Checkboxes = null,
    DialogLayout Layout = DialogLayout.Buttons,
    IReadOnlyList<string>? Items = null)
{
    // Items: a list shown under the message, such as the notes a choice applies to.
    public IReadOnlyList<string> ListItems => Items ?? [];

    public IReadOnlyList<DialogField> NumberFields => Fields ?? [];

    public IReadOnlyList<DialogCheckbox> CheckboxFields => Checkboxes ?? [];
}

// Choice is the Id of the chosen button. Values holds each number field's value, clamped to its range, and
// Checks whether each checkbox is checked.
public sealed record DialogResult(string Choice, IReadOnlyDictionary<string, int> Values, IReadOnlyDictionary<string, bool>? Checks = null)
{
    public bool IsChecked(string checkbox) => Checks is not null && Checks.TryGetValue(checkbox, out var isChecked) && isChecked;
}

// One dialog at a time, shown by the window's dialog host. A caller awaits the user's answer; null means the
// dialog was cancelled (Esc, or a request that replaced it).
public sealed class DialogService
{
    private TaskCompletionSource<DialogResult?>? pending;

    public event Action? Changed;

    public DialogRequest? Current { get; private set; }

    public Task<DialogResult?> ShowAsync(DialogRequest request)
    {
        pending?.TrySetResult(null);
        var completion = new TaskCompletionSource<DialogResult?>(TaskCreationOptions.RunContinuationsAsynchronously);
        pending = completion;
        Current = request;

        // A listener may answer at once, which clears pending; the caller still gets this dialog's answer.
        Changed?.Invoke();
        return completion.Task;
    }

    public void Complete(string choice, IReadOnlyDictionary<string, int>? values = null, IReadOnlyDictionary<string, bool>? checks = null)
    {
        if (Current is null)
        {
            return;
        }

        var clamped = Current.NumberFields.ToDictionary(
            field => field.Id,
            field => Math.Clamp(values is not null && values.TryGetValue(field.Id, out var value) ? value : field.Value, field.Minimum, field.Maximum));
        var checkedBoxes = Current.CheckboxFields.ToDictionary(
            checkbox => checkbox.Id,
            checkbox => checks is not null && checks.TryGetValue(checkbox.Id, out var isChecked) ? isChecked : checkbox.IsChecked);
        Finish(new DialogResult(choice, clamped, checkedBoxes));
    }

    public void Cancel() => Finish(null);

    private void Finish(DialogResult? result)
    {
        var completion = pending;
        pending = null;
        Current = null;
        Changed?.Invoke();
        completion?.TrySetResult(result);
    }
}
