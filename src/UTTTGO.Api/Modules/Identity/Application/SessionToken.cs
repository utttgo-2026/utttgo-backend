using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text;

namespace UTTTGO.Api.Modules.Identity.Application;

public static class SessionToken
{
    public static string Family(string token, string generation) =>
        new JwtSecurityTokenHandler().ReadJwtToken(token).Claims.FirstOrDefault(c => c.Type == "session_id")?.Value ?? generation;

    public static string HashRefreshToken(string refreshToken) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(refreshToken)));

    public static bool TryRead(string token, out string revocationId, out long expiresAt)
    {
        revocationId = string.Empty;
        expiresAt = 0;
        try
        {
            var jwt = new JwtSecurityTokenHandler().ReadJwtToken(token);
            if (jwt.Payload.Expiration is not { } exp || exp <= DateTimeOffset.UtcNow.ToUnixTimeSeconds()) return false;
            revocationId = JwtRevocationIdentifier.For(jwt, token);
            expiresAt = exp;
            return true;
        }
        catch (ArgumentException) { return false; }
    }
}
