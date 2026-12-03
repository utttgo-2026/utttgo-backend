using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using UTTTGO.Api.Shared.Infrastructure;

namespace UTTTGO.Api.Modules.Identity.Infrastructure;

public sealed class DemoAdminSeedOptions
{
    public bool Enabled { get; set; }
    public string? SupabaseUserId { get; set; }
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
}

public sealed class DemoAdminSeedHostedService(MongoStore store, IOptions<DemoAdminSeedOptions> options,
    ILogger<DemoAdminSeedHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        var seed = options.Value;
        if (!seed.Enabled) return;
        if (string.IsNullOrWhiteSpace(seed.SupabaseUserId) || string.IsNullOrWhiteSpace(seed.Email) ||
            string.IsNullOrWhiteSpace(seed.DisplayName))
            throw new InvalidOperationException(
                "Demo admin seed requires DEMO_ADMIN_SUPABASE_USER_ID, DEMO_ADMIN_EMAIL and DEMO_ADMIN_DISPLAY_NAME.");

        var users = store.Database.GetCollection<UserDocument>("users");
        var update = Builders<UserDocument>.Update
            .SetOnInsert(user => user.Id, ObjectId.GenerateNewId())
            .SetOnInsert(user => user.CreatedAt, DateTime.UtcNow)
            .Set(user => user.Email, seed.Email.Trim())
            .Set(user => user.DisplayName, seed.DisplayName.Trim())
            .Set(user => user.Roles, new List<string> { "Admin" })
            .Set(user => user.AccountStatus, "Active");
        await users.UpdateOneAsync(user => user.SupabaseUserId == seed.SupabaseUserId.Trim(), update,
            new UpdateOptions { IsUpsert = true }, cancellationToken);
        logger.LogInformation("Demo admin seed completed for configured subject.");
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
