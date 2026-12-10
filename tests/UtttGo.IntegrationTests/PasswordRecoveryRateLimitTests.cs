using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using StackExchange.Redis;
using Testcontainers.Redis;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

// Requires Docker (Testcontainers Redis). Not executed in environments without Docker.
public sealed class PasswordRecoveryRateLimitTests
{
    [Fact]
    public async Task RecoveryEmailLimitDeniesAfterConfiguredWindowAndIsPerAddress()
    {
        var section = new ConfigurationBuilder().SetBasePath(AppContext.BaseDirectory)
            .AddJsonFile("appsettings.json").Build().GetSection("RateLimiting");
        await using var redis = new RedisBuilder("redis:7-alpine").Build();
        await redis.StartAsync();
        using var connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        var accessor = new HttpContextAccessor
        {
            HttpContext = new DefaultHttpContext { Connection = { RemoteIpAddress = IPAddress.Parse("203.0.113.7") } }
        };
        using var services = new ServiceCollection().AddSingleton<IConnectionMultiplexer>(connection)
            .Configure<RateLimitingOptions>(section).BuildServiceProvider();
        var limiter = new RedisRateLimiter(services, services.GetRequiredService<IOptionsMonitor<RateLimitingOptions>>(),
            accessor);
        var gate = new RedisPasswordRecoveryRateLimitGate(limiter);

        var limit = section.GetValue<int>("AuthRecoveryEmail:Limit");
        for (var i = 0; i < limit; i++)
            (await gate.IsAllowedAsync("victim@uttt.edu.mx", default)).Should().BeTrue();
        (await gate.IsAllowedAsync("victim@uttt.edu.mx", default)).Should().BeFalse();
        (await gate.IsAllowedAsync("other@uttt.edu.mx", default)).Should().BeTrue();
    }
}
