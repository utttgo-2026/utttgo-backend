using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.SecurityTests;

public sealed class AdminCategorySecurityTests
{
    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task AdminCategoryRoutesRequireABearerToken(string method)
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(new AdminSessionDouble { Outcome = SessionOutcome.Unauthorized }, categories);
        using var client = factory.CreateClient();

        using var response = await Send(client, method);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync()).Should().Contain("UNAUTHORIZED").And.Contain("correlationId");
        WriteCalls(categories).Should().Be(0);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task NonAdminCannotCreateUpdateOrDeleteCategories(string method)
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(new AdminSessionDouble
        {
            Profile = new LocalLoginProfile("buyer-1", "sub-2", "buyer@uttt.edu.mx", "Active", ["Buyer"])
        }, categories);
        using var client = Authorized(factory, "buyer-token");

        using var response = await Send(client, method);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadAsStringAsync()).Should().Contain("FORBIDDEN");
        WriteCalls(categories).Should().Be(0);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    [InlineData("DELETE")]
    public async Task RateLimitDenialRejectsBeforeAnyWrite(string method)
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(categories: categories, gate: new AdminCategoryRateLimitGate { Allowed = false });
        using var client = Authorized(factory);

        using var response = await Send(client, method);

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        (await response.Content.ReadAsStringAsync()).Should().Contain("RATE_LIMITED");
        WriteCalls(categories).Should().Be(0);
    }

    [Fact]
    public async Task RateLimitStoreFailureFailsClosedWithoutLeakingDetails()
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(categories: categories, gate: new AdminCategoryRateLimitGate { Fail = true });
        using var client = Authorized(factory);

        using var response = await client.PostAsJsonAsync(AdminPath, new { name = "Bebidas", sortOrder = 1 });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("CATALOG_UNAVAILABLE")
            .And.NotContain("internal-secret");
        WriteCalls(categories).Should().Be(0);
    }

    [Fact]
    public async Task SessionStoreFailureFailsClosedWithoutLeakingDetails()
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(new AdminSessionDouble { Outcome = SessionOutcome.Unavailable }, categories);
        using var client = Authorized(factory);

        using var response = await client.PostAsJsonAsync(AdminPath, new { name = "Bebidas", sortOrder = 1 });

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadAsStringAsync()).Should().Contain("CATALOG_UNAVAILABLE")
            .And.NotContain("internal-secret");
        WriteCalls(categories).Should().Be(0);
    }

    [Fact]
    public async Task InvalidBodyIsRejectedBeforeTheRepository()
    {
        var categories = new CatalogCategoryRepository();
        using var factory = Factory(categories: categories);
        using var client = Authorized(factory);

        using var create = await client.PostAsJsonAsync(AdminPath, new { });
        using var update = await client.PatchAsJsonAsync($"{AdminPath}/any-id", new { name = "" });

        create.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        update.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await create.Content.ReadAsStringAsync()).Should().Contain("VALIDATION_ERROR");
        (await update.Content.ReadAsStringAsync()).Should().Contain("VALIDATION_ERROR");
        WriteCalls(categories).Should().Be(0);
    }

    [Fact]
    public async Task ErrorResponsesNeverEchoTheBearerToken()
    {
        using var factory = Factory(new AdminSessionDouble
        {
            Profile = new LocalLoginProfile("buyer-1", "sub-2", "buyer@uttt.edu.mx", "Active", ["Buyer"])
        });
        using var client = Authorized(factory, "admin-secret-marker");

        using var response = await client.DeleteAsync($"{AdminPath}/any-id");

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().Contain("correlationId").And.NotContain("admin-secret-marker");
    }

    private const string AdminPath = "/api/v1/admin/categories";

    private static Task<HttpResponseMessage> Send(HttpClient client, string method)
    {
        var request = new HttpRequestMessage(new HttpMethod(method),
            method == "POST" ? AdminPath : $"{AdminPath}/any-id");
        if (method != "DELETE")
        {
            object body = method == "POST"
                ? new { name = "Bebidas", sortOrder = 1 }
                : new { name = "Bebidas" };
            request.Content = JsonContent.Create(body);
        }
        return client.SendAsync(request);
    }

    private static int WriteCalls(CatalogCategoryRepository categories) =>
        categories.CreateCalls + categories.UpdateCalls + categories.DeleteCalls;

    private static HttpClient Authorized(WebApplicationFactory<Program> factory, string token = "admin-token")
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static WebApplicationFactory<Program> Factory(
        AdminSessionDouble? session = null,
        CatalogCategoryRepository? categories = null,
        AdminCategoryRateLimitGate? gate = null) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<ISessionService>();
            services.RemoveAll<IAdminCategoryRateLimitGate>();
            services.RemoveAll<ICategoryRepository>();
            services.RemoveAll<ICatalogCache>();
            services.AddSingleton<ISessionService>(session ?? new AdminSessionDouble());
            services.AddSingleton<IAdminCategoryRateLimitGate>(gate ?? new AdminCategoryRateLimitGate());
            services.AddSingleton<ICategoryRepository>(categories ?? new CatalogCategoryRepository());
            services.AddSingleton<ICatalogCache>(new NoopCatalogCache());
        }));

    private sealed class AdminSessionDouble : ISessionService
    {
        public SessionOutcome Outcome { get; set; } = SessionOutcome.Success;
        public LocalLoginProfile? Profile { get; set; } =
            new("admin-1", "sub-1", "admin@uttt.edu.mx", "Active", ["Admin"]);

        public Task<SessionResult> GetSessionAsync(string token, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<SessionAuthorization> AuthenticateAsync(string token, CancellationToken cancellationToken) =>
            Task.FromResult(new SessionAuthorization(Outcome, Profile));
    }
}
