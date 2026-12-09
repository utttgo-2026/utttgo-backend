using FluentAssertions;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Catalog.Contracts;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class ProductDescriptionServiceTests
{
    private static readonly GenerateProductDescriptionRequest ValidRequest = new()
    {
        Name = "Tacos de pastor (3 pza)",
        Ingredients = ["Piña", "Cilantro"],
        CategoryId = CatalogFixtures.CategoryId,
        Tone = "friendly"
    };

    [Fact]
    public async Task ActiveSellerGetsEditableSuggestion()
    {
        var generator = new DescriptionGeneratorDouble();

        var result = await Service(SellerProfile(), generator: generator)
            .GenerateAsync("token", ValidRequest, default);

        result.Outcome.Should().Be(GenerateProductDescriptionOutcome.Generated);
        result.Response!.SuggestedDescription.Should().Be("Tacos de pastor con piña.");
        result.Response.Model.Should().Be("test-model");
        result.Response.GeneratedAt.Kind.Should().Be(DateTimeKind.Utc);
        generator.LastPrompt!.Tone.Should().Be("friendly");
        generator.LastPrompt.Ingredients.Should().Equal("Piña", "Cilantro");
    }

    [Fact]
    public async Task BuyerWithoutSellerRoleIsRejectedBeforeCallingTheModel()
    {
        var generator = new DescriptionGeneratorDouble();

        var result = await Service(new AuthenticatedProfileDouble
        {
            Profile = SellerFixtures.Buyer("Active", null, false)
        }, generator: generator)
            .GenerateAsync("token", ValidRequest, default);

        result.Outcome.Should().Be(GenerateProductDescriptionOutcome.NotSeller);
        generator.Calls.Should().Be(0);
    }

    [Fact]
    public async Task InactiveAccountIsRejected()
    {
        var result = await Service(new AuthenticatedProfileDouble
        {
            Profile = SellerFixtures.Buyer("Suspended", CatalogFixtures.SellerId, true)
        })
            .GenerateAsync("token", ValidRequest, default);

        result.Outcome.Should().Be(GenerateProductDescriptionOutcome.AccountNotActive);
    }

    [Fact]
    public async Task InvalidSessionIsUnauthorized()
    {
        var result = await Service(new AuthenticatedProfileDouble
        {
            Outcome = AuthenticatedLocalProfileOutcome.Unauthorized
        })
            .GenerateAsync("token", ValidRequest, default);

        result.Outcome.Should().Be(GenerateProductDescriptionOutcome.Unauthorized);
    }

    [Fact]
    public async Task RateLimitRejectionDoesNotCallTheModel()
    {
        var generator = new DescriptionGeneratorDouble();

        var result = await Service(SellerProfile(), new DescriptionRateLimitDouble { Allowed = false }, generator)
            .GenerateAsync("token", ValidRequest, default);

        result.Outcome.Should().Be(GenerateProductDescriptionOutcome.RateLimited);
        generator.Calls.Should().Be(0);
    }

    [Fact]
    public async Task RedisOrModelFailureFallsBackToUnavailable()
    {
        var redisDown = await Service(SellerProfile(), new DescriptionRateLimitDouble { Fail = true })
            .GenerateAsync("token", ValidRequest, default);
        redisDown.Outcome.Should().Be(GenerateProductDescriptionOutcome.Unavailable);

        var modelDown = await Service(SellerProfile(), generator: new DescriptionGeneratorDouble { Fail = true })
            .GenerateAsync("token", ValidRequest, default);
        modelDown.Outcome.Should().Be(GenerateProductDescriptionOutcome.Unavailable);
    }

    [Fact]
    public async Task OmittedToneDefaultsToNeutral()
    {
        var generator = new DescriptionGeneratorDouble();

        await Service(SellerProfile(), generator: generator).GenerateAsync("token",
            new GenerateProductDescriptionRequest { Name = "Agua de horchata" }, default);

        generator.LastPrompt!.Tone.Should().Be("neutral");
    }

    private static AuthenticatedProfileDouble SellerProfile() =>
        new() { Profile = SellerFixtures.Buyer("Active", CatalogFixtures.SellerId, true) };

    private static GenerateProductDescriptionService Service(AuthenticatedProfileDouble profiles,
        IProductDescriptionRateLimitGate? rateLimit = null, IProductDescriptionGenerator? generator = null) =>
        new(profiles, rateLimit ?? new DescriptionRateLimitDouble(),
            generator ?? new DescriptionGeneratorDouble(), new ApprovingTextModeration());

    private sealed class DescriptionRateLimitDouble : IProductDescriptionRateLimitGate
    {
        public bool Allowed { get; set; } = true;
        public bool Fail { get; set; }

        public Task<bool> IsAllowedAsync(string sellerId, CancellationToken cancellationToken)
        {
            if (Fail) throw new InvalidOperationException("internal-secret");
            return Task.FromResult(Allowed);
        }
    }

    private sealed class DescriptionGeneratorDouble : IProductDescriptionGenerator
    {
        public bool Fail { get; set; }
        public int Calls { get; private set; }
        public ProductDescriptionPrompt? LastPrompt { get; private set; }

        public Task<GeneratedProductDescription> GenerateAsync(ProductDescriptionPrompt prompt,
            CancellationToken cancellationToken)
        {
            Calls++;
            LastPrompt = prompt;
            if (Fail) throw new InvalidOperationException("internal-secret");
            return Task.FromResult(new GeneratedProductDescription("Tacos de pastor con piña.", "test-model"));
        }
    }
}
