using FluentAssertions;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Contracts;
using UTTTGO.Api.Modules.Identity.Validators;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class LoginServiceTests
{
    private const string Email = "a@uttt.edu.mx";
    private static readonly string Token = UtttGo.Tests.LoginSessionFixture.Token("sub-1");
    private static readonly SupabaseLoginResult Authenticated = new(true, true, "sub-1", Email, Token, 3600, "refresh-fixture");
    private static readonly LocalLoginProfile Active = new("local-1", "sub-1", Email, "Active", ["Seller"]);

    [Fact]
    public async Task VerifiedActiveProfileReturnsOnlyLocalRolesAndSupabaseToken()
    {
        var result = await CreateService(Authenticated, Active).LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.Success);
        result.Response.Should().BeEquivalentTo(new LoginResponse(Token, 3600, "Bearer",
            new LoginUserResponse("local-1", ["Seller"], "Active"), "generation", "refresh-fixture"));
        result.Response!.User.Roles.Should().Equal("Seller");
    }

    [Fact]
    public async Task SuccessfulPasswordLoginMarksTheExactAccessTokenAsReauthenticated()
    {
        var reauthentication = new RecordingReauthentication();
        var result = await CreateService(Authenticated, Active, reauthentication)
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.Success);
        reauthentication.Token.Should().Be(Token);
        reauthentication.ExpiresIn.Should().Be(3600);
    }

    [Fact]
    public async Task ConfirmedPendingBuyerIsActivatedAndCanLogIn()
    {
        var profiles = new ActivatingProfiles(Active with { AccountStatus = "PendingEmailVerification" });
        var result = await new LoginService(new TestGate(), new TestSupabase(Authenticated), profiles,
            new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture()).LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.Success);
        result.Response!.User.AccountStatus.Should().Be("Active");
        profiles.Activations.Should().Be(1);
    }

    [Fact]
    public async Task UnconfirmedPendingBuyerIsNotActivated()
    {
        var profiles = new ActivatingProfiles(Active with { AccountStatus = "PendingEmailVerification" });
        var result = await new LoginService(new TestGate(),
            new TestSupabase(Authenticated with { EmailConfirmed = false }), profiles, new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture())
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        profiles.Activations.Should().Be(0);
    }

    [Theory]
    [InlineData("Deleted")]
    public async Task ConfirmedButNonPendingProfileIsNeverActivated(string status)
    {
        var profiles = new ActivatingProfiles(Active with { AccountStatus = status });
        var result = await new LoginService(new TestGate(), new TestSupabase(Authenticated), profiles,
            new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture()).LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        profiles.Activations.Should().Be(0);
    }

    [Fact]
    public async Task SuspendedProfileReturnsExplicitAccountSuspendedOutcome()
    {
        var result = await CreateService(Authenticated, Active with { AccountStatus = "Suspended" })
            .LoginAsync(Email, "private-password", default);
        result.Outcome.Should().Be(LoginOutcome.AccountSuspended);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task ConcurrentSuspensionDuringActivationDoesNotIssueToken()
    {
        var profiles = new ActivatingProfiles(Active with { AccountStatus = "PendingEmailVerification" },
            changedStatus: "Suspended");
        var result = await new LoginService(new TestGate(), new TestSupabase(Authenticated), profiles,
            new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture()).LoginAsync(Email, "private-password", default);

        result.Response.Should().BeNull();
        profiles.Activations.Should().Be(1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    public async Task InvalidOrUnconfirmedProviderResponseNeverReturnsToken(bool valid, bool confirmed)
    {
        var result = await CreateService(Authenticated with { CredentialsValid = valid, EmailConfirmed = confirmed },
            Active).LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Theory]
    [InlineData("Deleted")]
    public async Task InactiveProfileNeverReturnsToken(string status)
    {
        var result = await CreateService(Authenticated, Active with { AccountStatus = status })
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task SuspendedProfileNeverReturnsToken()
    {
        var result = await CreateService(Authenticated, Active with { AccountStatus = "Suspended" })
            .LoginAsync(Email, "private-password", default);
        result.Outcome.Should().Be(LoginOutcome.AccountSuspended);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task MissingProfileDoesNotAutoCreateOrReturnToken()
    {
        var result = await CreateService(Authenticated, null).LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task ExternalDomainGetsGenericErrorWithoutSession()
    {
        var result = await CreateService(Authenticated, Active)
            .LoginAsync("a@other.edu.mx", "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Theory]
    [InlineData("different-sub", "a@uttt.edu.mx")]
    [InlineData("sub-1", "different@uttt.edu.mx")]
    public async Task MismatchedProfileIsRejected(string subject, string email)
    {
        var result = await CreateService(Authenticated, Active with { SupabaseUserId = subject, Email = email })
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
    }

    [Theory]
    [InlineData(null, "a@uttt.edu.mx")]
    [InlineData("sub-1", "another@uttt.edu.mx")]
    public async Task ProviderIdentityMustMatchRequestedEmail(string? subject, string email)
    {
        var result = await CreateService(Authenticated with { Subject = subject, Email = email }, Active)
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Theory]
    [InlineData(null, 3600)]
    [InlineData("test-only-jwt", 0)]
    public async Task MissingOrExpiredTokenCannotBeReturned(string? token, long expiresIn)
    {
        var result = await CreateService(Authenticated with { AccessToken = token, ExpiresIn = expiresIn }, Active)
            .LoginAsync(Email, "private-password", default);

        result.Outcome.Should().Be(LoginOutcome.Unavailable);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task RevokedOrUnverifiedJwtIsRejected()
    {
        var service = new LoginService(new TestGate(), new TestSupabase(Authenticated),
            new TestProfiles(Active), new TestJwtGate(false), new UtttGo.Tests.LoginSessionFixture());

        var result = await service.LoginAsync(Email, "private-password", default);
        result.Outcome.Should().Be(LoginOutcome.InvalidCredentials);
        result.Response.Should().BeNull();
    }

    [Fact]
    public async Task RedisFailureStopsAuthentication()
    {
        var service = new LoginService(new TestGate(throws: true), new TestSupabase(Authenticated),
            new TestProfiles(Active), new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture());

        (await service.LoginAsync(Email, "private-password", default)).Outcome.Should().Be(LoginOutcome.Unavailable);
    }

    [Fact]
    public async Task RepositoryFailureDoesNotReturnSession()
    {
        var service = new LoginService(new TestGate(), new TestSupabase(Authenticated),
            new TestProfiles(Active, throws: true), new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture());

        (await service.LoginAsync(Email, "private-password", default)).Response.Should().BeNull();
    }

    [Fact]
    public async Task TokenGateFailureDoesNotReturnSession()
    {
        var service = new LoginService(new TestGate(), new TestSupabase(Authenticated),
            new TestProfiles(Active), new TestJwtGate(throws: true), new UtttGo.Tests.LoginSessionFixture());

        (await service.LoginAsync(Email, "private-password", default)).Outcome.Should().Be(LoginOutcome.Unavailable);
    }

    [Fact]
    public async Task RateLimitDenialDoesNotReturnSession()
    {
        var service = new LoginService(new TestGate(allowed: false), new TestSupabase(Authenticated),
            new TestProfiles(Active), new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture());

        (await service.LoginAsync(Email, "private-password", default)).Outcome.Should().Be(LoginOutcome.RateLimited);
    }

    [Fact]
    public void PrivilegedFieldsFailValidation()
    {
        var request = new LoginRequest
        {
            Email = Email,
            Password = "private-password",
            UnknownFields = new Dictionary<string, System.Text.Json.JsonElement> { ["roles"] = default }
        };

        new LoginRequestValidator().Validate(request).IsValid.Should().BeFalse();
    }

    private static LoginService CreateService(SupabaseLoginResult provider, LocalLoginProfile? profile,
        IExplicitReauthenticationStore? reauthentication = null) =>
        new(new TestGate(), new TestSupabase(provider), new TestProfiles(profile), new TestJwtGate(), new UtttGo.Tests.LoginSessionFixture(), reauthentication);

    private sealed class TestGate(bool allowed = true, bool throws = false) : IAuthRateLimitGate
    {
        public Task<bool> IsAllowedAsync(CancellationToken cancellationToken) => throws
            ? throw new ExternalDependencyUnavailableException()
            : Task.FromResult(allowed);
    }

    private sealed class TestSupabase(SupabaseLoginResult result) : ISupabaseLogin
    {
        public Task<SupabaseLoginResult> AuthenticateAndCheckConfirmationAsync(string email, string password,
            CancellationToken cancellationToken) => Task.FromResult(result);
    }

    private sealed class TestProfiles(LocalLoginProfile? profile, bool throws = false) : ILoginProfileRepository
    {
        public Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken cancellationToken) =>
            throws ? throw new ExternalDependencyUnavailableException() : Task.FromResult(profile);
    }

    private sealed class ActivatingProfiles(LocalLoginProfile profile, string? changedStatus = null)
        : ILoginProfileRepository
    {
        public int Activations { get; private set; }

        public Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken cancellationToken) =>
            Task.FromResult<LocalLoginProfile?>(profile);

        public Task<LocalLoginProfile?> ActivatePendingAsync(LocalLoginProfile pending,
            CancellationToken cancellationToken)
        {
            Activations++;
            return Task.FromResult<LocalLoginProfile?>(changedStatus is null
                ? pending with { AccountStatus = "Active" }
                : pending with { AccountStatus = changedStatus });
        }
    }

    private sealed class TestJwtGate(bool valid = true, bool throws = false) : ILoginJwtGate
    {
        public Task<bool> IsValidAndNotRevokedAsync(string token, string subject, CancellationToken cancellationToken) =>
            throws ? throw new ExternalDependencyUnavailableException() : Task.FromResult(valid);
    }

    private sealed class RecordingReauthentication : IExplicitReauthenticationStore
    {
        public string? Token { get; private set; }
        public long ExpiresIn { get; private set; }

        public Task MarkAsync(string accessToken, long expiresIn, CancellationToken cancellationToken)
        {
            Token = accessToken;
            ExpiresIn = expiresIn;
            return Task.CompletedTask;
        }

        public Task<bool> IsRecentAsync(string accessToken, CancellationToken cancellationToken) =>
            Task.FromResult(string.Equals(Token, accessToken, StringComparison.Ordinal));
    }
}
