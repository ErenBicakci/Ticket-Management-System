using System.Text;
using Microsoft.Extensions.Configuration;

namespace Microsoft.Extensions.Hosting;

public static class JwtConfigurationExtensions
{
    // HS256 needs a key of at least 256 bits.
    private const int MinimumKeyBytes = 32;

    /// <summary>
    /// Returns the JWT signing key, or stops startup when it is missing or too short.
    /// </summary>
    public static string GetRequiredJwtKey(this IConfiguration configuration)
    {
        var key = configuration["JWT:Key"];

        if (string.IsNullOrWhiteSpace(key))
        {
            throw new InvalidOperationException(
                "JWT:Key is not configured. Set it with 'dotnet user-secrets set JWT:Key <value>' " +
                "or the JWT__Key environment variable.");
        }

        if (Encoding.UTF8.GetByteCount(key) < MinimumKeyBytes)
        {
            throw new InvalidOperationException(
                $"JWT:Key is too short. HS256 needs at least {MinimumKeyBytes} bytes.");
        }

        return key;
    }
}
