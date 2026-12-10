using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Identity.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Identity.Controllers;

[ApiController]
[Route("api/v1/auth")]
public sealed class PasswordRecoveryController(
    IPasswordRecoveryService recovery,
    IValidator<ForgotPasswordRequest> forgotValidator,
    IValidator<ResetPasswordRequest> resetValidator) : ControllerBase
{
    internal const string GenericRecoveryMessage =
        "Si el correo está registrado, recibirás instrucciones para restablecer tu contraseña.";
    internal const string ResetDoneMessage = "Contraseña actualizada. Inicia sesión de nuevo.";

    [HttpPost("forgot-password")]
    [TypeFilter(typeof(RegistrationRequestSizeFilter))] // Reuses the existing 8 KB body guard (413 REQUEST_TOO_LARGE).
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status413RequestEntityTooLarge)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await forgotValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var outcome = await recovery.RequestAsync(request.Email!, cancellationToken);
        return outcome switch
        {
            // Same body whether or not the address is registered (anti-enumeration).
            PasswordRecoveryRequestOutcome.Accepted => Ok(new { message = GenericRecoveryMessage }),
            PasswordRecoveryRequestOutcome.RateLimited => StatusCode(429,
                ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503,
                ApiError.Create(HttpContext, 503, "AUTH_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpPost("reset-password")]
    [TypeFilter(typeof(RegistrationRequestSizeFilter))]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status413RequestEntityTooLarge)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request,
        CancellationToken cancellationToken)
    {
        var validation = await resetValidator.ValidateAsync(request, cancellationToken);
        if (!validation.IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var outcome = await recovery.ResetAsync(request.AccessToken!, request.NewPassword!, cancellationToken);
        return outcome switch
        {
            PasswordResetOutcome.Updated => Ok(new { message = ResetDoneMessage }),
            PasswordResetOutcome.InvalidToken => Unauthorized(ApiError.Create(HttpContext, 401,
                "INVALID_RESET_TOKEN", "El enlace de recuperación no es válido o ya expiró.")),
            PasswordResetOutcome.WeakPassword => BadRequest(ApiError.Create(HttpContext, 400,
                "WEAK_PASSWORD", "La contraseña no cumple los requisitos de seguridad.")),
            PasswordResetOutcome.Rejected => BadRequest(ApiError.Create(HttpContext, 400,
                "VALIDATION_ERROR", "Solicitud inválida.")),
            PasswordResetOutcome.RateLimited => StatusCode(429,
                ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503,
                ApiError.Create(HttpContext, 503, "AUTH_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }
}
