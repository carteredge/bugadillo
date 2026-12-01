namespace Bugadillo.Core.Tests;

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class EnvironmentVariableCollection
{
    public const string Name = "Process environment variables";
}

public sealed class TemporaryEnvironmentVariable : IDisposable
{
    private readonly string name;
    private readonly string? originalValue;

    public TemporaryEnvironmentVariable(string name, string value)
    {
        this.name = name;
        originalValue = Environment.GetEnvironmentVariable(name);
        Environment.SetEnvironmentVariable(name, value);
    }

    public void Dispose() => Environment.SetEnvironmentVariable(name, originalValue);
}
