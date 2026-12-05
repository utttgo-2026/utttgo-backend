namespace UTTTGO.Api.Modules.Favorites.Contracts;

public sealed record FavoriteResponse(string FavoriteId, string ProductId, string SellerId,
    string ProductName, decimal Price, int Stock, string Status, bool IsAvailable, DateTime CreatedAt);

public sealed record FavoriteListResponse(IReadOnlyList<FavoriteResponse> Items, int Page,
    int PageSize, long TotalCount);
