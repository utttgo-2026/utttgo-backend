using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace UTTTGO.Api.Shared.Moderation;

// Produces a second, normalized variant of user text so evasions such as "p3nd3j0",
// "p.e.n.d.e.j.o" or "pèndëjo" reach the guardrail in plain form. The original text is
// always checked too, and stored text is never altered: normalization only widens detection.
public static partial class TextModerationNormalizer
{
    private static readonly Dictionary<char, char> LeetSubstitutions = new()
    {
        ['0'] = 'o',
        ['1'] = 'i',
        ['!'] = 'i',
        ['3'] = 'e',
        ['4'] = 'a',
        ['@'] = 'a',
        ['5'] = 's',
        ['$'] = 's',
        ['7'] = 't',
        ['8'] = 'b'
    };

    public static IReadOnlyList<string> Variants(string text)
    {
        var original = text.Trim();
        var normalized = Normalize(original);
        return string.Equals(normalized, original, StringComparison.OrdinalIgnoreCase)
            ? [original]
            : [original, normalized];
    }

    public static string Normalize(string text)
    {
        var builder = new StringBuilder(text.Length);
        foreach (var character in text.Normalize(NormalizationForm.FormD))
        {
            // Strips accents and diaeresis, e.g. "pèndëjo" -> "pendejo".
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark) continue;
            var lower = char.ToLowerInvariant(character);
            builder.Append(LeetSubstitutions.TryGetValue(lower, out var letter) ? letter : lower);
        }

        // Separators placed between letters ("p.e.n.d", "p-e-n") are removed. Other symbols
        // become spaces so ordinary words such as "pollo,huevos" stay separated.
        var joined = SeparatorBetweenLetters().Replace(builder.ToString(), string.Empty);
        return CollapseSpaces().Replace(SymbolsToSpaces().Replace(joined, " "), " ").Trim();
    }

    [GeneratedRegex(@"(?<=\p{L})[._\-*|/\\]+(?=\p{L})")]
    private static partial Regex SeparatorBetweenLetters();

    [GeneratedRegex(@"[^\p{L}\p{N}\s]")]
    private static partial Regex SymbolsToSpaces();

    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex CollapseSpaces();
}
