namespace Bugadillo.Core.Display;

public sealed class ZoomSettings
{
    public const string SectionName = "Zoom";

    public int MinimumPercent { get; set; } = 50;

    public int MaximumPercent { get; set; } = 300;

    public int StepPercent { get; set; } = 10;

    public string? ValidationError =>
        StepPercent > 0 && MinimumPercent > 0 && MinimumPercent <= DocumentZoom.DefaultPercent && DocumentZoom.DefaultPercent <= MaximumPercent
            ? null
            : $"The '{SectionName}' settings must have a positive step and a range that includes {DocumentZoom.DefaultPercent}%, so defaults are used.";
}
