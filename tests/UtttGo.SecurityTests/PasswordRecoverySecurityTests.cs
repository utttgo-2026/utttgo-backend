using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class PasswordRecoverySecurityTests
{
    private const string Forgot = "/api/v1/auth/forgot-password";
    private const string Reset = "/api/v1/auth/reset-password";
    private const string Password = "private-password-sentinel-1";
    private const string Token = "private-recovery-token-sentinel";

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ForgotResponseIsIdenticalForExistingAndMissingAccounts(bool existing)
    {
        // The provider double behaves identically either way; the service must not branch on account existence.
        using var factory = Factory(new ProviderDouble(), allowed: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Forgot, new { email = existing ? "known@uttt.edu.mx" : "none@uttt.edu.mx" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Be("{\"message\":\"Si el correo está registrado, recibirás instrucciones para restablecer tu contraseña.\"}");
        body.Should().NotContain("known@").And.NotContain("none@").And.NotContain("sub").And.NotContain("user");
    }

    [Fact]
    public async Task ForgotRateLimitBlocksBeforeProviderAndLeaksNoAddress()
    {
        var provider = new ProviderDouble();
        using var factory = Factory(provider, allowed: false);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Forgot, new { email = "victim@uttt.edu.mx" });

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        provider.Requests.Should().Be(0);
        (await response.Content.ReadAsStringAsync()).Should().NotContain("victim@");
    }

    [Fact]
    public async Task ResetErrorsNeverEchoTokenOrPassword()
    {
        using var factory = Factory(new ProviderDouble { Update = SupabasePasswordUpdateResult.InvalidToken }, allowed: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Reset, new { accessToken = Token, newPassword = Password });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(Token).And.NotContain(Password).And.Contain("correlationId");
    }

    [Fact]
    public async Task ResetWithoutRecognizedFieldsIsRejectedAsValidationError()
    {
        var provider = new ProviderDouble();
        using var factory = Factory(provider, allowed: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Reset, new { accessToken = Token, newPassword = Password, isAdmin = true });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        provider.Updates.Should().Be(0);
    }

    [Fact]
    public async Task ResetProviderFaultIsSanitizedAndFailsClosed()
    {
        using var factory = Factory(new ProviderDouble { Update = SupabasePasswordUpdateResult.Updated, Throws = true }, allowed: true);
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync(Reset, new { accessToken = Token, newPassword = Password });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(Token).And.NotContain(Password).And.NotContain("Exception");
    }

    private static WebApplicationFactory<Program> Factory(ProviderDouble provider, bool allowed) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISupabasePasswordRecovery>();
            services.RemoveAll<IPasswordRecoveryRateLimitGate>();
            services.RemoveAll<ISupabaseSessionRevoker>();
            services.AddSingleton<ISupabasePasswordRecovery>(provider);
            services.AddSingleton<IPasswordRecoveryRateLimitGate>(new Gate(allowed));
            services.AddSingleton<ISupabaseSessionRevoker>(new Revoker());
        }));

    private sealed class Gate(bool allowed) : IPasswordRecoveryRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string? email, CancellationToken cancellationToken) => Task.FromResult(allowed);
    }

    private sealed class Revoker : ISupabaseSessionRevoker
    {
        public Task RevokeGloballyAsync(string accessToken, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    private sealed class ProviderDouble : ISupabasePasswordRecovery
    {
        public int Requests { get; private set; }
        public int Updates { get; private set; }
        public bool Throws { get; init; }
        public SupabasePasswordUpdateResult Update { get; init; } = SupabasePasswordUpdateResult.InvalidToken;

        public Task RequestRecoveryAsync(string email, CancellationToken cancellationToken)
        {
            Requests++;
            return Task.CompletedTask;
        }

        public Task<SupabasePasswordUpdateResult> UpdatePasswordAsync(string accessToken, string newPassword,
            CancellationToken cancellationToken)
        {
            Updates++;
            if (Throws) throw new ExternalDependencyUnavailableException();
            return Task.FromResult(Update);
        }
    }
}
