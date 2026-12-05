using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Testcontainers.Redis;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class RefreshQuotaTests
{
    [Fact]
    public async Task AllConfiguredPoliciesAllowAnInitialRequestOnTheSamePartition()
    {
        var section = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json").Build().GetSection("RateLimiting");
        await using var redis = new RedisBuilder("redis:7-alpine").Build();
        await redis.StartAsync();
        using var connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        using var services = new ServiceCollection().AddSingleton<IConnectionMultiplexer>(connection)
            .Configure<RateLimitingOptions>(section).BuildServiceProvider();
        var limiter = new RedisRateLimiter(services, services.GetRequiredService<IOptionsMonitor<RateLimitingOptions>>(),
            new HttpContextAccessor());
        foreach (var policy in section.GetChildren())
        {
            var name = System.Text.Json.JsonNamingPolicy.KebabCaseLower.ConvertName(policy.Key);
            (await limiter.IsAllowedAsync((name, "local-partition"))).Should().BeTrue(name);
        }
    }

    [Fact]
    public async Task RefreshQuotaIsPerIpAndIndependentOfRegistration()
    {
        await using var redis = new RedisBuilder("redis:7-alpine").Build();
        await redis.StartAsync();
        using var connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        var context = new DefaultHttpContext();
        var accessor = new HttpContextAccessor { HttpContext = context };
        using var services = new ServiceCollection().AddSingleton<IConnectionMultiplexer>(connection)
            .Configure<RateLimitingOptions>(o =>
            {
                o.AuthRefreshIp = new() { Limit = 1, WindowSeconds = 60 };
                o.AuthRegister = new() { Limit = 2, WindowSeconds = 60 };
            }).BuildServiceProvider();
        var gate = new RedisAuthRateLimitGate(new RedisRateLimiter(services,
            services.GetRequiredService<IOptionsMonitor<RateLimitingOptions>>(), accessor), accessor);

        context.Connection.RemoteIpAddress = IPAddress.Loopback;
        context.Request.Path = "/api/v1/auth/refresh";
        (await gate.IsAllowedAsync(default)).Should().BeTrue();
        (await gate.IsAllowedAsync(default)).Should().BeFalse();
        int.Parse(context.Response.Headers.RetryAfter.ToString()).Should().BeInRange(1, 60);
        context.Request.Path = "/api/v1/auth/register";
        (await gate.IsAllowedAsync(default)).Should().BeTrue();
        context.Request.Path = "/api/v1/auth/refresh";
        context.Connection.RemoteIpAddress = IPAddress.IPv6Loopback;
        (await gate.IsAllowedAsync(default)).Should().BeTrue();
    }
}
