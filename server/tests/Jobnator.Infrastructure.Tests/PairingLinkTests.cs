using Jobnator.Infrastructure.Pairing;

namespace Jobnator.Infrastructure.Tests;

public class PairingLinkTests
{
    [Fact]
    public void Builds_deep_link_with_escaped_url_and_token()
    {
        var link = PairingLink.Build("https://my-app.herokuapp.com/", "abc+/=123");

        Assert.Equal("jobnator://pair?url=https%3A%2F%2Fmy-app.herokuapp.com&token=abc%2B%2F%3D123", link);
    }

    [Fact]
    public void Renders_png()
    {
        var png = PairingLink.ToPng(PairingLink.Build("http://192.168.0.10:5056", new string('a', 64)));

        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
    }
}
