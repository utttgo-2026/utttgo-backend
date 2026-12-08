using FluentValidation;
using UTTTGO.Api.Modules.Catalog.Contracts;

namespace UTTTGO.Api.Modules.Catalog.Validators;

public sealed class GenerateProductDescriptionRequestValidator : AbstractValidator<GenerateProductDescriptionRequest>
{
    private static readonly HashSet<string> AllowedTones =
        new(StringComparer.OrdinalIgnoreCase) { "neutral", "friendly", "concise" };

    public GenerateProductDescriptionRequestValidator()
    {
        RuleFor(request => request.Name).Must(value => value is not null &&
            value.Trim().Length is >= 1 and <= 120);
        RuleFor(request => request.Ingredients).Must(value => value is null ||
            value.Count <= 20 && value.All(item => item is not null &&
                item.Trim().Length is >= 1 and <= 60));
        RuleFor(request => request.CategoryId).Must(value => value is null ||
            value.Length == 24 && value.All(Uri.IsHexDigit));
        RuleFor(request => request.Tone).Must(value => string.IsNullOrWhiteSpace(value) ||
            AllowedTones.Contains(value.Trim()));
        RuleFor(request => request.UnknownFields).Must(fields => fields is null || fields.Count == 0)
            .WithMessage("Campos no permitidos.");
    }
}
