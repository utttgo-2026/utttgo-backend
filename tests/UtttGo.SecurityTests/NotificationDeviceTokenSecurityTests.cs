using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class NotificationDeviceTokenSecurityTests
{
    [Fact]
    public async Task RegistrationWithoutTokenReturns401()
    {
        using var factory = Factory();
        using var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/notifications/device-tokens",
            new { token = "fcm-token", installationId = "install-1", platform = "android" });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RemovalOfAnotherUsersTokenDoesNotRevealIt()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.DeleteAsync(
            "/api/v1/notifications/device-tokens/507f1f77bcf86cd799439011");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("DEVICE_TOKEN_NOT_FOUND");
    }

    [Fact]
    public async Task RemovalOfManipulatedIdDoesNotRevealExistence()
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.DeleteAsync("/api/v1/notifications/device-tokens/not-an-id");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task RegistrationRateLimitReturns429()
    {
        using var factory = Factory(allowed: false);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.PostAsJsonAsync("/api/v1/notifications/device-tokens",
            new { token = "fcm-token", installationId = "install-1", platform = "android" });
        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private static WebApplicationFactory<Program> Factory(bool allowed = true) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticatedLocalProfileReader>();
            services.AddSingleton<IAuthenticatedLocalProfileReader>(new NotificationProfile());
            services.RemoveAll<IDeviceTokenStore>();
            services.AddSingleton<IDeviceTokenStore>(new NotificationTokenStore());
            services.RemoveAll<INotificationsRateLimitGate>();
            services.AddSingleton<INotificationsRateLimitGate>(new NotificationRateLimitGate(allowed));
        }));

    private sealed class NotificationProfile : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-1", "subject-1", "user-1@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class NotificationRateLimitGate(bool allowed) : INotificationsRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken) => Task.FromResult(allowed);
    }

    private sealed class NotificationTokenStore : IDeviceTokenStore
    {
        public Task<DeviceTokenRegistration> UpsertAsync(string userId, string token, string installationId,
            string platform, string? appVersion, CancellationToken cancellationToken) =>
            Task.FromResult(new DeviceTokenRegistration("507f1f77bcf86cd799439011", installationId, platform, true,
                DateTime.UtcNow));
        public Task<bool> RemoveAsync(string userId, string deviceTokenId, CancellationToken cancellationToken) =>
            Task.FromResult(false);
        public Task RemoveForUserAsync(string userId, CancellationToken cancellationToken) => Task.CompletedTask;
        public Task<IReadOnlyList<DeviceTokenRecord>> FindActiveAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<DeviceTokenRecord>>([]);
        public Task DeactivateAsync(string deviceTokenId, CancellationToken cancellationToken) => Task.CompletedTask;
        public string Unprotect(string protectedToken) => protectedToken;
    }
}
