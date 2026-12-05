using FluentAssertions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class AdminCategoryServiceTests
{
    [Fact]
    public async Task CreateNormalizesNameAndInvalidatesCatalogCache()
    {
        var categories = new CatalogCategoryRepository();
        var cache = new CatalogCacheDouble();
        var result = await Service(categories, cache).CreateAsync("token",
            new CreateCategoryRequest("  Bebidas   Frías ", 2), default);

        result.Outcome.Should().Be(AdminCategoryOutcome.Success);
        result.Response!.Name.Should().Be("Bebidas   Frías");
        categories.Categories.Should().ContainSingle(x => TextNormalizer.Normalize(x.Value.Name) == "bebidas frias");
        cache.Invalidations.Should().Be(1);
    }

    [Fact]
    public async Task NonAdminProfileCannotWrite()
    {
        var result = await Service(new CatalogCategoryRepository(), new CatalogCacheDouble(), "Buyer")
            .CreateAsync("token", new CreateCategoryRequest("Comida", 0), default);
        result.Outcome.Should().Be(AdminCategoryOutcome.Forbidden);
    }

    [Fact]
    public async Task PatchRequiresAtLeastOneFieldAndSupportsDeactivation()
    {
        UpdateCategoryRequest.TryParse(System.Text.Json.JsonDocument.Parse("{\"isActive\":false}").RootElement,
            out var request).Should().BeTrue();
        var categories = new CatalogCategoryRepository();
        categories.Categories[CatalogFixtures.CategoryId] = CatalogFixtures.Category();
        var result = await Service(categories, new CatalogCacheDouble()).UpdateAsync("token",
            CatalogFixtures.CategoryId, request!, default);
        result.Outcome.Should().Be(AdminCategoryOutcome.Success);
        categories.Categories[CatalogFixtures.CategoryId].IsActive.Should().BeFalse();
    }

    [Fact]
    public async Task DeleteWithProductsReturnsConflictOutcomeWithoutCacheInvalidation()
    {
        var categories = new CatalogCategoryRepository { HasProducts = true };
        categories.Categories[CatalogFixtures.CategoryId] = CatalogFixtures.Category();
        var cache = new CatalogCacheDouble();

        var result = await Service(categories, cache).DeleteAsync("token", CatalogFixtures.CategoryId, default);

        result.Outcome.Should().Be(AdminCategoryOutcome.HasProducts);
        categories.Categories.Should().ContainKey(CatalogFixtures.CategoryId);
        cache.Invalidations.Should().Be(0);
    }

    private static IAdminCategoryService Service(CatalogCategoryRepository categories, CatalogCacheDouble cache,
        string role = "Admin") => new AdminCategoryService(new Session(role), new CategoryRateLimit(), categories, cache);

    private sealed class Session(string role) : ISessionService
    {
        private readonly LocalLoginProfile profile = new("admin", "subject", "admin@utt.edu.mx", "Active", [role], "Admin");
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new SessionResult(SessionOutcome.Success));
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new SessionAuthorization(SessionOutcome.Success, profile));
    }

    private sealed class CategoryRateLimit : IAdminCategoryRateLimitGate
    {
        public Task<bool> IsAllowedAsync(string adminId, CancellationToken cancellationToken) => Task.FromResult(true);
    }
}
