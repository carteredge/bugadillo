using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Bugadillo.Core.Configuration;
using Bugadillo.Core.Logging;
using Bugadillo.Core.Markdown;

namespace Bugadillo.Core.Tests.Configuration;

public sealed class SettingsReaderTests
{
    private static IConfiguration Configuration(Dictionary<string, string?> values) =>
        new ConfigurationBuilder().AddInMemoryCollection(values).Build();

    [Fact]
    public void Read_BindsSectionValues()
    {
        var configuration = Configuration(new()
        {
            ["Logging:Enabled"] = "true",
            ["Logging:MinimumLevel"] = "Error",
            ["Logging:RetainedFileCount"] = "2",
        });

        var result = SettingsReader.Read<LoggingSettings>(configuration, LoggingSettings.SectionName);

        Assert.Null(result.Error);
        Assert.True(result.Settings.Enabled);
        Assert.Equal(LogLevel.Error, result.Settings.MinimumLevel);
        Assert.Equal(2, result.Settings.RetainedFileCount);
    }

    [Fact]
    public void Read_BindsEditorSettings()
    {
        var configuration = Configuration(new()
        {
            ["Editor:FootnoteCleanupDelayMilliseconds"] = "250",
            ["Editor:FindMatchCountLimit"] = "500",
            ["Editor:DragThresholdPixels"] = "8",
            ["Editor:DragScrollMarginPixels"] = "30",
            ["Editor:TablePickerSize"] = "6",
            ["Editor:TableSizeLimit"] = "50",
        });

        var result = SettingsReader.Read<EditorSettings>(configuration, EditorSettings.SectionName);

        Assert.Equal(250, result.Settings.FootnoteCleanupDelayMilliseconds);
        Assert.Equal(500, result.Settings.FindMatchCountLimit);
        Assert.Equal(8, result.Settings.DragThresholdPixels);
        Assert.Equal(30, result.Settings.DragScrollMarginPixels);
        Assert.Equal(6, result.Settings.TablePickerSize);
        Assert.Equal(50, result.Settings.TableSizeLimit);
    }

    [Fact]
    public void Read_MissingSection_ReturnsDefaults()
    {
        var result = SettingsReader.Read<LoggingSettings>(Configuration([]), LoggingSettings.SectionName);

        Assert.Null(result.Error);
        Assert.False(result.Settings.Enabled);
        Assert.Equal(LogLevel.Warning, result.Settings.MinimumLevel);
    }

    [Fact]
    public void Read_InvalidValue_ReturnsDefaultsAndError()
    {
        var configuration = Configuration(new() { ["Logging:MinimumLevel"] = "Loud" });

        var result = SettingsReader.Read<LoggingSettings>(configuration, LoggingSettings.SectionName);

        Assert.NotNull(result.Error);
        Assert.Contains("Logging", result.Error);
        Assert.Equal(LogLevel.Warning, result.Settings.MinimumLevel);
    }
}
