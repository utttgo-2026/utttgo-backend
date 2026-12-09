using Microsoft.AspNetCore.Hosting;
using UTTTGO.Api.Shared.Moderation;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using UTTTGO.Api.Modules.Catalog.Infrastructure;
using UTTTGO.Api.Modules.Identity.Infrastructure;
using UTTTGO.Api.Modules.Orders.Infrastructure;
using UTTTGO.Api.Modules.Sellers.Infrastructure;
using UTTTGO.Api.Shared.Infrastructure;

namespace UtttGo.IntegrationTests;

// Existing tests use local doubles, not the configured development Mongo connection.
public sealed class WebApplicationFactory<T> : Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<T>
    where T : class
{
    private readonly Action<IWebHostBuilder>? configure;

    public WebApplicationFactory() { }

    private WebApplicationFactory(Action<IWebHostBuilder> configure) => this.configure = configure;

    public new WebApplicationFactory<T> WithWebHostBuilder(Action<IWebHostBuilder> configuration) =>
        new(builder =>
        {
            configure?.Invoke(builder);
            configuration(builder);
        });

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        configure?.Invoke(builder);
        builder.ConfigureTestServices(services =>
        {
            // Never call AWS in tests: production guardrail is swapped for a stub unless a test already set one.
            foreach (var production in services.Where(descriptor =>
                descriptor.ServiceType == typeof(IGuardrailClient) &&
                descriptor.ImplementationType == typeof(UTTTGO.Api.Shared.Moderation.BedrockGuardrailClient)).ToArray())
                services.Remove(production);
            if (!services.Any(descriptor => descriptor.ServiceType == typeof(IGuardrailClient)))
                services.AddSingleton<IGuardrailClient>(new GuardrailStub());
            foreach (var entry in services.Where(descriptor =>
                descriptor.ImplementationType == typeof(IdentityMongoIndexes) ||
                descriptor.ImplementationType == typeof(SellersMongoIndexes) ||
                descriptor.ImplementationType == typeof(CatalogMongoIndexes) ||
                descriptor.ImplementationType == typeof(CatalogSeedHostedService) ||
                descriptor.ImplementationType == typeof(OrdersMongoIndexes) ||
                descriptor.ImplementationType == typeof(MongoIndexStartupCheck)).ToArray())
                services.Remove(entry);
        });
    }
}
