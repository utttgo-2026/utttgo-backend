using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using UTTTGO.Api.Modules.Identity.Application;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class PasswordRecoveryOptions
{
    // Optional. Null or empty means Supabase uses the project's configured Site URL. Must be an absolute URI
    // allowlisted in the Supabase dashboard (for example an app deep link). Never a user-supplied value.
    public string? RedirectUrl { get; set; }
}

public sealed class SupabasePasswordRecoveryClient(HttpClient client, IOptions<SupabaseOptions> settings,
    IOptions<PasswordRecoveryOptions> recovery, ILogger<SupabasePasswordRecoveryClient> logger)
    : ISupabasePasswordRecovery
{
    private static readonly HashSet<string> SafeErrorCodes = new(StringComparer.Ordinal)
    {
        "bad_json", "bad_jwt", "invalid_jwt", "over_email_send_rate_limit", "over_request_rate_limit",
        "request_timeout", "service_unavailable", "session_expired", "session_not_found", "same_password",
        "unexpected_failure", "upstream_failure", "validation_failed", "weak_password"
    };

    public async Task RequestRecoveryAsync(string email, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint("recover", RedirectQuery()));
        request.Headers.TryAddWithoutValidation("apikey", settings.Value.AnonKey);
        request.Content = JsonContent.Create(new { email });
        using var response = await client.SendAsync(request, cancellationToken);

        if (response.IsSuccessStatusCode) return;
        if ((int)response.StatusCode >= 500) throw await UnavailableAsync(response, cancellationToken);

        // Any other status (for example an unknown address or a send limit) is answered with the same generic
        // response, so the status and error code never reveal account existence. Only the status is logged.
        logger.LogWarning("Supabase recovery request was not accepted; HTTP {StatusCode}.", (int)response.StatusCode);
    }

    public async Task<SupabasePasswordUpdateResult> UpdatePasswordAsync(string accessToken, string newPassword,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Put, Endpoint("user", null));
        request.Headers.TryAddWithoutValidation("apikey", settings.Value.AnonKey);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = JsonContent.Create(new { password = newPassword });
        using var response = await client.SendAsync(request, cancellationToken);

        if (response.IsSuccessStatusCode) return SupabasePasswordUpdateResult.Updated;
        if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            return SupabasePasswordUpdateResult.InvalidToken;
        if (response.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.UnprocessableEntity)
        {
            var code = await ReadErrorCodeAsync(response, cancellationToken);
            return code == "weak_password" ? SupabasePasswordUpdateResult.WeakPassword : SupabasePasswordUpdateResult.Rejected;
        }
        throw await UnavailableAsync(response, cancellationToken);
    }

    private string? RedirectQuery()
    {
        var value = recovery.Value.RedirectUrl;
        if (string.IsNullOrWhiteSpace(value)) return null;
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || !string.IsNullOrEmpty(uri.Fragment))
        {
            logger.LogWarning("SUPABASE_PASSWORD_RESET_REDIRECT_URL is not a valid absolute URI; it was not sent.");
            return null;
        }
        return "redirect_to=" + Uri.EscapeDataString(value.Trim());
    }

    private Uri Endpoint(string path, string? query)
    {
        var options = settings.Value;
        if (string.IsNullOrWhiteSpace(options.Url) || string.IsNullOrWhiteSpace(options.AnonKey))
        {
            logger.LogWarning("Supabase Auth URL or anon key is missing.");
            throw new ExternalDependencyUnavailableException();
        }
        if (!Uri.TryCreate(options.Url, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment))
            throw new ExternalDependencyUnavailableException();
        var target = url.ToString().TrimEnd('/') + "/auth/v1/" + path;
        return new Uri(query is null ? target : target + "?" + query);
    }

    private async Task<ExternalDependencyUnavailableException> UnavailableAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var code = await ReadErrorCodeAsync(response, cancellationToken);
        logger.LogWarning("Supabase Auth returned HTTP {StatusCode}; error code {ErrorCode}.",
            (int)response.StatusCode, SafeErrorCode(code));
        return new ExternalDependencyUnavailableException();
    }

    private static async Task<string?> ReadErrorCodeAsync(HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        try
        {
            using var error = await JsonDocument.ParseAsync(
                await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
            var root = error.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return null;
            foreach (var name in new[] { "error_code", "code" })
                if (root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                    return value.GetString();
            return null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? SafeErrorCode(string? code) =>
        code is not null && SafeErrorCodes.Contains(code) ? code : null;
}
