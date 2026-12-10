using System.Net;
using System.Text;
using FluentAssertions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Contracts;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Modules.Identity.Validators;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class PasswordRecoveryServiceTests
{
    [Fact]
    public async Task RequestNormalizesEmailAndAnswersAcceptedWithoutBranchingOnExistence()
    {
        var supabase = new RecoverySupabaseDouble();
        var service = new PasswordRecoveryService(new GateDouble(true), supabase, new RevokerDouble());

        (await service.RequestAsync("  Alumno@UTTT.edu.mx ", default)).Should().Be(PasswordRecoveryRequestOutcome.Accepted);
        supabase.RecoveredEmails.Should().Equal("alumno@uttt.edu.mx");
    }

    [Fact]
    public async Task RateLimitedRequestNeverCallsSupabase()
    {
        var supabase = new RecoverySupabaseDouble();
        var service = new PasswordRecoveryService(new GateDouble(false), supabase, new RevokerDouble());

        (await service.RequestAsync("a@uttt.edu.mx", default)).Should().Be(PasswordRecoveryRequestOutcome.RateLimited);
        supabase.RecoveredEmails.Should().BeEmpty();
    }

    [Fact]
    public async Task ProviderFaultIsUnavailableAndNeverAccepted()
    {
        var supabase = new RecoverySupabaseDouble { Throws = true };
        var service = new PasswordRecoveryService(new GateDouble(true), supabase, new RevokerDouble());

        (await service.RequestAsync("a@uttt.edu.mx", default)).Should().Be(PasswordRecoveryRequestOutcome.Unavailable);
    }

    [Fact]
    public async Task RateLimitFaultFailsClosed()
    {
        var supabase = new RecoverySupabaseDouble();
        var service = new PasswordRecoveryService(new GateDouble(throws: true), supabase, new RevokerDouble());

        (await service.RequestAsync("a@uttt.edu.mx", default)).Should().Be(PasswordRecoveryRequestOutcome.Unavailable);
        supabase.RecoveredEmails.Should().BeEmpty();
    }

    [Fact]
    public async Task SuccessfulResetRevokesSessionsGlobally()
    {
        var revoker = new RevokerDouble();
        var service = new PasswordRecoveryService(new GateDouble(true),
            new RecoverySupabaseDouble { Update = SupabasePasswordUpdateResult.Updated }, revoker);

        (await service.ResetAsync("recovery-token", "NewSecret-1", default)).Should().Be(PasswordResetOutcome.Updated);
        revoker.Revoked.Should().Equal("recovery-token");
    }

    [Theory]
    [InlineData(SupabasePasswordUpdateResult.InvalidToken, PasswordResetOutcome.InvalidToken)]
    [InlineData(SupabasePasswordUpdateResult.WeakPassword, PasswordResetOutcome.WeakPassword)]
    [InlineData(SupabasePasswordUpdateResult.Rejected, PasswordResetOutcome.Rejected)]
    public async Task FailedResetDoesNotRevokeSessions(SupabasePasswordUpdateResult update, PasswordResetOutcome expected)
    {
        var revoker = new RevokerDouble();
        var service = new PasswordRecoveryService(new GateDouble(true),
            new RecoverySupabaseDouble { Update = update }, revoker);

        (await service.ResetAsync("token", "password", default)).Should().Be(expected);
        revoker.Revoked.Should().BeEmpty();
    }

    [Fact]
    public async Task ResetRateLimitedNeverCallsSupabase()
    {
        var supabase = new RecoverySupabaseDouble { Update = SupabasePasswordUpdateResult.Updated };
        var service = new PasswordRecoveryService(new GateDouble(false), supabase, new RevokerDouble());

        (await service.ResetAsync("token", "password", default)).Should().Be(PasswordResetOutcome.RateLimited);
        supabase.UpdateCalls.Should().Be(0);
    }

    [Fact]
    public async Task ResetProviderFaultIsUnavailable()
    {
        var service = new PasswordRecoveryService(new GateDouble(true),
            new RecoverySupabaseDouble { Throws = true }, new RevokerDouble());

        (await service.ResetAsync("token", "password", default)).Should().Be(PasswordResetOutcome.Unavailable);
    }

    private sealed class GateDouble(bool allowed = true, bool throws = false) : IPasswordRecoveryRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string? email, CancellationToken cancellationToken) =>
            throws ? throw new InvalidOperationException("redis down") : Task.FromResult(allowed);
    }

    private sealed class RecoverySupabaseDouble : ISupabasePasswordRecovery
    {
        public bool Throws { get; init; }
        public SupabasePasswordUpdateResult Update { get; init; }
        public List<string> RecoveredEmails { get; } = [];
        public int UpdateCalls { get; private set; }

        public Task RequestRecoveryAsync(string email, CancellationToken cancellationToken)
        {
            if (Throws) throw new ExternalDependencyUnavailableException();
            RecoveredEmails.Add(email);
            return Task.CompletedTask;
        }

        public Task<SupabasePasswordUpdateResult> UpdatePasswordAsync(string accessToken, string newPassword,
            CancellationToken cancellationToken)
        {
            UpdateCalls++;
            if (Throws) throw new ExternalDependencyUnavailableException();
            return Task.FromResult(Update);
        }
    }

    private sealed class RevokerDouble : ISupabaseSessionRevoker
    {
        public List<string> Revoked { get; } = [];

        public Task RevokeGloballyAsync(string accessToken, CancellationToken cancellationToken)
        {
            Revoked.Add(accessToken);
            return Task.CompletedTask;
        }
    }
}

public sealed class SupabasePasswordRecoveryClientTests
{
    private const string Url = "https://project.supabase.co";

    [Fact]
    public async Task RecoverPostsOnlyEmailToConfiguredEndpointWithoutRedirectByDefault()
    {
        var (client, handler) = Create(HttpStatusCode.OK, "{}");

        await client.RequestRecoveryAsync("alumno@uttt.edu.mx", default);

        handler.Path.Should().Be("/auth/v1/recover");
        handler.Query.Should().BeEmpty();
        handler.Method.Should().Be(HttpMethod.Post);
        handler.ApiKey.Should().Be("anon-key-test");
        handler.Body.Should().Be("""{"email":"alumno@uttt.edu.mx"}""");
    }

    [Fact]
    public async Task RecoverSendsConfiguredRedirectAsEncodedQuery()
    {
        var (client, handler) = Create(HttpStatusCode.OK, "{}", redirect: "utttgo://reset-password?x=1");

        await client.RequestRecoveryAsync("a@uttt.edu.mx", default);

        handler.Query.Should().Be("?redirect_to=" + Uri.EscapeDataString("utttgo://reset-password?x=1"));
    }

    [Fact]
    public async Task InvalidConfiguredRedirectIsOmittedInsteadOfSent()
    {
        var (client, handler) = Create(HttpStatusCode.OK, "{}", redirect: "not a uri#fragment");

        await client.RequestRecoveryAsync("a@uttt.edu.mx", default);

        handler.Query.Should().BeEmpty();
    }

    [Theory]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task NonServerRecoveryAnswersDoNotThrowSoCallerStaysGeneric(HttpStatusCode status)
    {
        var (client, _) = Create(status, """{"error_code":"over_email_send_rate_limit"}""");

        await FluentActions.Invoking(() => client.RequestRecoveryAsync("a@uttt.edu.mx", default))
            .Should().NotThrowAsync();
    }

    [Fact]
    public async Task RecoverServerFaultIsUnavailable()
    {
        var (client, _) = Create(HttpStatusCode.ServiceUnavailable, "{}");

        await FluentActions.Invoking(() => client.RequestRecoveryAsync("a@uttt.edu.mx", default))
            .Should().ThrowAsync<ExternalDependencyUnavailableException>();
    }

    [Fact]
    public async Task MissingSupabaseConfigurationIsUnavailableWithoutCallingProvider()
    {
        var (client, handler) = Create(HttpStatusCode.OK, "{}", url: "");

        await FluentActions.Invoking(() => client.RequestRecoveryAsync("a@uttt.edu.mx", default))
            .Should().ThrowAsync<ExternalDependencyUnavailableException>();
        handler.Calls.Should().Be(0);
    }

    [Fact]
    public async Task UpdateSendsBearerAndPasswordToUserEndpoint()
    {
        var (client, handler) = Create(HttpStatusCode.OK, """{"id":"sub-1"}""");

        (await client.UpdatePasswordAsync("recovery-token", "NewSecret-1", default))
            .Should().Be(SupabasePasswordUpdateResult.Updated);
        handler.Path.Should().Be("/auth/v1/user");
        handler.Method.Should().Be(HttpMethod.Put);
        handler.Bearer.Should().Be("recovery-token");
        handler.Body.Should().Be("""{"password":"NewSecret-1"}""");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "bad_jwt", SupabasePasswordUpdateResult.InvalidToken)]
    [InlineData(HttpStatusCode.Forbidden, "session_not_found", SupabasePasswordUpdateResult.InvalidToken)]
    [InlineData(HttpStatusCode.UnprocessableEntity, "weak_password", SupabasePasswordUpdateResult.WeakPassword)]
    [InlineData(HttpStatusCode.BadRequest, "same_password", SupabasePasswordUpdateResult.Rejected)]
    public async Task UpdateMapsProviderRefusalsWithoutLeakingDetails(HttpStatusCode status, string code,
        SupabasePasswordUpdateResult expected)
    {
        var (client, _) = Create(status, $$"""{"error_code":"{{code}}","message":"secret-detail"}""");

        (await client.UpdatePasswordAsync("recovery-token", "NewSecret-1", default)).Should().Be(expected);
    }

    [Fact]
    public async Task UpdateServerFaultIsUnavailable()
    {
        var (client, _) = Create(HttpStatusCode.InternalServerError, "{}");

        await FluentActions.Invoking(() => client.UpdatePasswordAsync("t", "p", default))
            .Should().ThrowAsync<ExternalDependencyUnavailableException>();
    }

    [Fact]
    public async Task LogsContainOnlyStatusAndSafeCodeNeverTokensOrPasswords()
    {
        var logger = new RecordingLogger();
        var (client, _) = Create(HttpStatusCode.ServiceUnavailable,
            """{"error_code":"unexpected_failure","email":"private@uttt.edu.mx","access_token":"private-token"}""",
            logger: logger);

        await FluentActions.Invoking(() => client.UpdatePasswordAsync("private-token", "private-password", default))
            .Should().ThrowAsync<ExternalDependencyUnavailableException>();
        var text = string.Join("\n", logger.Messages);
        text.Should().Contain("503").And.Contain("unexpected_failure");
        text.Should().NotContain("private").And.NotContain("access_token");
    }

    private static (SupabasePasswordRecoveryClient Client, Handler Handler) Create(HttpStatusCode status, string body,
        string url = Url, string? redirect = null, ILogger<SupabasePasswordRecoveryClient>? logger = null)
    {
        var handler = new Handler(status, body);
        var http = new HttpClient(handler) { BaseAddress = null };
        var client = new SupabasePasswordRecoveryClient(http,
            Options.Create(new SupabaseOptions { Url = url, AnonKey = "anon-key-test" }),
            Options.Create(new PasswordRecoveryOptions { RedirectUrl = redirect }),
            logger ?? NullLogger<SupabasePasswordRecoveryClient>.Instance);
        return (client, handler);
    }

    private sealed class Handler(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public int Calls { get; private set; }
        public string Path { get; private set; } = "";
        public string Query { get; private set; } = "";
        public HttpMethod? Method { get; private set; }
        public string? ApiKey { get; private set; }
        public string? Bearer { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Calls++;
            Path = request.RequestUri!.AbsolutePath;
            Query = request.RequestUri.Query;
            Method = request.Method;
            ApiKey = request.Headers.TryGetValues("apikey", out var keys) ? keys.Single() : null;
            Bearer = request.Headers.Authorization?.Parameter;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
        }
    }

    private sealed class RecordingLogger : ILogger<SupabasePasswordRecoveryClient>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
    }
}

public sealed class PasswordRecoveryValidatorTests
{
    private readonly ForgotPasswordRequestValidator forgot = new();
    private readonly ResetPasswordRequestValidator reset = new();

    [Theory]
    [InlineData("a@uttt.edu.mx", true)]
    [InlineData("not-an-email", false)]
    [InlineData("", false)]
    public void ForgotEmailMustBeAddress(string email, bool valid) =>
        forgot.Validate(new ForgotPasswordRequest { Email = email }).IsValid.Should().Be(valid);

    [Fact]
    public void ForgotRejectsPrivilegedUnknownFields()
    {
        var fields = new Dictionary<string, System.Text.Json.JsonElement>
        {
            ["role"] = System.Text.Json.JsonDocument.Parse("\"Admin\"").RootElement
        };
        forgot.Validate(new ForgotPasswordRequest { Email = "a@uttt.edu.mx", UnknownFields = fields }).IsValid
            .Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ResetRequiresNonBlankPassword(string? password) =>
        reset.Validate(new ResetPasswordRequest { AccessToken = "t", NewPassword = password }).IsValid.Should().BeFalse();

    [Fact]
    public void ResetRequiresAccessToken() =>
        reset.Validate(new ResetPasswordRequest { AccessToken = "", NewPassword = "NewSecret-1" }).IsValid.Should().BeFalse();

    [Fact]
    public void ResetAcceptsWellFormedBody() =>
        reset.Validate(new ResetPasswordRequest { AccessToken = "t", NewPassword = "NewSecret-1" }).IsValid.Should().BeTrue();
}
