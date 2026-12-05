using UTTTGO.Api.Modules.Favorites.Contracts;

namespace UTTTGO.Api.Modules.Favorites.Application;

public sealed class FavoriteOptions
{
    public int DefaultPageSize { get; set; } = 20;
    public int PageSizeMax { get; set; } = 50;
}

public sealed record FavoritesQuery(int Page, int PageSize);
public sealed record FavoriteRecord(string Id, string UserId, string ProductId, DateTime CreatedAt);
public sealed record FavoritePage(IReadOnlyList<FavoriteRecord> Items, long TotalCount);

public interface IFavoriteRepository
{
    Task<FavoritePage> ListAsync(string userId, int page, int pageSize, CancellationToken cancellationToken);
    Task<FavoriteRecord> AddAsync(string userId, string productId, CancellationToken cancellationToken);
    Task RemoveAsync(string userId, string productId, CancellationToken cancellationToken);
}

public interface IFavoritesRateLimitGate
{
    Task<bool> IsAllowedForReadAsync(string userId, CancellationToken cancellationToken);
    Task<bool> IsAllowedForWriteAsync(string userId, CancellationToken cancellationToken);
}

public enum FavoriteListOutcome { Success, Unauthorized, NotActive, RateLimited, Unavailable }
public sealed record FavoriteListResult(FavoriteListOutcome Outcome, FavoriteListResponse? Response = null);

public enum FavoriteWriteOutcome { Success, Unauthorized, NotActive, ProductNotFound, RateLimited, Unavailable }
public sealed record FavoriteWriteResult(FavoriteWriteOutcome Outcome, FavoriteResponse? Response = null);
