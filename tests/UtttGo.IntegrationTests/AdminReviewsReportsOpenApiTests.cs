using System.Net;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace UtttGo.IntegrationTests;

public sealed class AdminReviewsReportsOpenApiTests
{
    [Fact]
    public async Task OpenApiContainsModerationAndWeeklyReportContracts()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var response = await factory.CreateClient().GetAsync("/openapi/v1.json");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var paths = document.RootElement.GetProperty("paths");
        paths.TryGetProperty("/api/v1/admin/reviews/{reviewId}/moderation", out var moderation).Should().BeTrue();
        paths.TryGetProperty("/api/v1/admin/reports/weekly", out var report).Should().BeTrue();
        moderation.GetProperty("patch").GetProperty("responses").TryGetProperty("409", out _).Should().BeTrue();
        report.GetProperty("get").GetProperty("responses").TryGetProperty("200", out _).Should().BeTrue();
    }
}
