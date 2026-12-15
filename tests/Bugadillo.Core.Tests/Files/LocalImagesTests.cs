using Bugadillo.Core.Files;

namespace Bugadillo.Core.Tests.Files;

public sealed class LocalImagesTests
{
    private const string NotePath = @"C:\notes\note.md";

    [Fact]
    public void LocalImages_GetAnAddressOnTheImageHost_ThatLeadsBackToTheFile()
    {
        var address = LocalImages.AddressFor(NotePath, "images/a%20b.png");

        Assert.Equal(@"https://local-image.bugadillo/?path=C%3A%5Cnotes%5Cimages%5Ca%20b.png", address);
        Assert.Equal(@"C:\notes\images\a b.png", LocalImages.PathFor(new Uri(address!)));
    }

    [Theory]
    [InlineData("https://example.com/a.png")]
    [InlineData("data:image/png;base64,AAAA")]
    [InlineData("#anchor")]
    public void WebAndDataImages_KeepTheirAddress(string source)
    {
        Assert.Null(LocalImages.AddressFor(NotePath, source));
    }

    [Fact]
    public void RelativeImagesInAnUntitledNote_KeepTheirAddress()
    {
        Assert.Null(LocalImages.AddressFor(null, "a.png"));
    }

    [Theory]
    [InlineData("https://local-image.bugadillo/?path=C%3A%5Csecrets.txt")]
    [InlineData("https://local-image.bugadillo/?path=relative.png")]
    [InlineData("https://local-image.bugadillo/?other=C%3A%5Ca.png")]
    [InlineData("https://example.com/?path=C%3A%5Ca.png")]
    public void OnlyImageFilesOnThisHost_AreServed(string request)
    {
        Assert.Null(LocalImages.PathFor(new Uri(request)));
    }

    [Theory]
    [InlineData("a.PNG", "image/png")]
    [InlineData("a.jpeg", "image/jpeg")]
    [InlineData("a.svg", "image/svg+xml")]
    public void ContentTypes_FollowTheExtension(string path, string expected)
    {
        Assert.Equal(expected, LocalImages.ContentType(path));
    }
}
