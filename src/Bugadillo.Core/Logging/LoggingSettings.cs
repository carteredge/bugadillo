using Microsoft.Extensions.Logging;

namespace Bugadillo.Core.Logging;

public sealed class LoggingSettings
{
    public const string SectionName = "Logging";

    public bool Enabled { get; set; }

    public LogLevel MinimumLevel { get; set; } = LogLevel.Warning;

    public bool IncludeExceptionDetail { get; set; }

    public long MaxFileSizeBytes { get; set; } = 1_048_576;

    public int RetainedFileCount { get; set; } = 5;
}
