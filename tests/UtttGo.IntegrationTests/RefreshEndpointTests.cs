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

namespace UtttGo.IntegrationTests;

public sealed class RefreshEndpointTests
{
    [Fact]
    public async Task ValidRefreshReturnsAccessTokenAndSessionId()
    {
        using var client = Factory(new RefreshStub(new RefreshResult(RefreshOutcome.Success,
            new LoginResponse("access", 3600, "Bearer", new LoginUserResponse("user", ["Buyer"], "Active"), "sid", "rotated")))).CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "refresh" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().Contain("accessToken").And.Contain("sessionId").And.Contain("rotated");
    }

    [Fact]
    public async Task InvalidBodyReturnsValidationError()
    {
        using var client = Factory(new RefreshStub(new RefreshResult(RefreshOutcome.Success))).CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "" });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("VALIDATION_ERROR");
    }

    [Fact]
    public async Task ReplacedRefreshReturnsExactContract()
    {
        using var client = Factory(new RefreshStub(new RefreshResult(RefreshOutcome.Replaced))).CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "old" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("SESSION_REPLACED")
            .And.Contain("La sesión fue reemplazada por un inicio de sesión más reciente.");
    }

    [Fact]
    public async Task InvalidTokenReturnsUnauthorizedWithoutSession()
    {
        using var client = Factory(new RefreshStub(new RefreshResult(RefreshOutcome.Invalid))).CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "invalid-test-marker" });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("INVALID_REFRESH_TOKEN").And.NotContain("accessToken").And.NotContain("invalid-test-marker");
    }

    [Fact]
    public async Task RefreshRateLimitReturnsTooManyRequests()
    {
        using var client = Factory(new RefreshStub(new RefreshResult(RefreshOutcome.Success)),
            new TestRateLimitGate(false)).CreateClient();
        using var response = await client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = "refresh" });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static WebApplicationFactory<Program> Factory(IRefreshService service, IAuthRateLimitGate? rateLimit = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IRefreshService>();
            services.RemoveAll<IAuthRateLimitGate>();
            services.AddSingleton(service);
            services.AddSingleton(rateLimit ?? new TestRateLimitGate(true));
        }));

    private sealed class TestRateLimitGate(bool allowed) : IAuthRateLimitGate
    {
        public Task<bool> IsAllowedAsync(CancellationToken cancellationToken) => Task.FromResult(allowed);
    }

    private sealed class RefreshStub(RefreshResult result) : IRefreshService
    {
        public Task<RefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
            Task.FromResult(result);
    }
}
