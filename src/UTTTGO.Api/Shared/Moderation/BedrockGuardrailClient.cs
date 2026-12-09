using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using Microsoft.Extensions.Options;

namespace UTTTGO.Api.Shared.Moderation;

public sealed class TextModerationOptions
{
    // Empty id means "not configured": every check then fails closed with 503.
    public string GuardrailId { get; set; } = string.Empty;
    public string GuardrailVersion { get; set; } = "DRAFT";
    public int TimeoutSeconds { get; set; } = 5;
}

// Calls Amazon Bedrock ApplyGuardrail. Credentials come from the instance profile; text is
// never logged. Any SDK error, timeout or missing configuration throws so the caller fails closed.
public sealed class BedrockGuardrailClient(IAmazonBedrockRuntime bedrock,
    IOptions<TextModerationOptions> options) : IGuardrailClient
{
    public async Task<bool> IsBlockedAsync(string text, GuardrailSource source,
        CancellationToken cancellationToken)
    {
        var configuration = options.Value;
        if (configuration.TimeoutSeconds is < 1 or > 30)
            throw new InvalidOperationException("Guardrail timeout must be between 1 and 30 seconds.");
        if (string.IsNullOrWhiteSpace(configuration.GuardrailId) ||
            string.IsNullOrWhiteSpace(configuration.GuardrailVersion))
            throw new InvalidOperationException("Guardrail is not configured.");

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(configuration.TimeoutSeconds));

        var response = await bedrock.ApplyGuardrailAsync(new ApplyGuardrailRequest
        {
            GuardrailIdentifier = configuration.GuardrailId,
            GuardrailVersion = configuration.GuardrailVersion,
            Source = source == GuardrailSource.Input
                ? GuardrailContentSource.INPUT
                : GuardrailContentSource.OUTPUT,
            Content =
            [
                new GuardrailContentBlock { Text = new GuardrailTextBlock { Text = text } }
            ]
        }, timeout.Token);

        return response.Action == GuardrailAction.GUARDRAIL_INTERVENED;
    }
}
