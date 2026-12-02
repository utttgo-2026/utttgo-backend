using FluentAssertions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Favorites.Application;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class FavoriteServiceTests
{
    [Fact]
    public async Task ListUsesAuthenticatedUserAndProjectsLightProductData()
    {
        var favorites = new FavoriteRepositoryDouble(new FavoritePage([
            new FavoriteRecord("favorite-1", "user-1", "product-1", DateTime.UtcNow)], 1));
        var service = new ListFavoritesService(new ProfileDouble(), favorites,
            new ProductReaderDouble(), new RateLimitDouble());

        var result = await service.ListAsync("token", new FavoritesQuery(1, 20), CancellationToken.None);

        result.Outcome.Should().Be(FavoriteListOutcome.Success);
        result.Response!.Items.Should().ContainSingle(item => item.ProductId == "product-1");
        favorites.UserId.Should().Be("user-1");
    }

    [Fact]
    public async Task AddRejectsUnknownProductWithoutWritingFavorite()
    {
        var favorites = new FavoriteRepositoryDouble(new FavoritePage([], 0));
        var service = new AddFavoriteService(new ProfileDouble(), favorites,
            new ProductReaderDouble(missing: true), new RateLimitDouble());

        var result = await service.AddAsync("token", "product-1", CancellationToken.None);

        result.Outcome.Should().Be(FavoriteWriteOutcome.ProductNotFound);
        favorites.AddCalls.Should().Be(0);
    }

    [Fact]
    public async Task RemoveUsesAuthenticatedUserAndIsSuccessfulWhenAlreadyAbsent()
    {
        var favorites = new FavoriteRepositoryDouble(new FavoritePage([], 0));
        var service = new RemoveFavoriteService(new ProfileDouble(), favorites, new RateLimitDouble());

        var result = await service.RemoveAsync("token", "product-1", CancellationToken.None);

        result.Should().Be(FavoriteWriteOutcome.Success);
        favorites.UserId.Should().Be("user-1");
        favorites.ProductId.Should().Be("product-1");
    }

    private sealed class ProfileDouble : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-1", "subject", "user@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class RateLimitDouble : IFavoritesRateLimitGate
    {
        public Task<bool> IsAllowedForReadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<bool> IsAllowedForWriteAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class ProductReaderDouble(ProductSummary? product = null, bool missing = false)
        : IProductSummaryReader
    {
        private readonly ProductSummary value = product ?? new("product-1", "seller-1", "Product", 25m,
            4, ProductAvailability.Active, DateTime.UtcNow);

        public Task<ProductSummary?> FindSummaryAsync(string productId, CancellationToken cancellationToken) =>
            Task.FromResult<ProductSummary?>(missing || value.ProductId != productId ? null : value);
    }

    private sealed class FavoriteRepositoryDouble(FavoritePage page) : IFavoriteRepository
    {
        public string? UserId { get; private set; }
        public string? ProductId { get; private set; }
        public int AddCalls { get; private set; }

        public Task<FavoritePage> ListAsync(string userId, int pageNumber, int pageSize,
            CancellationToken cancellationToken)
        {
            UserId = userId;
            return Task.FromResult(page);
        }

        public Task<FavoriteRecord> AddAsync(string userId, string productId,
            CancellationToken cancellationToken)
        {
            UserId = userId;
            ProductId = productId;
            AddCalls++;
            return Task.FromResult(new FavoriteRecord("favorite-1", userId, productId, DateTime.UtcNow));
        }

        public Task RemoveAsync(string userId, string productId, CancellationToken cancellationToken)
        {
            UserId = userId;
            ProductId = productId;
            return Task.CompletedTask;
        }
    }
}
