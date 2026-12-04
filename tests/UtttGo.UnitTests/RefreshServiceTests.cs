using System.IdentityModel.Tokens.Jwt;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Contracts;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class RefreshServiceTests
{
    [Fact]
    public async Task CurrentRefreshAtomicallyReplacesSessionAndReturnsSessionId()
    {
        var sessions = new Sessions(RefreshSessionValidation.Current);
        var service = Service(sessions, new SupabaseRefreshResult(true, true, "sub-1", "a@uttt.edu.mx",
            Token("new"), 3600, "rotated-refresh"));

        var result = await service.RefreshAsync("current-refresh", default);

        result.Outcome.Should().Be(RefreshOutcome.Success);
        result.Response!.SessionId.Should().Be("new");
        sessions.Replacements.Should().ContainSingle(x => x.RefreshToken == "rotated-refresh");
    }

    [Fact]
    public async Task ReplacedRefreshReturnsExplicitOutcomeWithoutCallingProvider()
    {
        var provider = new Provider(new SupabaseRefreshResult(true, true, "sub-1", "a@uttt.edu.mx",
            Token("new"), 3600));
        var service = new RefreshService(provider, new Profiles(), Services(new Sessions(RefreshSessionValidation.Replaced)));

        var result = await service.RefreshAsync("old-refresh", default);

        result.Outcome.Should().Be(RefreshOutcome.Replaced);
        provider.Calls.Should().Be(0);
    }

    private static RefreshService Service(Sessions sessions, SupabaseRefreshResult result) =>
        new(new Provider(result), new Profiles(), Services(sessions));

    private static IServiceProvider Services(Sessions sessions) =>
        new ServiceCollection().AddSingleton<IActiveSessionRegistry>(sessions).BuildServiceProvider();

    private static string Token(string id) => new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
        claims: [new(System.IdentityModel.Tokens.Jwt.JwtRegisteredClaimNames.Jti, id)],
        expires: DateTime.UtcNow.AddMinutes(5)));

    private sealed class Provider(SupabaseRefreshResult result) : ISupabaseRefresh
    {
        public int Calls { get; private set; }
        public Task<SupabaseRefreshResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(result);
        }
    }

    private sealed class Profiles : ILoginProfileRepository
    {
        public Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken cancellationToken) =>
            Task.FromResult<LocalLoginProfile?>(new("local", "sub-1", "a@uttt.edu.mx", "Active", ["Buyer"]));
    }

    private sealed class Sessions(RefreshSessionValidation validation) : IActiveSessionRegistry
    {
        public List<(string RefreshToken, string SessionId)> Replacements { get; } = [];
        public Task<RefreshSessionValidation> ValidateRefreshTokenAsync(string refreshTokenHash, CancellationToken cancellationToken) =>
            Task.FromResult(validation);
        public Task<SessionReplacement> ReplaceAsync(string userId, string revocationId, long expiresAtUnix,
            string? refreshToken, CancellationToken cancellationToken)
        {
            Replacements.Add((refreshToken ?? "", revocationId));
            return Task.FromResult(new SessionReplacement(null));
        }
        public Task<bool> CompareAndDeleteAsync(string supabaseUserId, string revocationId, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }
}
