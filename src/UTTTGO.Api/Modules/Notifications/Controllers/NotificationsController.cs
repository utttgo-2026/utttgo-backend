using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Notifications.Application;
using UTTTGO.Api.Modules.Notifications.Contracts;
using UTTTGO.Api.Shared.Contracts;
namespace UTTTGO.Api.Modules.Notifications.Controllers;

[ApiController, Route("api/v1/notifications")]
public sealed class NotificationsController(IDeviceTokenService service,
    IValidator<RegisterDeviceTokenRequest> validator,
    IListNotificationsService listNotifications,
    IValidator<NotificationsQuery> queryValidator,
    IMarkNotificationReadService markNotificationRead,
    IValidator<MarkNotificationReadRequest> markValidator,
    IUnreadNotificationCountService unreadCount,
    IMarkAllNotificationsReadService markAllRead) : ControllerBase
{
    [HttpGet("unread-count")]
    [ProducesResponseType(typeof(NotificationUnreadCountResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> UnreadCount(CancellationToken ct)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));

        var result = await unreadCount.GetAsync(bearer, ct);
        return result.Outcome switch
        {
            NotificationInboxOutcome.Success => Ok(result.Response),
            NotificationInboxOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            NotificationInboxOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            NotificationInboxOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpPost("read-all")]
    [ProducesResponseType(typeof(MarkAllNotificationsReadResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> MarkAllRead(CancellationToken ct)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));

        var result = await markAllRead.MarkAllAsync(bearer, ct);
        return result.Outcome switch
        {
            NotificationInboxOutcome.Success => Ok(result.Response),
            NotificationInboxOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            NotificationInboxOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            NotificationInboxOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpGet]
    [ProducesResponseType(typeof(NotificationListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        [FromQuery] bool? unread = null, CancellationToken ct = default)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var query = new NotificationsQuery(page, pageSize, unread);
        if (!(await queryValidator.ValidateAsync(query, ct)).IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var result = await listNotifications.ListAsync(bearer, query, ct);
        return result.Outcome switch
        {
            NotificationListOutcome.Success => Ok(result.Response),
            NotificationListOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            NotificationListOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            NotificationListOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpPatch("{notificationId}/read")]
    [ProducesResponseType(typeof(NotificationResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> MarkRead(string notificationId, CancellationToken ct)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var request = new MarkNotificationReadRequest(notificationId);
        if (!(await markValidator.ValidateAsync(request, ct)).IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var result = await markNotificationRead.MarkAsync(bearer, request, ct);
        return result.Outcome switch
        {
            MarkNotificationReadOutcome.Success => Ok(result.Response),
            MarkNotificationReadOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            MarkNotificationReadOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            MarkNotificationReadOutcome.NotFound => NotFound(ApiError.Create(HttpContext, 404, "NOTIFICATION_NOT_FOUND", "Notificación no disponible.")),
            MarkNotificationReadOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpPost("device-tokens")]
    [ProducesResponseType(typeof(DeviceTokenResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(DeviceTokenResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Register(RegisterDeviceTokenRequest request, CancellationToken ct)
    {
        var bearer = BearerTokenReader.Read(Request); if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        if (!(await validator.ValidateAsync(request, ct)).IsValid) return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));
        var r = await service.RegisterAsync(bearer, request, ct);
        return r.Outcome switch { DeviceTokenOutcome.Created => StatusCode(201, r.Response), DeviceTokenOutcome.Updated => Ok(r.Response), DeviceTokenOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")), DeviceTokenOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")), DeviceTokenOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")), _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible.")) };
    }
    [HttpDelete("device-tokens/{deviceTokenId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Remove(string deviceTokenId, CancellationToken ct)
    {
        var bearer = BearerTokenReader.Read(Request); if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var r = await service.RemoveAsync(bearer, deviceTokenId, ct);
        return r switch { DeviceTokenOutcome.Removed => NoContent(), DeviceTokenOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")), DeviceTokenOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")), DeviceTokenOutcome.NotFound => NotFound(ApiError.Create(HttpContext, 404, "DEVICE_TOKEN_NOT_FOUND", "Dispositivo no disponible.")), _ => StatusCode(503, ApiError.Create(HttpContext, 503, "NOTIFICATION_UNAVAILABLE", "Servicio temporalmente no disponible.")) };
    }
}
