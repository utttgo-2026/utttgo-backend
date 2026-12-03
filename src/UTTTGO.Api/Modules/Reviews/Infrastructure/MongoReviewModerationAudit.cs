using MongoDB.Bson;
using MongoDB.Bson.Serialization.Attributes;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Reviews.Infrastructure;

public sealed class MongoReviewModerationAudit(MongoStore store) : IReviewModerationAudit
{
    public Task RecordAsync(ReviewModerationAudit audit, CancellationToken cancellationToken) =>
        store.Database.GetCollection<ReviewModerationAuditDocument>("reviewModerationAuditLogs")
            .InsertOneAsync(new()
            {
                Id = ObjectId.GenerateNewId(),
                ReviewId = audit.ReviewId,
                ActorId = audit.ActorId,
                Status = audit.Status,
                OccurredAtUtc = audit.OccurredAtUtc,
                CorrelationId = audit.CorrelationId
            }, cancellationToken: cancellationToken);
}

[BsonIgnoreExtraElements]
internal sealed class ReviewModerationAuditDocument
{
    [BsonId] public ObjectId Id { get; set; }
    [BsonElement("reviewId")] public string ReviewId { get; set; } = string.Empty;
    [BsonElement("actorId")] public string ActorId { get; set; } = string.Empty;
    [BsonElement("status")] public string Status { get; set; } = string.Empty;
    [BsonElement("occurredAtUtc"), BsonDateTimeOptions(Kind = DateTimeKind.Utc)]
    public DateTime OccurredAtUtc { get; set; }
    [BsonElement("correlationId")] public string CorrelationId { get; set; } = string.Empty;
}
