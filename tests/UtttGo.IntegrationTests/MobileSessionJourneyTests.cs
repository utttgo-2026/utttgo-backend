using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using StackExchange.Redis;
using Testcontainers.Redis;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class MobileSessionJourneyTests
{
    [Theory]
    [InlineData("rotation")]
    [InlineData("parallel")]
    [InlineData("logout")]
    [InlineData("replace")]
    [InlineData("remote-failure")]
    public async Task TwoHostsShareOneRenewableSession(string scenario)
    {
        await using var redis = new RedisBuilder("redis:7-alpine").Build();
        await redis.StartAsync();
        using var connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        var provider = new Provider();
        WebApplicationFactory<Program> Host() => new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.AddSingleton<IConnectionMultiplexer>(connection);
            s.AddSingleton<ISupabaseLogin>(provider);
            s.AddSingleton<ISupabaseRefresh>(provider);
            s.AddSingleton<ISupabaseSessionIdentity>(provider);
            s.AddSingleton<ILoginProfileRepository>(provider);
            s.AddSingleton<IAuthRateLimitGate>(provider);
            s.Configure<SupabaseJwtOptions>(o => { o.Secret = provider.Key; o.Issuer = "issuer"; o.Audience = "mobile"; });
            s.Configure<SupabaseOptions>(o => { o.Url = "https://local.invalid"; o.AnonKey = "fixture"; });
            s.AddHttpClient("SupabaseLogout").ConfigurePrimaryHttpMessageHandler(() => new LogoutHandler(scenario == "remote-failure"));
        }));
        using var first = Host(); using var second = Host();
        using var a = first.CreateClient(); using var b = second.CreateClient();
        async Task<(string Access, string Refresh)> Pair(HttpResponseMessage r)
        {
            using (r)
            {
                r.StatusCode.Should().Be(HttpStatusCode.OK);
                var json = await r.Content.ReadFromJsonAsync<JsonElement>();
                var pair = (json.GetProperty("accessToken").GetString()!, json.GetProperty("refreshToken").GetString()!);
                (r.Headers.CacheControl?.NoStore == true).Should().BeTrue();
                return pair;
            }
        }
        Task<HttpResponseMessage> Login() => a.PostAsJsonAsync("/api/v1/auth/login", new { email = Provider.Email, password = "local-only" });
        Task<HttpResponseMessage> Refresh(HttpClient client, string token) => client.PostAsJsonAsync("/api/v1/auth/refresh", new { refreshToken = token });
        async Task Check(HttpClient client, string token, bool logout, HttpStatusCode status)
        {
            using var req = new HttpRequestMessage(logout ? HttpMethod.Post : HttpMethod.Get, logout ? "/api/v1/auth/logout" : "/api/v1/auth/me");
            req.Headers.Authorization = new("Bearer", token);
            using var response = await client.SendAsync(req);
            response.StatusCode.Should().Be(status);
        }
        var one = await Pair(await Login());
        if (scenario == "remote-failure")
        {
            await Check(a, one.Access, true, HttpStatusCode.ServiceUnavailable);
            await Check(b, one.Access, false, HttpStatusCode.Unauthorized);
            (await Refresh(b, one.Refresh)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            return;
        }
        if (scenario == "rotation")
        {
            await Task.Delay(TimeSpan.FromSeconds(5));
            await Check(b, one.Access, false, HttpStatusCode.Unauthorized);
            var two = await Pair(await Refresh(b, one.Refresh));
            await Check(a, two.Access, false, HttpStatusCode.OK);
            (await Refresh(a, one.Refresh)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            var three = await Pair(await Refresh(a, two.Refresh));
            await Check(b, three.Access, false, HttpStatusCode.OK);
            (await Refresh(b, two.Refresh)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            await Check(a, three.Access, true, HttpStatusCode.NoContent);
            await Check(b, three.Access, false, HttpStatusCode.Unauthorized);
            (await Refresh(b, three.Refresh)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        }
        else
        {
            provider.Pause = true;
            var pending = Refresh(b, one.Refresh);
            await provider.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            try
            {
                if (scenario == "parallel") (await Refresh(a, one.Refresh)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
                else if (scenario == "logout") await Check(a, one.Access, true, HttpStatusCode.NoContent);
                else await Pair(await Login());
            }
            finally { provider.Resume.TrySetResult(); }
            using var result = await pending;
            result.StatusCode.Should().Be(scenario == "parallel" ? HttpStatusCode.OK : HttpStatusCode.Unauthorized);
            provider.RefreshCalls.Should().Be(1);
        }
    }

    [Fact]
    public async Task RotationCapsBothIdleTtlsAtOriginalAbsoluteDeadline()
    {
        await using var redis = new RedisBuilder("redis:7-alpine").Build();
        await redis.StartAsync();
        using var connection = await ConnectionMultiplexer.ConnectAsync(redis.GetConnectionString());
        using var services = new ServiceCollection().AddSingleton<IConnectionMultiplexer>(connection).BuildServiceProvider();
        var sessions = new RedisActiveSessionRegistry(services);
        var db = connection.GetDatabase();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var refresh = Guid.NewGuid().ToString();
        await sessions.ReplaceAsync("subject", "g1", now + 300, refresh, default, "family");
        var current = ((string)(await db.StringGetAsync("session:current:subject"))!).Split('|');
        long.Parse(current[3]).Should().BeInRange(now + 30 * 86400 - 2, now + 30 * 86400 + 2);
        (await db.KeyTimeToLiveAsync("session:refresh:" + SessionToken.HashRefreshToken(refresh)))!.Value.TotalDays.Should().BeInRange(6.99, 7);
        // Advance the stored absolute deadline to exercise day 30 without sleeping.
        current[3] = (now + 60).ToString();
        await db.StringSetAsync("session:current:subject", string.Join('|', current), TimeSpan.FromSeconds(60));
        var reserved = await sessions.ReserveAsync(SessionToken.HashRefreshToken(refresh), default);
        var next = SessionToken.HashRefreshToken(Guid.NewGuid().ToString());
        (await sessions.RotateAsync(reserved, "g2", now + 300, next, default)).Should().BeTrue();
        foreach (var key in new[] { "session:current:subject", "session:refresh:" + next })
            (await db.KeyTimeToLiveAsync(key))!.Value.TotalSeconds.Should().BeInRange(1, 60);
    }

    private sealed class LogoutHandler(bool fail) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(new HttpResponseMessage(!fail && request.RequestUri?.Query == "?scope=local" ? HttpStatusCode.NoContent : HttpStatusCode.BadRequest));
    }

    private sealed class Provider : ISupabaseLogin, ISupabaseRefresh, ILoginProfileRepository, ISupabaseSessionIdentity, IAuthRateLimitGate
    {
        internal const string Email = "mobile@uttt.edu.mx";
        public string Key { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        public bool Pause;
        public int RefreshCalls;
        public readonly TaskCompletionSource Entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public readonly TaskCompletionSource Resume = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Task<bool> IsAllowedAsync(CancellationToken ct) => Task.FromResult(true);
        public Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken ct) => Task.FromResult<LocalLoginProfile?>(new("id", subject, Email, "Active", ["Buyer"], "Test"));
        Task<ConfirmedSessionIdentity?> ISupabaseSessionIdentity.FindBySubjectAsync(string subject, CancellationToken ct) => Task.FromResult<ConfirmedSessionIdentity?>(new(subject, Email, true));
        public Task<SupabaseLoginResult> AuthenticateAndCheckConfirmationAsync(string email, string password, CancellationToken ct) => Task.FromResult(new SupabaseLoginResult(true, true, "subject", Email, Jwt(4), 4, Guid.NewGuid().ToString()));
        public async Task<SupabaseRefreshResult> RefreshAsync(string refreshToken, CancellationToken ct)
        {
            Interlocked.Increment(ref RefreshCalls);
            Entered.TrySetResult();
            if (Pause) await Resume.Task.WaitAsync(TimeSpan.FromSeconds(10), ct);
            return new(true, true, "subject", Email, Jwt(300), 300, Guid.NewGuid().ToString());
        }
        private string Jwt(int seconds) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken("issuer", "mobile",
            [new Claim("sub", "subject"), new Claim("session_id", "stable-family"), new Claim("jti", Guid.NewGuid().ToString())],
            expires: DateTime.UtcNow.AddSeconds(seconds), signingCredentials: new SigningCredentials(new SymmetricSecurityKey(System.Text.Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256)));
    }
}
