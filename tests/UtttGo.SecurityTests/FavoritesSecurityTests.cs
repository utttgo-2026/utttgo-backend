using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Favorites.Application;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class FavoritesSecurityTests
{
    private const string ProductId = "665f1d408b3f2a0012ab34ce";

    [Fact]
    public async Task GetFavoritesRequiresBearerAuthentication()
    {
        using var factory = Factory();
        using var response = await factory.CreateClient().GetAsync("/api/v1/favorites");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PutFavoriteRequiresBearerAuthentication()
    {
        using var factory = Factory();
        using var response = await factory.CreateClient().PutAsync($"/api/v1/favorites/{ProductId}", null);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task DeleteFavoriteRequiresBearerAuthentication()
    {
        using var factory = Factory();
        using var response = await factory.CreateClient().DeleteAsync($"/api/v1/favorites/{ProductId}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task FavoriteOperationsCannotAccessAnotherUsersRecord()
    {
        var repository = new RepositoryDouble();
        using var factory = Factory(repository);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", "valid-token");

        using var put = await client.PutAsync($"/api/v1/favorites/{ProductId}", null);
        using var listed = await client.GetAsync("/api/v1/favorites");
        using var delete = await client.DeleteAsync($"/api/v1/favorites/{ProductId}");

        put.StatusCode.Should().Be(HttpStatusCode.OK);
        listed.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listed.Content.ReadAsStringAsync()).Should().Contain(ProductId);
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        repository.Has("user-1", ProductId).Should().BeTrue();
        repository.Has("user-2", ProductId).Should().BeFalse();
    }

    private static WebApplicationFactory<Program> Factory(RepositoryDouble? repository = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IAuthenticatedLocalProfileReader>();
            services.AddSingleton<IAuthenticatedLocalProfileReader>(new ProfileDouble());
            services.RemoveAll<IFavoriteRepository>();
            services.AddSingleton<IFavoriteRepository>(repository ?? new RepositoryDouble());
            services.RemoveAll<IProductSummaryReader>();
            services.AddSingleton<IProductSummaryReader>(new ProductReaderDouble());
            services.RemoveAll<IFavoritesRateLimitGate>();
            services.AddSingleton<IFavoritesRateLimitGate>(new RateLimitDouble());
        }));

    private sealed class ProfileDouble : IAuthenticatedLocalProfileReader
    {
        public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new AuthenticatedLocalProfileResult(
                AuthenticatedLocalProfileOutcome.Success,
                new LocalLoginProfile("user-2", "subject-2", "user2@utt.edu.mx", "Active", ["Buyer"])));
    }

    private sealed class RateLimitDouble : IFavoritesRateLimitGate
    {
        public Task<bool> IsAllowedForReadAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task<bool> IsAllowedForWriteAsync(string userId, CancellationToken cancellationToken) =>
            Task.FromResult(true);
    }

    private sealed class ProductReaderDouble : IProductSummaryReader
    {
        public Task<ProductSummary?> FindSummaryAsync(string productId, CancellationToken cancellationToken) =>
            Task.FromResult<ProductSummary?>(new ProductSummary(productId, "seller-1", "Product", 20m, 1,
                ProductAvailability.Active, DateTime.UtcNow));
    }

    private sealed class RepositoryDouble : IFavoriteRepository
    {
        private readonly HashSet<(string UserId, string ProductId)> records = [("user-1", ProductId)];

        public bool Has(string userId, string productId) => records.Contains((userId, productId));

        public Task<FavoritePage> ListAsync(string userId, int page, int pageSize,
            CancellationToken cancellationToken) => Task.FromResult(new FavoritePage(
            records.Where(record => record.UserId == userId)
                .Select(record => new FavoriteRecord("favorite", record.UserId, record.ProductId, DateTime.UtcNow))
                .ToList(), records.LongCount(record => record.UserId == userId)));

        public Task<FavoriteRecord> AddAsync(string userId, string productId,
            CancellationToken cancellationToken)
        {
            records.Add((userId, productId));
            return Task.FromResult(new FavoriteRecord("favorite", userId, productId, DateTime.UtcNow));
        }

        public Task RemoveAsync(string userId, string productId, CancellationToken cancellationToken)
        {
            records.Remove((userId, productId));
            return Task.CompletedTask;
        }
    }
}
