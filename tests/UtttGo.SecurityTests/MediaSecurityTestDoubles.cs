using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Modules.Media.Application;

namespace UtttGo.SecurityTests;

internal sealed class MediaSecurityProfile(string userId) : IAuthenticatedLocalProfileReader
{
    public Task<AuthenticatedLocalProfileResult> ReadAsync(string token, CancellationToken cancellationToken) =>
        Task.FromResult(new AuthenticatedLocalProfileResult(
            AuthenticatedLocalProfileOutcome.Success,
            new LocalLoginProfile(userId, "subject-" + userId, userId + "@utt.edu.mx", "Active", ["Seller"],
                SellerId: "seller-1")));
}

internal sealed class MediaSecurityRepository(MediaRecord? value = null) : IMediaRepository
{
    public MediaRecord? Value { get; set; } = value;
    public Task AddAsync(MediaRecord record, CancellationToken cancellationToken)
    {
        Value = record;
        return Task.CompletedTask;
    }
    public Task<MediaRecord?> FindAsync(string id, CancellationToken cancellationToken) =>
        Task.FromResult(Value?.Id == id ? Value : null);
    public Task<IReadOnlyList<MediaRecord>> ListForOwnerAsync(string ownerId,
        CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<MediaRecord>>([]);
    public Task<bool> TransitionAsync(string id, string ownerId, long version, string from, string to,
        CancellationToken cancellationToken) => Task.FromResult(false);
    public Task<bool> PromoteAsync(string id, string ownerId, long version, string sourceKey, string targetKey,
        CancellationToken cancellationToken) => Task.FromResult(false);
    public Task<bool> MarkDeletedAsync(string id, string ownerId, long version, CancellationToken cancellationToken) =>
        Task.FromResult(false);
}

internal sealed class MediaSecurityObjectStore : IMediaObjectStore
{
    public Task<(string Url, DateTime ExpiresAt, IReadOnlyDictionary<string, string> Headers)> SignPutAsync(
        string key, string mime, CancellationToken cancellationToken) =>
        Task.FromResult<(string, DateTime, IReadOnlyDictionary<string, string>)>(
            ("https://local.invalid/put", DateTime.UtcNow.AddMinutes(1), new Dictionary<string, string>
            {
                ["Content-Type"] = mime
            }));
    public Task<(long Length, string Mime)?> HeadAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult<(long, string)?>(null);
    public Task<MediaReadUrl> SignGetAsync(string key, CancellationToken cancellationToken) =>
        Task.FromResult(new MediaReadUrl("https://local.invalid/get", DateTime.UtcNow.AddMinutes(1)));
    public Task CopyAsync(string sourceKey, string targetKey, string mime, CancellationToken cancellationToken) =>
        Task.CompletedTask;
    public Task DeleteAsync(string key, CancellationToken cancellationToken) => Task.CompletedTask;
}
