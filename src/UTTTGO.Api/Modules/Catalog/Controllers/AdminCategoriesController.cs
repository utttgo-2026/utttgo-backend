using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Shared.Contracts;

namespace UTTTGO.Api.Modules.Catalog.Controllers;

[ApiController, Route("api/v1/admin/categories")]
public sealed class AdminCategoriesController(IAdminCategoryService service,
    IValidator<CreateCategoryRequest> createValidator, IValidator<UpdateCategoryRequest> updateValidator) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateCategoryRequest? request, CancellationToken ct)
    {
        if (request is null || !(await createValidator.ValidateAsync(request, ct)).IsValid) return BadRequest(Error(400, "VALIDATION_ERROR", "Solicitud inválida."));
        return Map(await service.CreateAsync(Token(), request, ct), created: true);
    }

    [HttpPatch("{categoryId}")]
    public async Task<IActionResult> Update(string categoryId, [FromBody] System.Text.Json.JsonElement body, CancellationToken ct)
    {
        if (!UpdateCategoryRequest.TryParse(body, out var request) || !(await updateValidator.ValidateAsync(request!, ct)).IsValid) return BadRequest(Error(400, "VALIDATION_ERROR", "Solicitud inválida."));
        return Map(await service.UpdateAsync(Token(), categoryId, request!, ct));
    }

    [HttpDelete("{categoryId}")]
    public async Task<IActionResult> Delete(string categoryId, CancellationToken ct)
    { var result = await service.DeleteAsync(Token(), categoryId, ct); return Map(result); }

    private string Token() => BearerTokenReader.Read(Request) ?? string.Empty;
    private ApiError Error(int status, string code, string message) => ApiError.Create(HttpContext, status, code, message);
    private IActionResult Map(AdminCategoryResult result, bool created = false) => result.Outcome switch
    {
        AdminCategoryOutcome.Success when result.Response is not null && created => StatusCode(201, result.Response),
        AdminCategoryOutcome.Success when result.Response is not null => Ok(result.Response),
        AdminCategoryOutcome.Success => NoContent(),
        AdminCategoryOutcome.Unauthorized => Unauthorized(Error(401, "UNAUTHORIZED", "Sesión no autorizada.")),
        AdminCategoryOutcome.Forbidden => StatusCode(403, Error(403, "FORBIDDEN", "Acceso denegado.")),
        AdminCategoryOutcome.NotFound => NotFound(Error(404, "CATEGORY_NOT_FOUND", "Categoría no encontrada.")),
        AdminCategoryOutcome.Duplicate => Conflict(Error(409, "CATEGORY_NAME_EXISTS", "El nombre de categoría ya existe.")),
        AdminCategoryOutcome.HasProducts => Conflict(Error(409, "CATEGORY_HAS_PRODUCTS", "La categoría tiene productos asociados.")),
        AdminCategoryOutcome.RateLimited => StatusCode(429, Error(429, "RATE_LIMITED", "Intenta de nuevo más tarde.")),
        _ => StatusCode(503, Error(503, "CATALOG_UNAVAILABLE", "Servicio temporalmente no disponible."))
    };
}
