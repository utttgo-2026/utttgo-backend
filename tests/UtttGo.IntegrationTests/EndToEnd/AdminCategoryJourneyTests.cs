using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.IntegrationTests.EndToEnd;

[Trait("Category", "E2E")]
public sealed class AdminCategoryJourneyTests
{
    [Fact]
    public async Task OnlyAdminCanCreateUpdateAndDeleteAnUnusedCategory()
    {
        await using var host = await EndToEndHost.StartAsync(services =>
        {
            services.RemoveAll<ISessionService>();
            services.AddSingleton<ISessionService>(new Sessions());
        });
        const string route = "/api/v1/admin/categories";
        using var admin = host.CreateClient();
        using var buyer = host.CreateClient();
        admin.DefaultRequestHeaders.Authorization = new("Bearer", "test-admin");
        buyer.DefaultRequestHeaders.Authorization = new("Bearer", "test-buyer");
        var request = new { name = "Bebidas", sortOrder = 2 };
        using var deniedCreate = await buyer.PostAsJsonAsync(route, request);
        deniedCreate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var created = await admin.PostAsJsonAsync(route, request);
        created.StatusCode.Should().Be(HttpStatusCode.Created);
        var category = await created.Content.ReadFromJsonAsync<AdminCategoryResponse>();
        var path = $"{route}/{category!.Id}";
        using var deniedUpdate = await buyer.PatchAsJsonAsync(path, new { name = "Cambio" });
        deniedUpdate.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var deniedDelete = await buyer.DeleteAsync(path);
        deniedDelete.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var updated = await admin.PatchAsJsonAsync(path, new { sortOrder = 3 });
        updated.StatusCode.Should().Be(HttpStatusCode.OK);
        var persisted = await updated.Content.ReadFromJsonAsync<AdminCategoryResponse>();
        persisted!.Name.Should().Be(request.name);
        persisted.SortOrder.Should().Be(3);
        using var deleted = await admin.DeleteAsync(path);
        deleted.StatusCode.Should().Be(HttpStatusCode.NoContent);
        using var missing = await admin.DeleteAsync(path);
        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed class Sessions : ISessionService
    {
        public Task<SessionResult> GetSessionAsync(string token, CancellationToken ct) => throw new NotSupportedException();
        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken ct) =>
            Task.FromResult(token is "test-admin" or "test-buyer"
                ? new SessionAuthorization(SessionOutcome.Success, new LocalLoginProfile(token, "subject", "test@example.invalid",
                    "Active", [token == "test-admin" ? "Admin" : "Buyer"], "Test"))
                : new SessionAuthorization(SessionOutcome.Unauthorized));
    }
}
