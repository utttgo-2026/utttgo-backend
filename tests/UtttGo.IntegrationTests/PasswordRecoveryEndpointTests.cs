using System.Net;
using System.Net.Http.Json;
using System.Text;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class PasswordRecoveryEndpointTests
{
    private const string Forgot = "/api/v1/auth/forgot-password";
    private const string Reset = "/api/v1/auth/reset-password";
    private const string GenericMessage =
        "Si el correo está registrado, recibirás instrucciones para restablecer tu contraseña.";

    [Fact]
    public async Task ForgotPasswordAnswersIdenticallyForRegisteredAndUnknownAddresses()
    {
        var known = new RecoveryDouble();
        var unknown = new RecoveryDouble();
        using var a = Factory(known, new GateDouble(true)).CreateClient();
        using var b = Factory(unknown, new GateDouble(true)).CreateClient();

        using var first = await a.PostAsJsonAsync(Forgot, new { email = "alumno@uttt.edu.mx" });
        using var second = await b.PostAsJsonAsync(Forgot, new { email = "nadie@uttt.edu.mx" });

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(first.StatusCode);
        var body = await first.Content.ReadAsStringAsync();
        body.Should().Be($$"""{"message":"{{GenericMessage}}"}""");
        (await second.Content.ReadAsStringAsync()).Should().Be(body);
        body.Should().NotContain("alumno@").And.NotContain("userId");
    }

    [Fact]
    public async Task ForgotPasswordHandsNormalizedEmailToProviderOnly()
    {
        var recovery = new RecoveryDouble();
        using var client = Factory(recovery, new GateDouble(true)).CreateClient();

        using var response = await client.PostAsJsonAsync(Forgot, new { email = " Alumno@UTTT.edu.mx " });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        recovery.Emails.Should().Equal("alumno@uttt.edu.mx");
    }

    [Theory]
    [InlineData("{\"email\":\"not-an-email\"}")]
    [InlineData("{\"email\":\"\"}")]
    [InlineData("{}")]
    [InlineData("{\"email\":\"a@uttt.edu.mx\",\"role\":\"Admin\"}")]
    [InlineData("{\"email\":")]
    public async Task InvalidForgotBodyReturnsSanitized400(string json)
    {
        var recovery = new RecoveryDouble();
        using var client = Factory(recovery, new GateDouble(true)).CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Forgot, content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("correlationId");
        recovery.Emails.Should().BeEmpty();
    }

    [Fact]
    public async Task ForgotPasswordRateLimitDenialReturns429WithoutProviderCall()
    {
        var recovery = new RecoveryDouble();
        using var client = Factory(recovery, new GateDouble(false)).CreateClient();

        using var response = await client.PostAsJsonAsync(Forgot, new { email = "a@uttt.edu.mx" });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.Content.ReadAsStringAsync()).Should().Contain("RATE_LIMITED");
        recovery.Emails.Should().BeEmpty();
    }

    [Fact]
    public async Task ForgotPasswordProviderOutageReturnsSanitized503()
    {
        using var client = Factory(new RecoveryDouble { Throws = true }, new GateDouble(true)).CreateClient();

        using var response = await client.PostAsJsonAsync(Forgot, new { email = "a@uttt.edu.mx" });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("AUTH_UNAVAILABLE").And.Contain("correlationId")
            .And.NotContain("a@uttt.edu.mx");
    }

    [Fact]
    public async Task ResetPasswordUpdatedReturns200WithoutSession()
    {
        using var client = Factory(new RecoveryDouble { Reset = PasswordResetOutcome.Updated }, new GateDouble(true))
            .CreateClient();

        using var response = await client.PostAsJsonAsync(Reset,
            new { accessToken = "recovery-token-marker", newPassword = "NewSecret-1" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("Inicia sesión de nuevo.").And.NotContain("accessToken").And.NotContain("refreshToken")
            .And.NotContain("recovery-token-marker").And.NotContain("NewSecret-1");
    }

    [Theory]
    [InlineData(PasswordResetOutcome.InvalidToken, HttpStatusCode.Unauthorized, "INVALID_RESET_TOKEN")]
    [InlineData(PasswordResetOutcome.WeakPassword, HttpStatusCode.BadRequest, "WEAK_PASSWORD")]
    [InlineData(PasswordResetOutcome.Rejected, HttpStatusCode.BadRequest, "VALIDATION_ERROR")]
    [InlineData(PasswordResetOutcome.Unavailable, HttpStatusCode.ServiceUnavailable, "AUTH_UNAVAILABLE")]
    public async Task ResetPasswordMapsOutcomesToContract(PasswordResetOutcome outcome, HttpStatusCode status, string code)
    {
        using var client = Factory(new RecoveryDouble { Reset = outcome }, new GateDouble(true)).CreateClient();

        using var response = await client.PostAsJsonAsync(Reset,
            new { accessToken = "expired-token", newPassword = "weak" });

        response.StatusCode.Should().Be(status);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain(code).And.Contain("correlationId").And.NotContain("expired-token").And.NotContain("weak");
    }

    [Theory]
    [InlineData("{\"newPassword\":\"NewSecret-1\"}")]
    [InlineData("{\"accessToken\":\"t\"}")]
    [InlineData("{\"accessToken\":\"t\",\"newPassword\":\"   \"}")]
    [InlineData("{\"accessToken\":\"t\",\"newPassword\":\"NewSecret-1\",\"userId\":\"u\"}")]
    public async Task InvalidResetBodyNeverCallsProvider(string json)
    {
        var recovery = new RecoveryDouble { Reset = PasswordResetOutcome.Updated };
        using var client = Factory(recovery, new GateDouble(true)).CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var response = await client.PostAsync(Reset, content);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        recovery.ResetCalls.Should().Be(0);
    }

    [Fact]
    public async Task ResetRateLimitDenialReturns429WithoutProviderCall()
    {
        var recovery = new RecoveryDouble { Reset = PasswordResetOutcome.Updated };
        using var client = Factory(recovery, new GateDouble(false)).CreateClient();

        using var response = await client.PostAsJsonAsync(Reset,
            new { accessToken = "recovery-token", newPassword = "NewSecret-1" });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.Content.ReadAsStringAsync()).Should().Contain("RATE_LIMITED");
        recovery.ResetCalls.Should().Be(0);
    }

    [Fact]
    public async Task OversizedResetBodyIsRejectedBeforeProvider()
    {
        var recovery = new RecoveryDouble { Reset = PasswordResetOutcome.Updated };
        using var client = Factory(recovery, new GateDouble(true)).CreateClient();

        using var response = await client.PostAsJsonAsync(Reset,
            new { accessToken = new string('a', 9 * 1024), newPassword = "NewSecret-1" });

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await response.Content.ReadAsStringAsync()).Should().Contain("REQUEST_TOO_LARGE");
        recovery.ResetCalls.Should().Be(0);
    }

    private static WebApplicationFactory<Program> Factory(RecoveryDouble recovery, GateDouble gate) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISupabasePasswordRecovery>();
            services.RemoveAll<IPasswordRecoveryRateLimitGate>();
            services.RemoveAll<ISupabaseSessionRevoker>();
            services.AddSingleton<ISupabasePasswordRecovery>(recovery);
            services.AddSingleton<IPasswordRecoveryRateLimitGate>(gate);
            services.AddSingleton<ISupabaseSessionRevoker>(new NoopRevoker());
        }));

    internal sealed class GateDouble(bool allowed) : IPasswordRecoveryRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string? email, CancellationToken cancellationToken) => Task.FromResult(allowed);
    }

    internal sealed class RecoveryDouble : ISupabasePasswordRecovery
    {
        public bool Throws { get; init; }
        public PasswordResetOutcome? Reset { get; init; }
        public List<string> Emails { get; } = [];
        public int ResetCalls { get; private set; }

        public Task RequestRecoveryAsync(string email, CancellationToken cancellationToken)
        {
            if (Throws) throw new ExternalDependencyUnavailableException();
            Emails.Add(email);
            return Task.CompletedTask;
        }

        public Task<SupabasePasswordUpdateResult> UpdatePasswordAsync(string accessToken, string newPassword,
            CancellationToken cancellationToken)
        {
            ResetCalls++;
            var outcome = Reset ?? PasswordResetOutcome.Unavailable;
            return Task.FromResult(outcome switch
            {
                PasswordResetOutcome.Updated => SupabasePasswordUpdateResult.Updated,
                PasswordResetOutcome.InvalidToken => SupabasePasswordUpdateResult.InvalidToken,
                PasswordResetOutcome.WeakPassword => SupabasePasswordUpdateResult.WeakPassword,
                PasswordResetOutcome.Rejected => SupabasePasswordUpdateResult.Rejected,
                _ => throw new ExternalDependencyUnavailableException()
            });
        }
    }

    private sealed class NoopRevoker : ISupabaseSessionRevoker
    {
        public Task RevokeGloballyAsync(string accessToken, CancellationToken cancellationToken) => Task.CompletedTask;
    }
}
