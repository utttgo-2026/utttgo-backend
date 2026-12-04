using FluentAssertions;
using UTTTGO.Api.Modules.Identity.Application;
using Xunit;

namespace UtttGo.UnitTests;

public sealed class EmailNormalizerTests
{
    [Fact]
    public void NormalizesWhitespaceAndCaseUsingInvariantRules()
    {
        EmailNormalizer.Normalize("  User@UTTT.EDU.MX ").Should().Be("user@uttt.edu.mx");
    }
}
