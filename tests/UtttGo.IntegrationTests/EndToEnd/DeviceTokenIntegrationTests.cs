using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using MongoDB.Bson;
using MongoDB.Driver;
using Xunit;

namespace UtttGo.IntegrationTests.EndToEnd;

[Trait("Category", "E2E")]
public sealed class DeviceTokenIntegrationTests : IAsyncLifetime
{
    private EndToEndHost host = null!;

    public async Task InitializeAsync() => host = await EndToEndHost.StartAsync();

    public async Task DisposeAsync() => await host.DisposeAsync();

    [Fact]
    public async Task RegistrationIsIdempotentAndRemovalDeletesTheOwnedToken()
    {
        using var client = await SignInAsync();
        var request = new
        {
            token = "e2e-device-token",
            installationId = "e2e-installation",
            platform = "android",
            appVersion = "1.0.0"
        };

        using var first = await client.PostAsJsonAsync("/api/v1/notifications/device-tokens", request);
        first.StatusCode.Should().Be(HttpStatusCode.Created);
        using var firstJson = JsonDocument.Parse(await first.Content.ReadAsStringAsync());
        var tokenId = firstJson.RootElement.GetProperty("deviceTokenId").GetString();

        using var repeated = await client.PostAsJsonAsync("/api/v1/notifications/device-tokens", request);
        repeated.StatusCode.Should().Be(HttpStatusCode.OK);
        using var repeatedJson = JsonDocument.Parse(await repeated.Content.ReadAsStringAsync());
        repeatedJson.RootElement.GetProperty("deviceTokenId").GetString().Should().Be(tokenId);
        (await host.Database.GetCollection<BsonDocument>("deviceTokens").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty))
            .Should().Be(1);

        using var removed = await client.DeleteAsync($"/api/v1/notifications/device-tokens/{tokenId}");
        removed.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await host.Database.GetCollection<BsonDocument>("deviceTokens").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty))
            .Should().Be(0);

        using var repeatedRemoval = await client.DeleteAsync($"/api/v1/notifications/device-tokens/{tokenId}");
        repeatedRemoval.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<HttpClient> SignInAsync()
    {
        var email = $"device-{Guid.NewGuid():N}@uttt.edu.mx";
        var client = host.CreateClient();
        using var register = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email,
            password = "Local-test-only-1!",
            displayName = "Device E2E"
        });
        register.StatusCode.Should().Be(HttpStatusCode.Accepted,
            await register.Content.ReadAsStringAsync());
        using var login = await client.PostAsJsonAsync("/api/v1/auth/login", new
        {
            email,
            password = "Local-test-only-1!"
        });
        login.StatusCode.Should().Be(HttpStatusCode.OK);
        using var json = JsonDocument.Parse(await login.Content.ReadAsStringAsync());
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            json.RootElement.GetProperty("accessToken").GetString());
        return client;
    }
}
