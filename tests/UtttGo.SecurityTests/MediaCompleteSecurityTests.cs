using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using StackExchange.Redis;
using Testcontainers.Redis;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Media.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class MediaCompleteSecurityTests : IAsyncLifetime
{
    private const string ExistingId = "507f1f77bcf86cd799439011";
    private readonly RedisContainer redis = new RedisBuilder("redis:7-alpine").Build();
    private IConnectionMultiplexer connection = null!;

    public async Task InitializeAsync()
    {
        await redis.StartAsync();
        connection = await ConnectionMultiplexer.ConnectAsync($"{redis.Hostname}:{redis.GetMappedPublicPort(6379)}");
    }

    public async Task DisposeAsync()
    {
        await connection.DisposeAsync();
        await redis.DisposeAsync();
    }

    [Fact]
    public async Task CompleteWithoutTokenReturns401()
    {
        using var factory = Factory(new MediaRecord(ExistingId, "owner-1", "staging/owner-1/" + ExistingId,
            "image/jpeg", 10, MediaStatus.PendingUpload, DateTime.UtcNow));
        using var response = await factory.CreateClient().PostAsync($"/api/v1/media/{ExistingId}/complete", null);
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CompleteForAnotherOwnerReturns404WithoutStorageAccess()
    {
        var store = new MediaSecurityObjectStore();
        using var factory = Factory(new MediaRecord(ExistingId, "other-owner", "staging/other-owner/" + ExistingId,
            "image/jpeg", 10, MediaStatus.PendingUpload, DateTime.UtcNow), store);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.PostAsync($"/api/v1/media/{ExistingId}/complete", null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CompleteWithManipulatedIdReturns404()
    {
        using var factory = Factory(null);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.PostAsync("/api/v1/media/not-an-object-id/complete", null);
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private WebApplicationFactory<Program> Factory(MediaRecord? record, MediaSecurityObjectStore? store = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticatedLocalProfileReader>();
            services.AddSingleton<IAuthenticatedLocalProfileReader>(new MediaSecurityProfile("owner-1"));
            services.RemoveAll<IMediaRepository>();
            services.AddSingleton<IMediaRepository>(new MediaSecurityRepository(record));
            services.RemoveAll<IMediaObjectStore>();
            services.AddSingleton<IMediaObjectStore>(store ?? new MediaSecurityObjectStore());
            services.RemoveAll<IConnectionMultiplexer>();
            services.AddSingleton(connection);
        }));
}
