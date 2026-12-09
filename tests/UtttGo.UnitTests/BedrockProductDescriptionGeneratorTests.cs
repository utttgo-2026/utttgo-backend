using System.Text;
using System.Text.Json;
using Amazon;
using Amazon.BedrockRuntime;
using Amazon.BedrockRuntime.Model;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using UTTTGO.Api.Modules.Catalog.Application;
using UTTTGO.Api.Modules.Catalog.Infrastructure;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class BedrockProductDescriptionGeneratorTests
{
    private const string NovaLiteModelId = "us.amazon.nova-lite-v1:0";

    private static readonly ProductDescriptionPrompt Prompt = new(
        "Tacos de pastor (3 pza)", ["Piña", "Cilantro"], null, "friendly");

    [Fact]
    public async Task SendsNovaMessagesSchemaToConfiguredModelAndParsesOutput()
    {
        var client = new FakeBedrockRuntimeClient(NovaResponse("Tacos de pastor con piña y cilantro."));

        var result = await Create(client).GenerateAsync(Prompt, default);

        result.Text.Should().Be("Tacos de pastor con piña y cilantro.");
        result.Model.Should().Be(NovaLiteModelId);

        client.Request.Should().NotBeNull();
        client.Request!.ModelId.Should().Be(NovaLiteModelId);
        client.Request.ContentType.Should().Be("application/json");

        using var body = ReadBody(client.Request);
        var root = body.RootElement;
        root.GetProperty("schemaVersion").GetString().Should().Be("messages-v1");
        root.TryGetProperty("anthropic_version", out _).Should().BeFalse();
        root.GetProperty("system")[0].GetProperty("text").GetString().Should().NotBeNullOrWhiteSpace();
        root.GetProperty("messages")[0].GetProperty("role").GetString().Should().Be("user");
        root.GetProperty("messages")[0].GetProperty("content")[0].GetProperty("text").GetString()
            .Should().Contain("cercano y amable");
        root.GetProperty("inferenceConfig").GetProperty("max_new_tokens").GetInt32().Should().Be(300);
    }

    [Fact]
    public async Task StripsHtmlAndControlCharactersFromModelOutput()
    {
        var client = new FakeBedrockRuntimeClient(NovaResponse("<b>Tacos\u0001 de pastor</b>"));

        var result = await Create(client).GenerateAsync(Prompt, default);

        result.Text.Should().Be("Tacos de pastor");
    }

    [Fact]
    public async Task EmptyModelOutputIsRejected()
    {
        var client = new FakeBedrockRuntimeClient(NovaResponse("<br/>   "));

        var act = () => Create(client).GenerateAsync(Prompt, default);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task AnthropicShapedResponseIsRejectedAsUnexpected()
    {
        var client = new FakeBedrockRuntimeClient(
            """{"content":[{"type":"text","text":"Tacos de pastor."}]}""");

        var act = () => Create(client).GenerateAsync(Prompt, default);

        await act.Should().ThrowAsync<InvalidOperationException>()
            .WithMessage("*unexpected response shape*");
    }

    private static BedrockProductDescriptionGenerator Create(FakeBedrockRuntimeClient client) =>
        new(client,
            Options.Create(new BedrockOptions { ModelId = NovaLiteModelId, MaxOutputTokens = 300, TimeoutSeconds = 8 }),
            NullLogger<BedrockProductDescriptionGenerator>.Instance,
            new HttpContextAccessor());

    private static string NovaResponse(string text) =>
        JsonSerializer.Serialize(new
        {
            output = new { message = new { role = "assistant", content = new[] { new { text } } } },
            stopReason = "end_turn",
            usage = new { inputTokens = 10, outputTokens = 10, totalTokens = 20 }
        });

    private static JsonDocument ReadBody(InvokeModelRequest request)
    {
        request.Body.Position = 0;
        using var reader = new StreamReader(request.Body, Encoding.UTF8, leaveOpen: true);
        return JsonDocument.Parse(reader.ReadToEnd());
    }

    private sealed class FakeBedrockRuntimeClient(string responseJson) : AmazonBedrockRuntimeClient(
        new AmazonBedrockRuntimeConfig { RegionEndpoint = RegionEndpoint.USEast2 })
    {
        public InvokeModelRequest? Request { get; private set; }

        public override Task<InvokeModelResponse> InvokeModelAsync(InvokeModelRequest request,
            CancellationToken cancellationToken = default)
        {
            Request = request;
            return Task.FromResult(new InvokeModelResponse
            {
                Body = new MemoryStream(Encoding.UTF8.GetBytes(responseJson))
            });
        }
    }
}
