using FluentAssertions;
using UTTTGO.Api.Shared.Moderation;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class TextModerationNormalizerTests
{
    [Theory]
    [InlineData("p3nd3j0", "pendejo")]
    [InlineData("P.E.N.D.E.J.O", "pendejo")]
    [InlineData("pèndëjo", "pendejo")]
    [InlineData("ch1nga", "chinga")]
    [InlineData("m13rd@", "mierda")]
    public void NormalizesLeetspeakSeparatorsAndAccents(string evasion, string expected)
    {
        TextModerationNormalizer.Normalize(evasion).Should().Be(expected);
    }

    [Theory]
    [InlineData("Pollo al horno")]
    [InlineData("Huevos rancheros")]
    [InlineData("Chile relleno")]
    [InlineData("Chorizo con papas")]
    [InlineData("Tacos de lengua")]
    [InlineData("Quesadillas de flor de calabaza")]
    public void LegitimateMexicanFoodNamesProduceNoDistinctVariantToBlock(string food)
    {
        // Food names contain no evasion, so only the original text is checked (no extra call).
        TextModerationNormalizer.Variants(food).Should().HaveCount(1);
    }

    [Fact]
    public void VariantsKeepOriginalAndAddNormalizedOnlyWhenDifferent()
    {
        TextModerationNormalizer.Variants("p3nd3j0").Should().Equal("p3nd3j0", "pendejo");
    }

    [Fact]
    public void NormalizationDoesNotAlterStoredText()
    {
        var original = "Tacos de 3 quesos";

        TextModerationNormalizer.Variants(original)[0].Should().Be(original);
    }
}

public sealed class TextModerationServiceTests
{
    [Fact]
    public async Task ApprovesFoodNamesAndIngredientsWhenGuardrailDoesNotIntervene()
    {
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync(
            [new("name", "Pollo al horno"), new("ingredients[0]", "Chile guajillo"),
             new("ingredients[1]", "Tacos de lengua"), new("description", "Huevos y chorizo")],
            GuardrailSource.Input, CancellationToken.None);

        result.Outcome.Should().Be(TextModerationOutcome.Approved);
        result.RejectedFields.Should().BeEmpty();
    }

    [Fact]
    public async Task RejectsTheExactFieldAndIngredientIndexThatContainBlockedText()
    {
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync(
            [new("name", "Tacos de pollo"), new("ingredients[0]", "Queso"),
             new("ingredients[1]", "p3nd3j0")],
            GuardrailSource.Input, CancellationToken.None);

        result.Outcome.Should().Be(TextModerationOutcome.Rejected);
        result.RejectedFields.Should().ContainSingle()
            .Which.Field.Should().Be("ingredients[1]");
        result.RejectedFields[0].Message.Should().Contain("ingrediente");
    }

    [Fact]
    public async Task ReportsEveryRejectedFieldSoTheClientCanHighlightAll()
    {
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync(
            [new("name", "pendejo"), new("description", "Rico, pendejo")],
            GuardrailSource.Input, CancellationToken.None);

        result.RejectedFields.Select(item => item.Field).Should().Equal("name", "description");
    }

    [Fact]
    public async Task FailsClosedWhenGuardrailCannotBeReached()
    {
        var guardrail = new GuardrailClientDouble { Unavailable = true };
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync([new("name", "Pollo")], GuardrailSource.Input,
            CancellationToken.None);

        result.Outcome.Should().Be(TextModerationOutcome.Unavailable);
        result.RejectedFields.Should().BeEmpty();
    }

    [Fact]
    public async Task OutputSourceIsSentAsOutputAndMapsGeneratedDescriptionField()
    {
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync([new("generatedDescription", "Eres un pendejo")],
            GuardrailSource.Output, CancellationToken.None);

        result.RejectedFields.Should().ContainSingle()
            .Which.Field.Should().Be("generatedDescription");
        guardrail.Calls.Should().OnlyContain(call => call.Source == GuardrailSource.Output);
    }

    [Fact]
    public async Task SkipsBlankInputsWithoutCallingGuardrail()
    {
        var guardrail = new GuardrailClientDouble();
        var service = new TextModerationService(guardrail);

        var result = await service.ModerateAsync([new("description", "   ")], GuardrailSource.Input,
            CancellationToken.None);

        result.Outcome.Should().Be(TextModerationOutcome.Approved);
        guardrail.Calls.Should().BeEmpty();
    }

    [Fact]
    public async Task EvasionIsCheckedInNormalizedFormWhileOriginalIsStillChecked()
    {
        var guardrail = new GuardrailClientDouble { BlockedTerms = ["pendejo"] };
        var service = new TextModerationService(guardrail);

        await service.ModerateAsync([new("name", "p3nd3j0")], GuardrailSource.Input, CancellationToken.None);

        guardrail.Calls.Select(call => call.Text).Should().Equal("p3nd3j0", "pendejo");
    }

    [Fact]
    public void RejectionMessagesAreSpanishAndNameTheField()
    {
        RejectionMessages.For("name").Should().Contain("nombre");
        RejectionMessages.For("storeName").Should().Contain("establecimiento");
        RejectionMessages.For("ingredients[3]").Should().Contain("ingrediente");
    }
}
