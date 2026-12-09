using UTTTGO.Api.Shared.Moderation;

namespace UtttGo.UnitTests;

// Approves every text; used where moderation is not the behavior under test.
internal sealed class ApprovingTextModeration : ITextModerationService
{
    public Task<TextModerationResult> ModerateAsync(IReadOnlyList<ModerationInput> inputs, GuardrailSource source,
        CancellationToken cancellationToken) => Task.FromResult(TextModerationResult.Approved);
}

// Stands in for the managed guardrail: intervenes when a text contains a blocked term.
// The real TextModerationService runs on top of it, so normalization and field mapping are exercised.
internal sealed class GuardrailClientDouble : IGuardrailClient
{
    public HashSet<string> BlockedTerms { get; init; } = [];
    public bool Unavailable { get; set; }
    public List<(string Text, GuardrailSource Source)> Calls { get; } = [];

    public Task<bool> IsBlockedAsync(string text, GuardrailSource source, CancellationToken cancellationToken)
    {
        Calls.Add((text, source));
        if (Unavailable) throw new TimeoutException("guardrail unavailable");
        var blocked = BlockedTerms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));
        return Task.FromResult(blocked);
    }
}
