using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Utils.HttpClientCache;

namespace Soenneker.Klaviyo.HttpClients.Tests;

public sealed class ClientConfigurationTests
{
    [Test]
    public async Task CachedClientAndNewProviderUseIndependentSettings(CancellationToken cancellationToken)
    {
        using var cache = new HttpClientCache();
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection().Build();

        await using var first = new KlaviyoOpenApiHttpClient(cache, config);
        var original = await first.Get(cancellationToken);
        if (original.BaseAddress != new Uri("https://a.klaviyo.com/"))
            throw new InvalidOperationException("Unexpected initial endpoint.");
        if (original.DefaultRequestHeaders.Accept.Single().MediaType != "application/vnd.api+json")
            throw new InvalidOperationException("Missing JSON accept header.");

        config["Klaviyo:ClientBaseUrl"] = "https://override.invalid/api///";
        if (!ReferenceEquals(original, await first.Get(cancellationToken)))
            throw new InvalidOperationException("The cached client changed.");

        await using var second = new KlaviyoOpenApiHttpClient(cache, config);
        var client = await second.Get(cancellationToken);
        if (ReferenceEquals(original, client) || client.BaseAddress != new Uri("https://override.invalid/api/"))
            throw new InvalidOperationException("New provider did not use the configured endpoint.");
        config["Klaviyo:ClientBaseUrl"] = "http://example.invalid/";
        try
        {
            _ = await second.Get(cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return;
        }

        throw new InvalidOperationException("A cached client bypassed URL validation.");
    }
}
