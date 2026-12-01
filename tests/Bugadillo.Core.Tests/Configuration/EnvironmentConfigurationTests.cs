using System.Text;
using Bugadillo.Core.Configuration;

namespace Bugadillo.Core.Tests.Configuration;

[Collection(EnvironmentVariableCollection.Name)]
public sealed class EnvironmentConfigurationTests
{
    private static Stream Json(string content) => new MemoryStream(Encoding.UTF8.GetBytes(content));

    [Fact]
    public void Load_ReadsValuesFromEnvironmentFile()
    {
        var result = EnvironmentConfiguration.Load([Json("""{ "Section": { "Value": "base" } }""")]);

        Assert.Null(result.Error);
        Assert.Equal("base", result.Configuration["Section:Value"]);
    }

    [Fact]
    public void Load_LaterFilesOverrideEarlierFiles()
    {
        var result = EnvironmentConfiguration.Load(
        [
            Json("""{ "Section": { "Value": "base", "Other": "kept" } }"""),
            Json("""{ "Section": { "Value": "override" } }"""),
        ]);

        Assert.Equal("override", result.Configuration["Section:Value"]);
        Assert.Equal("kept", result.Configuration["Section:Other"]);
    }

    [Fact]
    public void Load_EnvironmentVariablesOverrideFiles()
    {
        using var variable = new TemporaryEnvironmentVariable("BUGADILLO_SECTION__VALUE", "from-environment");

        var result = EnvironmentConfiguration.Load([Json("""{ "Section": { "Value": "base" } }""")]);

        Assert.Equal("from-environment", result.Configuration["Section:Value"]);
    }

    [Fact]
    public void Load_InvalidJson_ReturnsErrorAndKeepsEnvironmentVariables()
    {
        using var variable = new TemporaryEnvironmentVariable("BUGADILLO_SECTION__VALUE", "from-environment");

        var result = EnvironmentConfiguration.Load([Json("{ not json")]);

        Assert.NotNull(result.Error);
        Assert.Equal("from-environment", result.Configuration["Section:Value"]);
    }

    [Fact]
    public void Load_NoFiles_ReturnsEmptyConfigurationWithoutError()
    {
        var result = EnvironmentConfiguration.Load([]);

        Assert.Null(result.Error);
        Assert.Null(result.Configuration["Section:Value"]);
    }
}
