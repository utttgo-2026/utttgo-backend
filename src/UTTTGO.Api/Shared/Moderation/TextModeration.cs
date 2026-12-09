namespace UTTTGO.Api.Shared.Moderation;

public enum GuardrailSource
{
    Input,
    Output
}

public enum TextModerationOutcome
{
    Approved,
    Rejected,
    Unavailable
}

// Field is the public JSON name the client sent (for example "storeName" or "ingredients[1]").
public sealed record ModerationInput(string Field, string Text);

public sealed record RejectedTextField(string Field, string Message);

public sealed record TextModerationResult(TextModerationOutcome Outcome,
    IReadOnlyList<RejectedTextField> RejectedFields)
{
    public static TextModerationResult Approved { get; } = new(TextModerationOutcome.Approved, []);
    public static TextModerationResult Unavailable { get; } = new(TextModerationOutcome.Unavailable, []);
}

// Port over the managed guardrail call. Implementations return true when the guardrail intervenes
// and throw on any failure, so the caller can fail closed.
public interface IGuardrailClient
{
    Task<bool> IsBlockedAsync(string text, GuardrailSource source, CancellationToken cancellationToken);
}

public interface ITextModerationService
{
    Task<TextModerationResult> ModerateAsync(IReadOnlyList<ModerationInput> inputs, GuardrailSource source,
        CancellationToken cancellationToken);
}

public sealed class TextModerationService(IGuardrailClient guardrail) : ITextModerationService
{
    public async Task<TextModerationResult> ModerateAsync(IReadOnlyList<ModerationInput> inputs,
        GuardrailSource source, CancellationToken cancellationToken)
    {
        var rejected = new List<RejectedTextField>();
        foreach (var input in inputs)
        {
            if (string.IsNullOrWhiteSpace(input.Text)) continue;
            foreach (var variant in TextModerationNormalizer.Variants(input.Text))
            {
                try
                {
                    if (await guardrail.IsBlockedAsync(variant, source, cancellationToken))
                    {
                        rejected.Add(new(input.Field, RejectionMessages.For(input.Field)));
                        break;
                    }
                }
                catch (Exception) when (!cancellationToken.IsCancellationRequested)
                {
                    // Fail closed: a text that cannot be checked is never published.
                    return TextModerationResult.Unavailable;
                }
            }
        }

        return rejected.Count == 0
            ? TextModerationResult.Approved
            : new(TextModerationOutcome.Rejected, rejected);
    }
}

public static class RejectionMessages
{
    public static string For(string field) => field switch
    {
        "name" => "El nombre contiene lenguaje no permitido. Cámbialo para continuar.",
        "description" => "La descripción contiene lenguaje no permitido. Cámbiala para continuar.",
        "storeName" => "El nombre del establecimiento contiene lenguaje no permitido.",
        "comment" => "El comentario contiene lenguaje no permitido. Cámbialo para continuar.",
        "generatedDescription" => "La descripción sugerida no se puede usar. Escribe la tuya manualmente.",
        _ when field.StartsWith("ingredients[", StringComparison.Ordinal) =>
            "Un ingrediente contiene lenguaje no permitido. Corrígelo para continuar.",
        _ => "Este campo contiene lenguaje no permitido."
    };
}
