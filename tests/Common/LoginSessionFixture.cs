using System.IdentityModel.Tokens.Jwt;
using UTTTGO.Api.Modules.Identity.Application;

namespace UtttGo.Tests;

// For isolated login mapping tests; MobileSessionJourneyTests uses the real registry.
internal sealed class LoginSessionFixture : IActiveSessionRegistry
{
    public static string Token(string subject) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: [new("sub", subject), new("jti", "generation")], expires: DateTime.UtcNow.AddMinutes(5)));
    public Task<SessionReplacement> ReplaceAsync(string subject, string id, long expiry, string refresh, CancellationToken ct, string? family = null) => Task.FromResult(new SessionReplacement(null));
    public Task<bool> CompareAndDeleteAsync(string subject, string id, CancellationToken ct) => throw new NotSupportedException();
    public Task<RefreshReservation> ReserveAsync(string hash, CancellationToken ct) => throw new NotSupportedException();
    public Task AbandonAsync(RefreshReservation r) => throw new NotSupportedException();
    public Task<bool> RotateAsync(RefreshReservation reservation, string generation, long expiry, string hash, CancellationToken ct) => throw new NotSupportedException();
}
