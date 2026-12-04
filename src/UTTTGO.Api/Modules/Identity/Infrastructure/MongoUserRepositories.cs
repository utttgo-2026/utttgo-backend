using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Modules.Identity.Application;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class MongoUserRepositories(MongoStore store) : IUserRegistrationRepository,
    ILoginProfileRepository, IProfileUpdateRepository, IAccountDeletionRepository, IAdminUserStatusWriter
{
    private IMongoCollection<UserDocument> Users => store.Database.GetCollection<UserDocument>("users");

    public async Task EnsureAvailableAsync(CancellationToken cancellationToken) =>
        await store.Database.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1),
            cancellationToken: cancellationToken);

    public async Task SavePendingBuyerAsync(PendingBuyerProfile profile, CancellationToken cancellationToken)
    {
        profile = profile with { Email = EmailNormalizer.Normalize(profile.Email) };
        // The unique supabaseUserId index makes simultaneous registrations idempotent.
        var filter = Builders<UserDocument>.Filter.Eq(user => user.SupabaseUserId, profile.SupabaseUserId);
        var update = Builders<UserDocument>.Update
            .SetOnInsert(user => user.Id, ObjectId.GenerateNewId())
            .SetOnInsert(user => user.SupabaseUserId, profile.SupabaseUserId)
            .SetOnInsert(user => user.Email, profile.Email)
            .SetOnInsert(user => user.DisplayName, profile.DisplayName)
            .SetOnInsert(user => user.Roles, [profile.Role])
            .SetOnInsert(user => user.AccountStatus, profile.Status)
            .SetOnInsert(user => user.Version, 0)
            .SetOnInsert(user => user.CreatedAt, DateTime.UtcNow);
        await Users.UpdateOneAsync(filter, update, new UpdateOptions { IsUpsert = true }, cancellationToken);
    }

    public async Task<LocalLoginProfile?> FindBySubjectAsync(string subject, CancellationToken cancellationToken)
    {
        var user = await Users.Find(item => item.SupabaseUserId == subject)
            .FirstOrDefaultAsync(cancellationToken);
        return user is null ? null : ToProfile(user);
    }

    public async Task<LocalLoginProfile?> ActivatePendingAsync(LocalLoginProfile profile,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(profile.Id, out var id)) return null;
        var filter = Builders<UserDocument>.Filter.Eq(user => user.Id, id) &
            Builders<UserDocument>.Filter.Eq(user => user.SupabaseUserId, profile.SupabaseUserId) &
            Builders<UserDocument>.Filter.Eq(user => user.Email, profile.Email) &
            Builders<UserDocument>.Filter.Eq(user => user.AccountStatus, "PendingEmailVerification") &
            Builders<UserDocument>.Filter.Eq(user => user.Version, profile.Version);
        var update = Builders<UserDocument>.Update.Set(user => user.AccountStatus, "Active")
            .Inc(user => user.Version, 1);
        var updated = await Users.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        if (updated is not null) return ToProfile(updated);

        // A concurrent login may already have activated the same profile; never revive another state.
        var current = await FindBySubjectAsync(profile.SupabaseUserId, cancellationToken);
        return current is not null && current.Id == profile.Id &&
            EmailNormalizer.Normalize(current.Email) == EmailNormalizer.Normalize(profile.Email) &&
            current.AccountStatus == "Active" ? current : null;
    }

    public async Task<ProfileUpdateResult> UpdateOwnAsync(string subject, string localId, long expectedVersion,
        string? displayName, bool changeDisplayName, string? phone, bool changePhone,
        CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(localId, out var id)) return new(ProfileUpdateOutcome.Missing);
        var filter = Builders<UserDocument>.Filter.Eq(user => user.Id, id) &
            Builders<UserDocument>.Filter.Eq(user => user.SupabaseUserId, subject) &
            Builders<UserDocument>.Filter.Eq(user => user.Version, expectedVersion) &
            Builders<UserDocument>.Filter.Eq(user => user.AccountStatus, "Active");

        var changes = new List<UpdateDefinition<UserDocument>>
        {
            Builders<UserDocument>.Update.Inc(user => user.Version, 1)
        };
        if (changeDisplayName) changes.Add(Builders<UserDocument>.Update.Set(user => user.DisplayName, displayName!));
        if (changePhone) changes.Add(Builders<UserDocument>.Update.Set(user => user.Phone, phone));
        var updated = await Users.FindOneAndUpdateAsync(filter, Builders<UserDocument>.Update.Combine(changes),
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        if (updated is not null) return new(ProfileUpdateOutcome.Updated, ToProfile(updated));

        var exists = await Users.Find(user => user.Id == id && user.SupabaseUserId == subject &&
            user.AccountStatus == "Active").AnyAsync(cancellationToken);
        return new(exists ? ProfileUpdateOutcome.Conflict : ProfileUpdateOutcome.Missing);
    }

    public async Task<AdminUserStatusTarget?> FindAsync(string userId, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(userId, out var id)) return null;
        var user = await Users.Find(item => item.Id == id).FirstOrDefaultAsync(cancellationToken);
        return user is null ? null : new(user.Id.ToString(), user.SupabaseUserId, user.AccountStatus, user.SellerId);
    }

    public async Task<AdminUserStatusWriteResult> SetStatusAsync(string userId, string expectedStatus,
        string newStatus, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(userId, out var id)) return new(AdminUserStatusWriteOutcome.Missing);
        var filter = Builders<UserDocument>.Filter.Eq(user => user.Id, id) &
            Builders<UserDocument>.Filter.Eq(user => user.AccountStatus, expectedStatus);
        var update = Builders<UserDocument>.Update.Set(user => user.AccountStatus, newStatus)
            .Inc(user => user.Version, 1);
        var updated = await Users.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        if (updated is not null)
            return new(AdminUserStatusWriteOutcome.Updated,
                new(updated.Id.ToString(), updated.SupabaseUserId, updated.AccountStatus, updated.SellerId), expectedStatus);
        var current = await Users.Find(user => user.Id == id).FirstOrDefaultAsync(cancellationToken);
        return current is null ? new(AdminUserStatusWriteOutcome.Missing) :
            current.AccountStatus == newStatus
                ? new(AdminUserStatusWriteOutcome.Unchanged,
                    new(current.Id.ToString(), current.SupabaseUserId, current.AccountStatus, current.SellerId), expectedStatus)
                : new(AdminUserStatusWriteOutcome.Conflict);
    }

    public async Task<AccountDeletionResult> DeleteOwnAsync(string subject, string localId, long expectedVersion,
        string deletedUserRef, CancellationToken cancellationToken)
    {
        if (!ObjectId.TryParse(localId, out var id)) return new(AccountDeletionOutcome.Missing);
        var filter = Builders<UserDocument>.Filter.Eq(user => user.Id, id) &
            Builders<UserDocument>.Filter.Eq(user => user.SupabaseUserId, subject) &
            Builders<UserDocument>.Filter.Eq(user => user.Version, expectedVersion) &
            Builders<UserDocument>.Filter.Eq(user => user.AccountStatus, "Active");
        var update = Builders<UserDocument>.Update.Combine(
            Builders<UserDocument>.Update.Set(user => user.AccountStatus, "Deleted"),
            Builders<UserDocument>.Update.Set(user => user.DisplayName, "Cuenta eliminada"),
            Builders<UserDocument>.Update.Set(user => user.Email, $"deleted+{deletedUserRef.ToLowerInvariant()}@invalid.utttgo.local"),
            Builders<UserDocument>.Update.Set(user => user.Phone, null),
            Builders<UserDocument>.Update.Set(user => user.AvatarMediaAssetId, null),
            Builders<UserDocument>.Update.Set(user => user.DeletedUserRef, deletedUserRef),
            Builders<UserDocument>.Update.Inc(user => user.Version, 1));
        var updated = await Users.FindOneAndUpdateAsync(filter, update,
            new FindOneAndUpdateOptions<UserDocument> { ReturnDocument = ReturnDocument.After }, cancellationToken);
        if (updated is not null) return new(AccountDeletionOutcome.Deleted, ToProfile(updated));
        var current = await Users.Find(user => user.Id == id && user.SupabaseUserId == subject)
            .FirstOrDefaultAsync(cancellationToken);
        return current is null ? new(AccountDeletionOutcome.Missing) :
            current.AccountStatus == "Deleted" ? new(AccountDeletionOutcome.AlreadyDeleted, ToProfile(current)) :
            new(AccountDeletionOutcome.Conflict);
    }

    private static LocalLoginProfile ToProfile(UserDocument user) =>
        new(user.Id.ToString(), user.SupabaseUserId, user.Email, user.AccountStatus,
            user.Roles, user.DisplayName, user.Phone, user.AvatarMediaAssetId, user.Version, user.SellerId,
            user.DeletedUserRef);
}
