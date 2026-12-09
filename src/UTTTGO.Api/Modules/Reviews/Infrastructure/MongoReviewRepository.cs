using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Orders.Application;
using UTTTGO.Api.Modules.Reviews.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Reviews.Infrastructure;

public sealed class MongoReviewRepository(MongoStore store) : IReviewRepository, IWeeklyReviewMetricsReader,
    IOrderReviewStatusReader
{
    private IMongoCollection<ReviewDocument> Reviews => store.Database.GetCollection<ReviewDocument>("reviews");

    public async Task<ReviewRecord> CreateAsync(ReviewRecord review, CancellationToken cancellationToken)
    {
        var document = new ReviewDocument
        {
            Id = ObjectId.GenerateNewId(),
            OrderId = review.OrderId,
            BuyerUserId = review.BuyerUserId,
            SellerId = review.SellerId,
            ProductId = review.ProductId,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt,
            Version = 0,
            ModerationStatus = "APPROVED",
            ModeratedBy = null
        };
        try
        {
            await Reviews.InsertOneAsync(document, cancellationToken: cancellationToken);
        }
        catch (MongoWriteException exception) when (exception.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new DuplicateReviewException();
        }
        return ToRecord(document);
    }

    public Task<bool> ExistsForOrderAsync(string orderId, CancellationToken cancellationToken) =>
        Reviews.Find(item => item.OrderId == orderId).Limit(1).AnyAsync(cancellationToken);

    public async Task<ReviewPage> ListForSellerAsync(string sellerId, int page, int pageSize,
        CancellationToken cancellationToken)
    {
        var filter = VisibleFor(Builders<ReviewDocument>.Filter.Eq(item => item.SellerId, sellerId));
        var total = await Reviews.CountDocumentsAsync(filter, cancellationToken: cancellationToken);
        var documents = await Reviews.Find(filter)
            .Sort(Builders<ReviewDocument>.Sort.Descending(item => item.CreatedAt).Ascending(item => item.Id))
            .Skip((page - 1) * pageSize).Limit(pageSize).ToListAsync(cancellationToken);
        return new(documents.Select(ToRecord).ToList(), total);
    }

    public async Task<ReviewRatings> GetRatingsForSellerAsync(string sellerId,
        CancellationToken cancellationToken) => await GetRatingsAsync(
            VisibleFor(Builders<ReviewDocument>.Filter.Eq(item => item.SellerId, sellerId)), cancellationToken);

    public async Task<ReviewRatings> GetRatingsForProductAsync(string productId,
        CancellationToken cancellationToken) => await GetRatingsAsync(
            VisibleFor(Builders<ReviewDocument>.Filter.Eq(item => item.ProductId, productId)), cancellationToken);

    // Hidden and rejected reviews stay stored for admins but never count publicly.
    private static FilterDefinition<ReviewDocument> VisibleFor(FilterDefinition<ReviewDocument> filter) =>
        filter & Builders<ReviewDocument>.Filter.Eq(item => item.ModerationStatus, ReviewModerationStatus.Approved);

    public async Task<ReviewModerationWriteResult> ModerateAsync(string reviewId, long expectedVersion,
        string status, string actorId, DateTime moderatedAt, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(reviewId, out var id)) return new(ReviewModerationWriteOutcome.NotFound);
        var filter = Builders<ReviewDocument>.Filter.Eq(item => item.Id, id);
        var current = await Reviews.Find(filter).Project(item => new { item.Version }).FirstOrDefaultAsync(cancellationToken);
        if (current is null) return new(ReviewModerationWriteOutcome.NotFound);
        if (current.Version != expectedVersion) return new(ReviewModerationWriteOutcome.Conflict);
        var update = Builders<ReviewDocument>.Update.Set(item => item.ModerationStatus, status)
            .Set(item => item.ModeratedBy, actorId)
            .Set(item => item.ModeratedAt, moderatedAt).Inc(item => item.Version, 1);
        var updated = await Reviews.FindOneAndUpdateAsync(filter & Builders<ReviewDocument>.Filter.Eq(item => item.Version, expectedVersion), update,
            new FindOneAndUpdateOptions<ReviewDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        return updated is null ? new(ReviewModerationWriteOutcome.Conflict) :
            new(ReviewModerationWriteOutcome.Updated, new(updated.Id.ToString(), updated.Version,
                updated.ModerationStatus, updated.ModeratedBy ?? actorId, updated.ModeratedAt));
    }

    // One $in query over the unique orderId index: resolves hasReview for a whole page of orders.
    public async Task<IReadOnlySet<string>> FindReviewedOrderIdsAsync(IReadOnlyCollection<string> orderIds,
        CancellationToken cancellationToken)
    {
        if (orderIds.Count == 0) return new HashSet<string>();
        var filter = Builders<ReviewDocument>.Filter.In(item => item.OrderId, orderIds);
        var reviewed = await Reviews.Find(filter).Project(item => item.OrderId).ToListAsync(cancellationToken);
        return reviewed.ToHashSet();
    }

    public async Task<WeeklyReviewMetrics> GetWeeklyMetricsAsync(DateTime fromUtc, DateTime toUtc,
        CancellationToken cancellationToken)
    {
        var match = new BsonDocument("$match", new BsonDocument {
            { "createdAt", new BsonDocument { { "$gte", fromUtc }, { "$lt", toUtc } } }
        });
        var count = new BsonDocument("$count", "count");
        var rows = await Reviews.Aggregate<BsonDocument>(new[] { match, count }).ToListAsync(cancellationToken);
        return new(rows.Count == 0 ? 0 : rows[0].GetValue("count", 0).ToInt64());
    }

    private async Task<ReviewRatings> GetRatingsAsync(FilterDefinition<ReviewDocument> filter,
        CancellationToken cancellationToken)
    {
        var documents = await Reviews.Find(filter).Project(item => item.Rating).ToListAsync(cancellationToken);
        var breakdown = Enumerable.Range(1, 5).ToDictionary(rating => rating,
            rating => (long)documents.Count(value => value == rating));
        return new(documents.Count == 0 ? null : Math.Round((decimal)documents.Sum() / documents.Count, 2),
            documents.Count, breakdown);
    }

    private static ReviewRecord ToRecord(ReviewDocument review) => new(review.Id.ToString(), review.OrderId,
        review.BuyerUserId, review.SellerId, review.ProductId, review.Rating, review.Comment, review.CreatedAt,
        review.ModerationStatus);
}
