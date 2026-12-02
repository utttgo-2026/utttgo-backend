using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Favorites.Application;
using UTTTGO.Api.Modules.Favorites.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Favorites.Controllers;

[ApiController, Route("api/v1/favorites")]
public sealed class FavoritesController(IListFavoritesService list,
    IAddFavoriteService add, IRemoveFavoriteService remove,
    IValidator<FavoritesQuery> queryValidator,
    IValidator<string> productIdValidator) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(FavoriteListResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> List([FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        var query = new FavoritesQuery(page, pageSize);
        if (!(await queryValidator.ValidateAsync(query, cancellationToken)).IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var result = await list.ListAsync(bearer, query, cancellationToken);
        return result.Outcome switch
        {
            FavoriteListOutcome.Success => Ok(result.Response),
            FavoriteListOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            FavoriteListOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            FavoriteListOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "FAVORITES_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpPut("{productId}")]
    [ProducesResponseType(typeof(FavoriteResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Add(string productId, CancellationToken cancellationToken)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        if (!(await productIdValidator.ValidateAsync(productId, cancellationToken)).IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var result = await add.AddAsync(bearer, productId, cancellationToken);
        return result.Outcome switch
        {
            FavoriteWriteOutcome.Success => Ok(result.Response),
            FavoriteWriteOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            FavoriteWriteOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            FavoriteWriteOutcome.ProductNotFound => NotFound(ApiError.Create(HttpContext, 404, "PRODUCT_NOT_FOUND", "Producto no disponible.")),
            FavoriteWriteOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "FAVORITES_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }

    [HttpDelete("{productId}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status429TooManyRequests)]
    [ProducesResponseType(typeof(ApiError), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> Remove(string productId, CancellationToken cancellationToken)
    {
        var bearer = BearerTokenReader.Read(Request);
        if (bearer is null) return Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada."));
        if (!(await productIdValidator.ValidateAsync(productId, cancellationToken)).IsValid)
            return BadRequest(ApiError.Create(HttpContext, 400, "VALIDATION_ERROR", "Solicitud inválida."));

        var outcome = await remove.RemoveAsync(bearer, productId, cancellationToken);
        return outcome switch
        {
            FavoriteWriteOutcome.Success => NoContent(),
            FavoriteWriteOutcome.Unauthorized => Unauthorized(ApiError.Create(HttpContext, 401, "UNAUTHORIZED", "Sesión no autorizada.")),
            FavoriteWriteOutcome.NotActive => StatusCode(403, ApiError.Create(HttpContext, 403, "ACCOUNT_NOT_ACTIVE", "Cuenta no activa.")),
            FavoriteWriteOutcome.RateLimited => StatusCode(429, ApiError.Create(HttpContext, 429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
            _ => StatusCode(503, ApiError.Create(HttpContext, 503, "FAVORITES_UNAVAILABLE", "Servicio temporalmente no disponible."))
        };
    }
}
