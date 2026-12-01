using Serilog.Core;
using Serilog.Events;

namespace Bugadillo.Core.Logging;

public sealed class ExceptionSummaryEnricher : ILogEventEnricher
{
    public const string PropertyName = "ExceptionSummary";

    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        var summary = logEvent.Exception is null
            ? string.Empty
            : $"{logEvent.Exception.GetType().FullName}: {logEvent.Exception.Message}{Environment.NewLine}";

        logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty(PropertyName, summary));
    }
}
