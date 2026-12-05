using UTTTGO.Api.Modules.Catalog.Contracts;

namespace UTTTGO.Api.Modules.Catalog.Application;

// The Catalog module owns the products collection. Only this module reads or writes it.
public interface IProductRepository
{
    Task<ProductPage> ListAsync(ProductListQuery query, CancellationToken cancellationToken);
    Task<ProductPage> ListForSellerAsync(string sellerId, int page, int pageSize,
        CancellationToken cancellationToken);
    Task<ProductRecord?> FindByIdAsync(string productId, CancellationToken cancellationToken);
    Task<ProductRecord> CreateAsync(NewProduct product, CancellationToken cancellationToken);
    Task<ProductUpdateResult> UpdateOwnAsync(string sellerId, string productId, long expectedVersion,
        ProductChanges changes, CancellationToken cancellationToken);
    Task<ProductUpdateResult> UpdateAvailabilityAsync(string sellerId, string productId, long expectedVersion,
        string status, CancellationToken cancellationToken);
}

public interface IProductSummaryReader
{
    Task<ProductSummary?> FindSummaryAsync(string productId, CancellationToken cancellationToken);
}

public sealed record ProductSummary(string ProductId, string SellerId, string Name, decimal Price,
    int Stock, string Status, DateTime UpdatedAt);

// Identity requests only this owner operation; it must not depend on the full product repository.
public interface IAccountDeletionCatalog
{
    Task PauseProductsForSellerAsync(string sellerId, CancellationToken cancellationToken);
}

public interface IAccountStatusCatalog
{
    Task PauseProductsForSellerAsync(string sellerId, CancellationToken cancellationToken);
}

// The Catalog module owns the categories collection as well.
public interface ICategoryRepository
{
    Task<CategoryRecord?> FindByIdAsync(string categoryId, CancellationToken cancellationToken);
    Task<IReadOnlyList<CategoryRecord>> ListActiveAsync(CancellationToken cancellationToken);
    Task<CategoryPage> ListAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<CategoryWriteResult> CreateAsync(string name, string normalizedName, int sortOrder, CancellationToken cancellationToken);
    Task<CategoryWriteResult> UpdateAsync(string categoryId, string? name, string? normalizedName, int? sortOrder,
        bool? isActive, CancellationToken cancellationToken);
    Task<CategoryDeleteResult> DeleteIfUnusedAsync(string categoryId, CancellationToken cancellationToken);
}

public enum CategoryWriteOutcome { Created, Updated, Missing, Duplicate }
public sealed record CategoryWriteResult(CategoryWriteOutcome Outcome, CategoryRecord? Category = null);
public enum CategoryDeleteOutcome { Deleted, Missing, HasProducts }
public sealed record CategoryDeleteResult(CategoryDeleteOutcome Outcome);

public sealed record ProductRecord(string ProductId, string SellerId, string Name, string Description,
    IReadOnlyList<string> Ingredients, string CategoryId, decimal Price, int Stock, string Status,
    long Version, DateTime CreatedAt, DateTime UpdatedAt, string? MediaAssetId = null);

public sealed record ProductPage(IReadOnlyList<ProductRecord> Items, long Total);

public sealed record NewProduct(string SellerId, string Name, string Description,
    IReadOnlyList<string> Ingredients, string CategoryId, decimal Price, int Stock, string? MediaAssetId = null);

public sealed record ProductChanges(bool HasName, string? Name, bool HasDescription, string? Description,
    bool HasIngredients, IReadOnlyList<string>? Ingredients, bool HasPrice, decimal? Price, bool HasStock,
    int? Stock, bool HasMediaAssetId = false, string? MediaAssetId = null);

public enum ProductUpdateOutcome { Updated, Missing, Conflict }

public sealed record ProductUpdateResult(ProductUpdateOutcome Outcome, ProductRecord? Product = null);

public sealed record CategoryRecord(string CategoryId, string Name, bool IsActive, int SortOrder,
    DateTime CreatedAt = default, DateTime UpdatedAt = default);

public sealed record CategoryPage(IReadOnlyList<CategoryRecord> Items, long Total);

// Distributed rate limiting: public reads fail closed and seller writes are partitioned by owner.
public interface ICatalogRateLimitGate
{
    Task<bool> IsAllowedForPublicReadAsync(CancellationToken cancellationToken);
    Task<bool> IsAllowedForWriteAsync(string sellerId, CancellationToken cancellationToken);
}

public interface IAdminCategoryRateLimitGate
{
    Task<bool> IsAllowedAsync(string adminId, CancellationToken cancellationToken);
}

public interface ICatalogCache
{
    Task<ProductListResponse?> GetProductsAsync(ProductListQuery query, CancellationToken cancellationToken);
    Task SetProductsAsync(ProductListQuery query, ProductListResponse response,
        CancellationToken cancellationToken);
    Task<CategoryListResponse?> GetCategoriesAsync(int page, int pageSize,
        CancellationToken cancellationToken);
    Task SetCategoriesAsync(int page, int pageSize, CategoryListResponse response,
        CancellationToken cancellationToken);
    Task InvalidateAsync(CancellationToken cancellationToken);
}

// Reviews owns the ratings. No rating is inferred from product records or from seller data.
public interface IProductRatingsReader
{
    Task<ProductRatingsSnapshot?> GetForProductAsync(string productId, CancellationToken cancellationToken);
}

public sealed record ProductRatingsSnapshot(decimal? Average, long Count);
