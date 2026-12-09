namespace Bugadillo.UI.Tests;

public sealed class IconTests : UiTestContext
{
    [Fact]
    public void IconUrl_IsRootAbsolute()
    {
        var icon = Render<Icon>(parameters => parameters.Add(component => component.Name, "check"));

        Assert.Contains("url('/_content/Bugadillo.UI/icons/check.svg')", icon.Find(".icon").GetAttribute("style"));
    }
}
