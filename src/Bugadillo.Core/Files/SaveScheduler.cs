namespace Bugadillo.Core.Files;

// When the next automatic write (a save or a recovery copy) is due: a pause in typing as long as Delay, or
// MaximumInterval after the first change that hasn't been written, whichever comes first. It only keeps time;
// the caller owns the timer and asks for DueAt after each event.
public sealed class SaveScheduler(TimeSpan delay, TimeSpan maximumInterval)
{
    private DateTimeOffset? lastEdit;
    private DateTimeOffset? firstUnwrittenEdit;

    public TimeSpan Delay { get; private set; } = delay;

    public TimeSpan MaximumInterval { get; private set; } = maximumInterval;

    public DateTimeOffset? DueAt => lastEdit is { } last && firstUnwrittenEdit is { } first
        ? Min(last + Delay, first + MaximumInterval)
        : null;

    public void Configure(TimeSpan newDelay, TimeSpan newMaximumInterval)
    {
        Delay = newDelay;
        MaximumInterval = newMaximumInterval;
    }

    public void Edited(DateTimeOffset now)
    {
        lastEdit = now;
        firstUnwrittenEdit ??= now;
    }

    public bool IsDue(DateTimeOffset now) => DueAt is { } due && now >= due;

    public void Written()
    {
        lastEdit = null;
        firstUnwrittenEdit = null;
    }

    private static DateTimeOffset Min(DateTimeOffset first, DateTimeOffset second) => first <= second ? first : second;
}
