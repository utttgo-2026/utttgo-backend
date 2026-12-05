using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Admin.Application;
using UTTTGO.Api.Modules.Admin.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Admin.Controllers;

[ApiController]
public sealed class AdminWeeklyReportController(IWeeklyReportService service) : ControllerBase
{
    [HttpGet("api/v1/admin/reports/weekly")]
    [ProducesResponseType(typeof(WeeklyReportResponse), 200)]
    [ProducesResponseType(typeof(ApiError), 401)]
    [ProducesResponseType(typeof(ApiError), 403)]
    [ProducesResponseType(typeof(ApiError), 429)]
    [ProducesResponseType(typeof(ApiError), 503)]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var token = BearerTokenReader.Read(Request);
        if (token is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var result = await service.GetAsync(token, cancellationToken);
        return result.Outcome switch
        {
            WeeklyReportOutcome.Success => Ok(result.Response),
            WeeklyReportOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            WeeklyReportOutcome.Forbidden => StatusCode(403, ApiError.Create(HttpContext, 403, "FORBIDDEN", "Acceso denegado.")),
            WeeklyReportOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "REPORT_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }
}
