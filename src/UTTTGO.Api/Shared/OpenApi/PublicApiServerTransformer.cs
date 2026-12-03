using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace UTTTGO.Api.Shared.OpenApi;

// The public contract of the API is always served over HTTPS on the fixed public
// hostname of the instance: the mobile client must never build URLs from the
// scheme it used to reach the API. The value comes from OpenApi:PublicBaseUrl
// (appsettings.json or the OpenApi__PublicBaseUrl environment variable).
public sealed class PublicApiServerTransformer(IConfiguration configuration) : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        var baseUrl = configuration["OpenApi:PublicBaseUrl"];
        if (!string.IsNullOrWhiteSpace(baseUrl))
            document.Servers = [new OpenApiServer { Url = baseUrl.Trim().TrimEnd('/') }];

        if (document.Paths.TryGetValue("/api/v1/products/{productId}", out var productPath) &&
            productPath is OpenApiPathItem openApiProductPath &&
            openApiProductPath.Operations is { } operations &&
            operations.TryGetValue(HttpMethod.Patch, out var patch) &&
            patch.RequestBody is OpenApiRequestBody requestBody)
        {
            var schema = new OpenApiSchema
            {
                Type = JsonSchemaType.Object,
                AdditionalPropertiesAllowed = false,
                Properties = new Dictionary<string, IOpenApiSchema>
                {
                    ["name"] = new OpenApiSchema { Type = JsonSchemaType.String },
                    ["description"] = new OpenApiSchema { Type = JsonSchemaType.String },
                    ["ingredients"] = new OpenApiSchema
                    {
                        Type = JsonSchemaType.Array,
                        Items = new OpenApiSchema { Type = JsonSchemaType.String }
                    },
                    ["price"] = new OpenApiSchema { Type = JsonSchemaType.Number },
                    ["stock"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                    ["mediaAssetId"] = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String | JsonSchemaType.Null,
                        Description = "Approved Media asset id; null explicitly removes the image."
                    }
                }
            };
            foreach (var content in requestBody.Content is { } contentMap ? contentMap.Values : [])
                if (content is not null)
                    content.Schema = schema;
        }

        MarkAccountDeletionHeadersRequired(document);
        ConstrainGeneratedHeaderValues(document);
        AddMissingFuzzErrorResponses(document);
        return Task.CompletedTask;
    }

    private static void ConstrainGeneratedHeaderValues(OpenApiDocument document)
    {
        foreach (var path in document.Paths.Values)
        {
            if (path is not OpenApiPathItem pathItem || pathItem.Operations is not { } operations)
                continue;

            foreach (var operation in operations.Values)
            {
                if (operation is null)
                    continue;

                foreach (var parameter in operation.Parameters ?? [])
                {
                    if (parameter is not OpenApiParameter header || header.In != ParameterLocation.Header)
                        continue;

                    var (minimum, maximum) = header.Name switch
                    {
                        "Idempotency-Key" => (1, 128),
                        "X-Account-Deletion-Id" => (1, 128),
                        "X-Account-Deletion-Proof" => (32, 512),
                        _ => (0, 0)
                    };
                    if (maximum == 0)
                        continue;

                    header.Schema = new OpenApiSchema
                    {
                        Type = JsonSchemaType.String,
                        MinLength = minimum,
                        MaxLength = maximum,
                        Pattern = "^[\\x21-\\x7E]+$"
                    };
                }
            }
        }
    }

    private static void AddMissingFuzzErrorResponses(OpenApiDocument document)
    {
        var missingResponses = new Dictionary<(string Path, HttpMethod Method), string[]>
        {
            [("/api/v1/orders/{orderId}", HttpMethod.Get)] = ["405"],
            [("/api/v1/orders/{orderId}/status", HttpMethod.Patch)] = ["405"],
            [("/api/v1/notifications/{notificationId}/read", HttpMethod.Patch)] = ["400"],
            [("/api/v1/notifications/device-tokens/{deviceTokenId}", HttpMethod.Delete)] = ["400"],
            [("/api/v1/users/me", HttpMethod.Get)] = ["401"],
            [("/api/v1/users/me", HttpMethod.Patch)] = ["401"],
            [("/api/v1/auth/register", HttpMethod.Post)] = ["400"],
            [("/api/v1/auth/login", HttpMethod.Post)] = ["400"],
            [("/api/v1/auth/me", HttpMethod.Get)] = ["401"],
            [("/api/v1/favorites/{productId}", HttpMethod.Put)] = ["400"],
            [("/api/v1/admin/categories", HttpMethod.Post)] = ["400", "401"],
            [("/api/v1/admin/categories/{categoryId}", HttpMethod.Patch)] = ["400"],
            [("/api/v1/admin/categories/{categoryId}", HttpMethod.Delete)] = ["400", "401"]
        };

        foreach (var ((path, method), statuses) in missingResponses)
        {
            if (!document.Paths.TryGetValue(path, out var pathItem) ||
                pathItem is not OpenApiPathItem openApiPath ||
                openApiPath.Operations is not { } operations ||
                !operations.TryGetValue(method, out var operation) || operation is null)
                continue;

            operation.Responses ??= new OpenApiResponses();
            foreach (var status in statuses)
                if (!operation.Responses.ContainsKey(status))
                    operation.Responses[status] = ErrorResponse(status);
        }
    }

    private static OpenApiResponse ErrorResponse(string status) => new()
    {
        Description = status switch
        {
            "400" => "Solicitud inválida.",
            "401" => "Sesión no autorizada.",
            "405" => "Método no permitido.",
            _ => "Solicitud no procesable."
        },
        Content = new Dictionary<string, OpenApiMediaType>
        {
            ["application/json"] = new OpenApiMediaType
            {
                Schema = new OpenApiSchema
                {
                    Type = JsonSchemaType.Object,
                    Properties = new Dictionary<string, IOpenApiSchema>
                    {
                        ["correlationId"] = new OpenApiSchema { Type = JsonSchemaType.String },
                        ["status"] = new OpenApiSchema { Type = JsonSchemaType.Integer },
                        ["code"] = new OpenApiSchema { Type = JsonSchemaType.String },
                        ["message"] = new OpenApiSchema { Type = JsonSchemaType.String }
                    }
                }
            }
        }
    };

    private static void MarkAccountDeletionHeadersRequired(OpenApiDocument document)
    {
        if (!document.Paths.TryGetValue("/api/v1/users/me", out var deletePath) ||
            !document.Paths.TryGetValue("/api/v1/users/me/deletion/{operationId}", out var statusPath))
            return;

        if (deletePath.Operations is not { } deleteOperations || statusPath.Operations is not { } statusOperations)
            return;

        foreach (var operation in deleteOperations.Values.Concat(statusOperations.Values))
        {
            if (operation is null) continue;
            foreach (var parameter in operation.Parameters ?? [])
            {
                if (parameter is not OpenApiParameter openApiParameter ||
                    openApiParameter.In != ParameterLocation.Header ||
                    openApiParameter.Name is not ("X-Account-Deletion-Id" or "X-Account-Deletion-Proof"))
                    continue;

                openApiParameter.Required = true;
            }
        }
    }
}
