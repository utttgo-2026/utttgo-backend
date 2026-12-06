using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FluentAssertions;
using Microsoft.IdentityModel.Tokens;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class LogoutServiceTests
{
    private const string Secret = "a-test-only-signing-key-that-is-at-least-32-bytes-long";

    [Fact]
    public async Task ValidTokenIsRevokedUntilItsExpiration()
    {
        var store = new Store(true);
        var service = Service(store);

        var result = await service.LogoutAsync(TokenWithSession(null, "session-1", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        store.Jti.Should().HaveLength(64);
    }

    [Theory]
    [InlineData("invalid-token")]
    [InlineData("")]
    public async Task InvalidTokenReturnsUnauthorizedWithoutWriting(string token)
    {
        var store = new Store(true);
        var result = await Service(store).LogoutAsync(token, default);

        result.Outcome.Should().Be(LogoutOutcome.Unauthorized);
        store.Calls.Should().Be(0);
    }

    [Fact]
    public async Task ExpiredTokenReturnsUnauthorized()
    {
        var store = new Store(true);
        var result = await Service(store)
            .LogoutAsync(Token("expired", DateTime.UtcNow.AddMinutes(-1)), default);

        result.Outcome.Should().Be(LogoutOutcome.Unauthorized);
        store.Calls.Should().Be(0);
    }

    [Fact]
    public async Task TokenWithoutSessionIdOrJtiUsesSha256Identifier()
    {
        var store = new Store(true);
        var result = await Service(store)
            .LogoutAsync(TokenWithoutIdentifiers(DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        store.Calls.Should().Be(1);
    }

    [Fact]
    public async Task JtiIdentifiesIndividualAccessWithinStableSession()
    {
        var store = new Store(true);
        var result = await Service(store)
            .LogoutAsync(TokenWithSession("jwt-id", "session-id", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        store.Jti.Should().Be("jwt-id");
    }

    [Fact]
    public async Task JtiIsUsedWhenSessionIdIsAbsent()
    {
        var store = new Store(true);
        var token = Token("jti-fallback", DateTime.UtcNow.AddMinutes(5));

        var result = await Service(store).LogoutAsync(token, default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        store.Jti.Should().Be("jti-fallback");
    }

    [Fact]
    public async Task AlreadyRevokedTokenReturnsUnauthorized()
    {
        var store = new Store(false);
        var result = await Service(store)
            .LogoutAsync(Token("revoked", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Replaced);
        store.Calls.Should().Be(1);
    }

    [Fact]
    public async Task RedisFailureReturnsUnavailable()
    {
        var store = new Store(true) { Failure = true };
        var revoker = new Revoker();
        var result = await Service(store, revoker)
            .LogoutAsync(Token("redis-failure", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Unavailable);
        revoker.Calls.Should().Be(0);
    }

    [Fact]
    public async Task LogoutDoesNotRemoveDeviceTokens()
    {
        var devices = new Devices();
        var store = new Store(true, () => devices.Removed);
        var result = await Service(store, devices: devices, profiles: new Profiles())
            .LogoutAsync(Token("ordered-logout", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        devices.UserId.Should().BeNull();
        store.SawTokensRemoved.Should().BeFalse();
    }

    [Fact]
    public async Task DeviceTokenFailureCannotAffectLogout()
    {
        var store = new Store(true);
        var devices = new Devices { Failure = true };
        var result = await Service(store, devices: devices, profiles: new Profiles())
            .LogoutAsync(Token("cleanup-failure", DateTime.UtcNow.AddMinutes(5)), default);

        result.Outcome.Should().Be(LogoutOutcome.Success);
        store.Calls.Should().Be(1);
    }

    private static LogoutService Service(Store store, Revoker? revoker = null,
        IDeviceTokenStore? devices = null, IAuthenticatedLocalProfileReader? profiles = null) =>
        new(new Gate(true), store, revoker ?? new Revoker());

    private static string Token(string jti, DateTime expires)
    {
        var jwt = new JwtSecurityToken("https://example.supabase.co/auth/v1", "authenticated",
            [new Claim("sub", "subject-1"), new Claim(JwtRegisteredClaimNames.Jti, jti)],
            expires.AddMinutes(-10), expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static string TokenWithoutIdentifiers(DateTime expires)
    {
        var jwt = new JwtSecurityToken("https://example.supabase.co/auth/v1", "authenticated",
            [new Claim("sub", "subject-1")], expires.AddMinutes(-10), expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private static string TokenWithSession(string? jti, string sessionId, DateTime expires)
    {
        var claims = new List<Claim> { new("sub", "subject-1"), new("session_id", sessionId) };
        if (jti is not null) claims.Add(new Claim(JwtRegisteredClaimNames.Jti, jti));
        var jwt = new JwtSecurityToken("https://example.supabase.co/auth/v1", "authenticated",
            claims, expires.AddMinutes(-10), expires,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Secret)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(jwt);
    }

    private sealed class Gate(bool allowed) : ILoginJwtGate
    {
        public Task<bool> IsValidAndNotRevokedAsync(string token, string subject,
            CancellationToken cancellationToken) => Task.FromResult(allowed);
    }

    private sealed class Store(bool result, Func<bool>? tokensRemoved = null) : IActiveSessionRegistry
    {
        public string? Jti { get; private set; }
        public int Calls { get; private set; }
        public bool Failure { get; init; }
        public bool SawTokensRemoved { get; private set; }

        public Task<SessionReplacement> ReplaceAsync(string sub, string gen, long exp, string refresh, CancellationToken ct, string? family = null) => throw new NotSupportedException();
        public Task<RefreshReservation> ReserveAsync(string hash, CancellationToken ct) => throw new NotSupportedException();
        public Task AbandonAsync(RefreshReservation r) => throw new NotSupportedException();
        public Task<bool> RotateAsync(RefreshReservation r, string gen, long exp, string hash, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> CompareAndDeleteAsync(string subject, string jti, CancellationToken cancellationToken)
        {
            Calls++;
            Jti = jti;
            SawTokensRemoved = tokensRemoved?.Invoke() ?? true;
            if (Failure) throw new ExternalDependencyUnavailableException();
            return Task.FromResult(result);
        }
    }

    private sealed class Revoker : ISupabaseSessionRevoker
    {
        public int Calls { get; private set; }
        public Task<bool> RevokeCurrentAsync(string token, CancellationToken ct) { Calls++; return Task.FromResult(true); }

        public Task RevokeGloballyAsync(string accessToken, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.CompletedTask;
        }
    }

    private sealed class Profiles : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("profile-1", "subject-1", "buyer@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class Devices : IDeviceTokenStore
    {
        public string? UserId { get; private set; }
        public bool Removed { get; private set; }
        public bool Failure { get; init; }

        public Task<DeviceTokenRegistration> UpsertAsync(string userId, string token, string installationId,
            string platform, string? appVersion, CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task<bool> RemoveAsync(string userId, string deviceTokenId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task RemoveForUserAsync(string userId, CancellationToken cancellationToken)
        {
            if (Failure) throw new InvalidOperationException("cleanup failed");
            UserId = userId;
            Removed = true;
            return Task.CompletedTask;
        }
        public Task<IReadOnlyList<DeviceTokenRecord>> FindActiveAsync(string userId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task DeactivateAsync(string deviceTokenId, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public string Unprotect(string value) => throw new NotSupportedException();
    }
}
