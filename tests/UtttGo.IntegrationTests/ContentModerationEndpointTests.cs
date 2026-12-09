using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using FluentAssertions;
using Xunit;

namespace UtttGo.IntegrationTests;

// Rejected or unverifiable product text must never reach the repository.
public sealed class ContentModerationEndpointTests
{
    private const string Token = "test-token";
    private const string ValidPayloadPrefix = """
        {"description":"Tacos con piña","categoryId":"507f1f77bcf86cd799439031","price":55.50,"stock":10,
        """;

    [Fact]
    public async Task RejectedNameReturns422NamingTheFieldAndSavesNothing()
    {
        var products = new CatalogProductRepository();
        var guardrail = new GuardrailStub();
        guardrail.BlockedTerms.Add("pendejo");
        using var factory = CatalogEndpointTests.Factory(products: products, guardrail: guardrail);
        using var client = factory.CreateClient();

        using var response = await SendCreate(client,
            $"{ValidPayloadPrefix} \"name\":\"Tacos pendejos\",\"ingredients\":[\"Piña\"]}}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("code").GetString().Should().Be("CONTENT_MODERATION_REJECTED");
        body.RootElement.GetProperty("correlationId").GetString().Should().NotBeNullOrWhiteSpace();
        body.RootElement.GetProperty("rejectedFields").EnumerateArray()
            .Select(item => item.GetProperty("field").GetString()).Should().Equal("name");
        products.CreateCalls.Should().Be(0);
    }

    [Fact]
    public async Task RejectedIngredientIsIdentifiedByItsArrayIndex()
    {
        var products = new CatalogProductRepository();
        var guardrail = new GuardrailStub();
        guardrail.BlockedTerms.Add("pendejo");
        using var factory = CatalogEndpointTests.Factory(products: products, guardrail: guardrail);
        using var client = factory.CreateClient();

        using var response = await SendCreate(client,
            $"{ValidPayloadPrefix} \"name\":\"Tacos de pastor\",\"ingredients\":[\"Piña\",\"p3nd3j0\"]}}");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("rejectedFields").EnumerateArray()
            .Select(item => item.GetProperty("field").GetString()).Should().Equal("ingredients[1]");
        products.CreateCalls.Should().Be(0);
    }

    [Fact]
    public async Task UnverifiableTextReturns503AndSavesNothing()
    {
        var products = new CatalogProductRepository();
        var guardrail = new GuardrailStub { Unavailable = true };
        using var factory = CatalogEndpointTests.Factory(products: products, guardrail: guardrail);
        using var client = factory.CreateClient();

        using var response = await SendCreate(client,
            $"{ValidPayloadPrefix} \"name\":\"Tacos de pastor\",\"ingredients\":[\"Piña\"]}}");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        body.RootElement.GetProperty("code").GetString().Should().Be("TEXT_MODERATION_UNAVAILABLE");
        body.RootElement.GetProperty("correlationId").GetString().Should().NotBeNullOrWhiteSpace();
        products.CreateCalls.Should().Be(0);
    }

    [Fact]
    public async Task LegitimateMexicanFoodIsPublished()
    {
        var products = new CatalogProductRepository();
        var guardrail = new GuardrailStub();
        guardrail.BlockedTerms.Add("pendejo");
        using var factory = CatalogEndpointTests.Factory(products: products, guardrail: guardrail);
        using var client = factory.CreateClient();

        using var response = await SendCreate(client,
            $"{ValidPayloadPrefix} \"name\":\"Tacos de lengua\",\"ingredients\":[\"Pollo\",\"Huevos\",\"Chile\",\"Chorizo\"]}}");

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        products.CreateCalls.Should().Be(1);
    }

    private static Task<HttpResponseMessage> SendCreate(HttpClient client, string json)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/products")
        {
            Content = CatalogEndpointTests.JsonContent(json)
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Token);
        return client.SendAsync(request);
    }
}
