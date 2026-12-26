using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace Aryholding.Tms.Tests.Configuration;

public class JwtKeyTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("only-31-bytes-long-------------")]
    public void Missing_or_short_key_stops_startup(string? key)
    {
        var error = Assert.Throws<InvalidOperationException>(() => Configuration(key).GetRequiredJwtKey());

        Assert.Contains("JWT:Key", error.Message);
        if (!string.IsNullOrEmpty(key))
        {
            Assert.DoesNotContain(key, error.Message);
        }
    }

    [Fact]
    public void Key_of_32_bytes_is_accepted()
    {
        var key = new string('k', 32);

        Assert.Equal(key, Configuration(key).GetRequiredJwtKey());
    }

    private static IConfiguration Configuration(string? key) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["JWT:Key"] = key })
            .Build();
}
