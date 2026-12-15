using Bugadillo.Core.Dialogs;

namespace Bugadillo.Tests.Fakes;

// Answers each dialog as it's shown, with the next queued choice; null, or an empty queue, cancels it. Every
// request shown is recorded.
public sealed class DialogAnswers
{
    private readonly DialogService dialogs;
    private readonly Queue<(string? Choice, IReadOnlyDictionary<string, bool>? Checks)> answers = new();

    public DialogAnswers(DialogService dialogs)
    {
        this.dialogs = dialogs;
        dialogs.Changed += Answer;
    }

    public List<DialogRequest> Shown { get; } = [];

    public DialogAnswers Then(string? choice, params string[] checkedBoxes)
    {
        answers.Enqueue((choice, checkedBoxes.ToDictionary(box => box, _ => true)));
        return this;
    }

    private void Answer()
    {
        if (dialogs.Current is not { } request)
        {
            return;
        }

        Shown.Add(request);
        var (choice, checks) = answers.Count > 0 ? answers.Dequeue() : (null, null);
        if (choice is null)
        {
            dialogs.Cancel();
        }
        else
        {
            dialogs.Complete(choice, checks: checks);
        }
    }
}
