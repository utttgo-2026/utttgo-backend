using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Modules.Reviews.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Reviews.Controllers;

[ApiController]
public sealed class AdminReviewsController(IModerateReviewService service) : ControllerBase
{
    [HttpPatch("api/v1/admin/reviews/{reviewId}/moderation")]
    [ProducesResponseType(typeof(ReviewModerationResponse), 200)]
    [ProducesResponseType(typeof(ApiError), 400)]
    [ProducesResponseType(typeof(ApiError), 401)]
    [ProducesResponseType(typeof(ApiError), 403)]
    [ProducesResponseType(typeof(ApiError), 404)]
    [ProducesResponseType(typeof(ApiError), 409)]
    [ProducesResponseType(typeof(ApiError), 429)]
    [ProducesResponseType(typeof(ApiError), 503)]
    public async Task<IActionResult> Moderate(string reviewId, [FromBody] ReviewModerationRequest request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(reviewId) || request.Status is not ("APPROVED" or "REJECTED" or "HIDDEN") ||
            request.Version is null or < 0)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));
        var token = BearerTokenReader.Read(Request);
        if (token is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var result = await service.ModerateAsync(token, reviewId, request.Status, request.Version.Value,
            HttpContext.TraceIdentifier, cancellationToken);
        return result.Outcome switch
        {
            ModerateReviewOutcome.Updated => Ok(result.Response),
            ModerateReviewOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            ModerateReviewOutcome.Forbidden => StatusCode(403, ApiError.Create(HttpContext, 403, "FORBIDDEN", "Acceso denegado.")),
            ModerateReviewOutcome.NotFound => NotFound(ApiError.Create(HttpContext, 404, "REVIEW_NOT_FOUND", "Reseña no encontrada.")),
            ModerateReviewOutcome.Conflict => Conflict(ApiError.Create(HttpContext, 409, "VERSION_CONFLICT", "La reseña fue modificada.")),
            ModerateReviewOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "REVIEW_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }
}
