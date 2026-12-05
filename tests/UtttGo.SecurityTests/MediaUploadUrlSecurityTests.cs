using System.Net;
using System.Net.Http.Json;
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

public sealed class MediaUploadUrlSecurityTests : IAsyncLifetime
{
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
    public async Task UploadUrlWithoutTokenReturns401()
    {
        using var factory = Factory();
        using var response = await factory.CreateClient().PostAsJsonAsync("/api/v1/media/upload-url",
            new { fileName = "photo.jpg", mimeType = "image/jpeg", size = 10 });
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("photo.png", "image/jpeg", 10)]
    [InlineData("photo.jpg", "image/jpeg", 4_000_001)]
    [InlineData("photo.gif", "image/gif", 10)]
    public async Task UploadUrlRejectsInvalidMimeExtensionOrSize(string fileName, string mimeType, long size)
    {
        using var factory = Factory();
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        using var response = await client.PostAsJsonAsync("/api/v1/media/upload-url",
            new { fileName, mimeType, size });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UploadUrlRateLimitReturns429()
    {
        using var factory = Factory(limit: 1);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");
        var body = new { fileName = "photo.jpg", mimeType = "image/jpeg", size = 10 };
        (await client.PostAsJsonAsync("/api/v1/media/upload-url", body)).StatusCode.Should().Be(HttpStatusCode.Created);
        (await client.PostAsJsonAsync("/api/v1/media/upload-url", body)).StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
    }

    private WebApplicationFactory<Program> Factory(int? limit = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            if (limit is not null) builder.UseSetting("RateLimiting:MediaUpload:Limit", limit.Value.ToString());
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IAuthenticatedLocalProfileReader>();
                services.AddSingleton<IAuthenticatedLocalProfileReader>(new MediaSecurityProfile("owner-1"));
                services.RemoveAll<IMediaRepository>();
                services.AddSingleton<IMediaRepository>(new MediaSecurityRepository());
                services.RemoveAll<IMediaObjectStore>();
                services.AddSingleton<IMediaObjectStore, MediaSecurityObjectStore>();
                services.RemoveAll<IConnectionMultiplexer>();
                services.AddSingleton(connection);
            });
        });
}
