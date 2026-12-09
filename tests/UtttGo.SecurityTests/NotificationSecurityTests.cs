using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Modules.Notifications.Infrastructure;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class NotificationSecurityTests
{
    [Fact]
    public async Task DeviceTokenRegistrationRequiresBearerAuthentication()
    {
        using var factory = HealthSecurityTests.Factory();
        using var response = await factory.CreateClient().PostAsJsonAsync(
            "/api/v1/notifications/device-tokens",
            new { token = "fcm-token", installationId = "install-1", platform = "android" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeviceTokenRemovalRequiresBearerAuthentication()
    {
        using var factory = HealthSecurityTests.Factory();
        using var response = await factory.CreateClient().DeleteAsync(
            "/api/v1/notifications/device-tokens/665f1d408b3f2a0012ab34ce");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task UnreadCountRequiresBearerAuthentication()
    {
        using var factory = NotificationFactory();
        using var response = await factory.CreateClient().GetAsync("/api/v1/notifications/unread-count");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task MarkAllReadRequiresBearerAuthentication()
    {
        using var factory = NotificationFactory();
        using var response = await factory.CreateClient().PostAsync("/api/v1/notifications/read-all", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ListingNotificationsRequiresBearerAuthentication()
    {
        using var factory = NotificationFactory();
        using var response = await factory.CreateClient().GetAsync("/api/v1/notifications");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task MarkingAnotherUsersNotificationReturnsNotFound()
    {
        using var factory = NotificationFactory();
        using var request = new HttpRequestMessage(HttpMethod.Patch,
            "/api/v1/notifications/665f1d408b3f2a0012ab34ce/read");
        request.Headers.Authorization = new("Bearer", "valid-token");

        using var response = await factory.CreateClient().SendAsync(request);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadAsStringAsync()).Should().Contain("NOTIFICATION_NOT_FOUND");
    }

    private static WebApplicationFactory<Program> NotificationFactory() =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticatedLocalProfileReader>();
            services.AddSingleton<IAuthenticatedLocalProfileReader>(new ProfileDouble());
            services.RemoveAll<INotificationRepository>();
            services.AddSingleton<INotificationRepository>(new RepositoryDouble());
            services.RemoveAll<INotificationReadRateLimitGate>();
            services.AddSingleton<INotificationReadRateLimitGate>(new RateLimitDouble());
        }));

    private sealed class ProfileDouble : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-1", "subject", "user@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class RateLimitDouble : INotificationReadRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class RepositoryDouble : INotificationRepository
    {
        public Task<NotificationPage> ListAsync(string userId, int page, int pageSize, bool? unread,
            CancellationToken cancellationToken) => Task.FromResult(new NotificationPage([], 0));

        public Task<NotificationRecord?> MarkReadAsync(string notificationId, string userId,
            CancellationToken cancellationToken) => Task.FromResult<NotificationRecord?>(null);

        public Task<long> CountUnreadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(0L);

        public Task<long> MarkAllReadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(0L);
    }
}
