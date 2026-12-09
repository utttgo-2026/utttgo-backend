using UTTTGO.Api.Shared.Moderation;

namespace UtttGo.IntegrationTests;

// Replaces the managed guardrail in tests: never calls AWS. Intervenes when a text contains a blocked term.
public sealed class GuardrailStub : IGuardrailClient
{
    public HashSet<string> BlockedTerms { get; } = [];
    public bool Unavailable { get; set; }

    public Task<bool> IsBlockedAsync(string text, GuardrailSource source, CancellationToken cancellationToken)
    {
        if (Unavailable) throw new TimeoutException("guardrail unavailable");
        return Task.FromResult(BlockedTerms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }
}
