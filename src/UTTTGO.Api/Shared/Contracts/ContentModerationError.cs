using Microsoft.AspNetCore.Http;
using UTTTGO.Api.Shared.Moderation;

namespace UTTTGO.Api.Shared.Contracts;

// 422 body for rejected text: same envelope as ApiError plus the exact fields to highlight.
// Every 422 on moderated endpoints carries rejectedFields; it is empty when the 422 is not a text rejection.
public sealed record ContentModerationError(string CorrelationId, int Status, string Code, string Message,
    IReadOnlyList<RejectedTextField> RejectedFields)
{
    public const string RejectedCode = "CONTENT_MODERATION_REJECTED";
    public const string UnavailableCode = "TEXT_MODERATION_UNAVAILABLE";

    public static ContentModerationError Rejected(HttpContext context, IReadOnlyList<RejectedTextField> fields)
    {
        var envelope = ApiError.Create(context, 422, RejectedCode,
            "El contenido no cumple las normas de la comunidad. Revisa los campos marcados.");
        return new(envelope.CorrelationId, envelope.Status, envelope.Code, envelope.Message, fields);
    }

    public static ContentModerationError Without(HttpContext context, int status, string code, string message)
    {
        var envelope = ApiError.Create(context, status, code, message);
        return new(envelope.CorrelationId, envelope.Status, envelope.Code, envelope.Message, []);
    }
}
