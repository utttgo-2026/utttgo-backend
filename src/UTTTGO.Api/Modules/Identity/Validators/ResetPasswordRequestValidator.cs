using FluentValidation;
using UTTTGO.Api.Modules.Identity.Contracts;

namespace UTTTGO.Api.Modules.Identity.Validators;

// Mirrors the registration password rule (non-empty). Complexity is enforced by Supabase Auth (weak_password -> 400).
public sealed class ResetPasswordRequestValidator : AbstractValidator<ResetPasswordRequest>
{
    public ResetPasswordRequestValidator()
    {
        RuleFor(request => request.AccessToken).NotEmpty().MaximumLength(4096);
        RuleFor(request => request.NewPassword).NotEmpty()
            .Must(password => !string.IsNullOrWhiteSpace(password)).WithMessage("Contraseña requerida.");
        RuleFor(request => request.UnknownFields).Must(fields => fields is null || fields.Count == 0)
            .WithMessage("Campos no permitidos.");
    }
}
