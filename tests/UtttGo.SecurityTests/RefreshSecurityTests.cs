using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Contracts;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class RefreshSecurityTests
{
    private const string Path = "/api/v1/auth/refresh";

    [Fact]
    public async Task EmptyRefreshTokenIsRejectedWithoutCredentials()
    {
        var refresh = new RefreshStub(Success());
        using var client = Factory(refresh).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("VALIDATION_ERROR").And.NotContain("accessToken").And.NotContain("refreshToken");
        refresh.Calls.Should().Be(0);
    }

    [Fact]
    public async Task InvalidRefreshTokenReturnsUnauthorizedWithoutCredentials()
    {
        var refresh = new RefreshStub(new RefreshResult(RefreshOutcome.Invalid));
        using var client = Factory(refresh).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("INVALID_REFRESH_TOKEN").And.Contain("correlationId")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
    }

    [Fact]
    public async Task ReplacedRefreshTokenReturnsUnauthorizedWithoutCredentials()
    {
        var refresh = new RefreshStub(new RefreshResult(RefreshOutcome.Replaced));
        using var client = Factory(refresh).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("SESSION_REPLACED")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
    }

    [Fact]
    public async Task SuspendedAccountReturnsForbiddenWithoutCredentials()
    {
        var refresh = new RefreshStub(new RefreshResult(RefreshOutcome.AccountSuspended));
        using var client = Factory(refresh).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("ACCOUNT_SUSPENDED")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
    }

    [Fact]
    public async Task RateLimitDenialReturnsTooManyRequestsAndDoesNotRenew()
    {
        var refresh = new RefreshStub(Success());
        using var client = Factory(refresh, new AuthRateLimitGate(false)).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("RATE_LIMITED").And.NotContain("accessToken")
            .And.NotContain("refresh-secret-marker");
        refresh.Calls.Should().Be(0);
    }

    [Fact]
    public async Task RateLimitFailureFailsClosedWithoutLeakingDetails()
    {
        var refresh = new RefreshStub(Success());
        using var client = Factory(refresh, new AuthRateLimitGate(true, fail: true)).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("AUTH_UNAVAILABLE").And.NotContain("internal-secret")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
        refresh.Calls.Should().Be(0);
    }

    [Fact]
    public async Task UnavailableProviderFailsClosedWithoutCredentials()
    {
        var refresh = new RefreshStub(new RefreshResult(RefreshOutcome.Unavailable));
        using var client = Factory(refresh).CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("AUTH_UNAVAILABLE")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
    }

    [Fact]
    public async Task RealRefreshServiceFailsClosedWhenSessionRegistryThrows()
    {
        using var client = RealFactory().CreateClient();

        using var response = await client.PostAsJsonAsync(Path, new { refreshToken = "refresh-secret-marker" });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("AUTH_UNAVAILABLE").And.NotContain("internal-secret")
            .And.NotContain("accessToken").And.NotContain("refresh-secret-marker");
    }

    private static LoginResponse Session() =>
        new("access", 3600, "Bearer", new LoginUserResponse("user", ["Buyer"], "Active"), "sid", "rotated");

    private static RefreshResult Success() => new(RefreshOutcome.Success, Session());

    private static WebApplicationFactory<Program> Factory(IRefreshService service, IAuthRateLimitGate? gate = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRefreshService>();
            services.RemoveAll<IAuthRateLimitGate>();
            services.AddSingleton(service);
            services.AddSingleton(gate ?? new AuthRateLimitGate(true));
        }));

    private static WebApplicationFactory<Program> RealFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthRateLimitGate>();
            services.RemoveAll<IActiveSessionRegistry>();
            services.AddSingleton<IAuthRateLimitGate>(new AuthRateLimitGate(true));
            services.AddSingleton<IActiveSessionRegistry>(new ThrowingSessionRegistry());
        }));

    private sealed class AuthRateLimitGate(bool allowed, bool fail = false) : IAuthRateLimitGate
    {
        public Task<bool> IsAllowedAsync(CancellationToken cancellationToken) =>
            fail ? throw new InvalidOperationException("internal-secret") : Task.FromResult(allowed);
    }

    private sealed class RefreshStub(RefreshResult result) : IRefreshService
    {
        public int Calls { get; private set; }

        public Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private sealed class ThrowingSessionRegistry : IActiveSessionRegistry
    {
        public Task<SessionReplacement> ReplaceAsync(string supabaseUserId, string revocationId,
            long expiresAtUnix, string refreshToken, CancellationToken cancellationToken, string? family = null) =>
            throw new InvalidOperationException("internal-secret");

        public Task<RefreshReservation> ReserveAsync(string hash, CancellationToken ct) =>
            throw new InvalidOperationException("internal-secret");

        public Task AbandonAsync(RefreshReservation reservation) =>
            throw new InvalidOperationException("internal-secret");

        public Task<bool> RotateAsync(RefreshReservation reservation, string generation, long accessExpiry,
            string newHash, CancellationToken ct) => throw new InvalidOperationException("internal-secret");

        public Task<bool> CompareAndDeleteAsync(string supabaseUserId, string revocationId,
            CancellationToken cancellationToken) => throw new InvalidOperationException("internal-secret");
    }
}
