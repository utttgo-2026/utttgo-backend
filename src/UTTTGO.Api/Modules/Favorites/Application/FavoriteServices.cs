using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Favorites.Contracts;

namespace UTTTGO.Api.Modules.Favorites.Application;

public sealed class ListFavoritesService(IAuthenticatedLocalProfileReader profiles,
    IFavoriteRepository favorites, IProductSummaryReader products, IFavoritesRateLimitGate rateLimit)
    : IListFavoritesService
{
    public async Task<FavoriteListResult> ListAsync(string bearer, FavoritesQuery query,
        CancellationToken cancellationToken)
    {
        try
        {
            var auth = await profiles.ReadAsync(bearer, cancellationToken);
            if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
                AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(FavoriteListOutcome.Unauthorized);
            if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
                return new(FavoriteListOutcome.Unavailable);
            if (auth.Profile.AccountStatus != "Active") return new(FavoriteListOutcome.NotActive);
            if (!await rateLimit.IsAllowedForReadAsync(auth.Profile.Id, cancellationToken))
                return new(FavoriteListOutcome.RateLimited);

            var page = await favorites.ListAsync(auth.Profile.Id, query.Page, query.PageSize,
                cancellationToken);
            var items = new List<FavoriteResponse>(page.Items.Count);
            foreach (var favorite in page.Items)
            {
                var product = await products.FindSummaryAsync(favorite.ProductId, cancellationToken);
                if (product is not null) items.Add(ToResponse(favorite, product));
            }
            return new(FavoriteListOutcome.Success,
                new(items, query.Page, query.PageSize, page.TotalCount));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(FavoriteListOutcome.Unavailable);
        }
    }

    private static FavoriteResponse ToResponse(FavoriteRecord favorite, ProductSummary product) =>
        new(favorite.Id, product.ProductId, product.SellerId, product.Name, product.Price, product.Stock,
            product.Status, product.Status == ProductAvailability.Active && product.Stock > 0,
            favorite.CreatedAt);
}

public interface IListFavoritesService
{
    Task<FavoriteListResult> ListAsync(string bearer, FavoritesQuery query,
        CancellationToken cancellationToken);
}

public sealed class AddFavoriteService(IAuthenticatedLocalProfileReader profiles,
    IFavoriteRepository favorites, IProductSummaryReader products, IFavoritesRateLimitGate rateLimit)
    : IAddFavoriteService
{
    public async Task<FavoriteWriteResult> AddAsync(string bearer, string productId,
        CancellationToken cancellationToken)
    {
        try
        {
            var auth = await profiles.ReadAsync(bearer, cancellationToken);
            if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
                AuthenticatedLocalProfileOutcome.ProfileMissing)
                return new(FavoriteWriteOutcome.Unauthorized);
            if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
                return new(FavoriteWriteOutcome.Unavailable);
            if (auth.Profile.AccountStatus != "Active") return new(FavoriteWriteOutcome.NotActive);
            if (!await rateLimit.IsAllowedForWriteAsync(auth.Profile.Id, cancellationToken))
                return new(FavoriteWriteOutcome.RateLimited);

            var product = await products.FindSummaryAsync(productId, cancellationToken);
            if (product is null) return new(FavoriteWriteOutcome.ProductNotFound);
            var favorite = await favorites.AddAsync(auth.Profile.Id, productId, cancellationToken);
            return new(FavoriteWriteOutcome.Success, ToResponse(favorite, product));
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new(FavoriteWriteOutcome.Unavailable);
        }
    }

    private static FavoriteResponse ToResponse(FavoriteRecord favorite, ProductSummary product) =>
        new(favorite.Id, product.ProductId, product.SellerId, product.Name, product.Price, product.Stock,
            product.Status, product.Status == ProductAvailability.Active && product.Stock > 0,
            favorite.CreatedAt);
}

public interface IAddFavoriteService
{
    Task<FavoriteWriteResult> AddAsync(string bearer, string productId,
        CancellationToken cancellationToken);
}

public sealed class RemoveFavoriteService(IAuthenticatedLocalProfileReader profiles,
    IFavoriteRepository favorites, IFavoritesRateLimitGate rateLimit) : IRemoveFavoriteService
{
    public async Task<FavoriteWriteOutcome> RemoveAsync(string bearer, string productId,
        CancellationToken cancellationToken)
    {
        try
        {
            var auth = await profiles.ReadAsync(bearer, cancellationToken);
            if (auth.Outcome is AuthenticatedLocalProfileOutcome.Unauthorized or
                AuthenticatedLocalProfileOutcome.ProfileMissing)
                return FavoriteWriteOutcome.Unauthorized;
            if (auth.Outcome != AuthenticatedLocalProfileOutcome.Success || auth.Profile is null)
                return FavoriteWriteOutcome.Unavailable;
            if (auth.Profile.AccountStatus != "Active") return FavoriteWriteOutcome.NotActive;
            if (!await rateLimit.IsAllowedForWriteAsync(auth.Profile.Id, cancellationToken))
                return FavoriteWriteOutcome.RateLimited;

            await favorites.RemoveAsync(auth.Profile.Id, productId, cancellationToken);
            return FavoriteWriteOutcome.Success;
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return FavoriteWriteOutcome.Unavailable;
        }
    }
}

public interface IRemoveFavoriteService
{
    Task<FavoriteWriteOutcome> RemoveAsync(string bearer, string productId,
        CancellationToken cancellationToken);
}
