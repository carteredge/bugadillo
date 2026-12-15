namespace Bugadillo.Core.Display;

public sealed class DocumentZoom(ZoomSettings settings)
{
    public const int DefaultPercent = 100;

    private readonly ZoomSettings limits = settings.ValidationError is null ? settings : new ZoomSettings();

    public event Action? Changed;

    public int Percent { get; private set; } = DefaultPercent;

    public double Scale => Percent / 100.0;

    public void ZoomIn() => SetPercent(Percent + limits.StepPercent);

    public void ZoomOut() => SetPercent(Percent - limits.StepPercent);

    public void Reset() => SetPercent(DefaultPercent);

    // Kept within the limits, as zooming in and out is.
    public void SetPercent(int percent)
    {
        var clamped = Math.Clamp(percent, limits.MinimumPercent, limits.MaximumPercent);
        if (clamped == Percent)
        {
            return;
        }

        Percent = clamped;
        Changed?.Invoke();
    }
}
