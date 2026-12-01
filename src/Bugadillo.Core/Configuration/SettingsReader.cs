using Microsoft.Extensions.Configuration;

namespace Bugadillo.Core.Configuration;

public sealed record SettingsReadResult<TSettings>(TSettings Settings, string? Error);

public static class SettingsReader
{
    public static SettingsReadResult<TSettings> Read<TSettings>(IConfiguration configuration, string sectionName)
        where TSettings : new()
    {
        try
        {
            var settings = configuration.GetSection(sectionName).Get<TSettings>() ?? new TSettings();
            return new SettingsReadResult<TSettings>(settings, null);
        }
        catch (InvalidOperationException exception)
        {
            return new SettingsReadResult<TSettings>(new TSettings(), $"The '{sectionName}' settings are invalid, so defaults are used: {exception.Message}");
        }
    }
}
