using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class SecurityHeadersTests
{
    [Fact]
    public async Task HealthResponseContainsSecurityHeadersAndNoServerHeaders()
    {
        using var factory = HealthSecurityTests.Factory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Authorization = new("Bearer", "test-token");

        using var response = await client.SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        AssertSecurityHeaders(response, "default-src 'none'; frame-ancestors 'none'");
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        response.Headers.Should().NotContainKey("Server");
        response.Headers.Should().NotContainKey("X-Powered-By");
    }

    [Fact]
    public async Task ApiEndpointContainsSecurityHeaders()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var response = await factory.CreateClient().GetAsync("/api/v1/categories");

        AssertSecurityHeaders(response, "default-src 'none'; frame-ancestors 'none'");
    }

    [Fact]
    public async Task DisallowedOriginDoesNotReceiveCorsAllowOrigin()
    {
        using var factory = HealthSecurityTests.Factory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        request.Headers.Add("Origin", "https://not-allowed.example");

        using var response = await client.SendAsync(request);

        response.Headers.Should().NotContainKey("Access-Control-Allow-Origin");
    }

    private static void AssertSecurityHeaders(HttpResponseMessage response, string contentSecurityPolicy)
    {
        response.Headers.GetValues("X-Content-Type-Options").Should().ContainSingle("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().ContainSingle("DENY");
        response.Headers.GetValues("Referrer-Policy").Should().ContainSingle("no-referrer");
        response.Headers.GetValues("Permissions-Policy").Should().ContainSingle(value => value.Contains("camera=()"));
        response.Headers.GetValues("Content-Security-Policy").Should().ContainSingle(contentSecurityPolicy);
    }
}
