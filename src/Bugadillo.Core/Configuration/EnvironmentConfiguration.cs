using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Bugadillo.Core.Configuration;

public sealed record ConfigurationLoadResult(IConfiguration Configuration, string? Error);

public static class EnvironmentConfiguration
{
    public const string EnvironmentVariablePrefix = "BUGADILLO_";

    public static ConfigurationLoadResult Load(IEnumerable<Stream> environmentFiles)
    {
        try
        {
            var builder = new ConfigurationBuilder();
            foreach (var file in environmentFiles)
            {
                builder.AddJsonStream(file);
            }

            return new ConfigurationLoadResult(AddEnvironmentVariables(builder).Build(), null);
        }
        catch (Exception exception) when (exception is JsonException or FormatException or InvalidDataException)
        {
            var fallback = AddEnvironmentVariables(new ConfigurationBuilder()).Build();
            return new ConfigurationLoadResult(fallback, $"The environment files could not be read, so built-in defaults are used: {exception.Message}");
        }
    }

    private static IConfigurationBuilder AddEnvironmentVariables(IConfigurationBuilder builder) =>
        builder.AddEnvironmentVariables(EnvironmentVariablePrefix);
}
