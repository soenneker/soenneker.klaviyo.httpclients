using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Soenneker.Dtos.HttpClientOptions;
using Soenneker.Klaviyo.HttpClients.Abstract;
using Soenneker.Utils.HttpClientCache.Abstract;

namespace Soenneker.Klaviyo.HttpClients;

public sealed class KlaviyoOpenApiHttpClient(IHttpClientCache httpClientCache, IConfiguration configuration) : IKlaviyoOpenApiHttpClient
{
    private static readonly Uri _defaultAddress = new("https://a.klaviyo.com/");
    private volatile Uri? _validatedAddress;
    private const string _cacheKeyPrefix = nameof(KlaviyoOpenApiHttpClient) + ":";
    private readonly string _httpClientCacheKey = string.Create(_cacheKeyPrefix.Length + 32, Guid.NewGuid(), static (buffer, id) =>
    {
        _cacheKeyPrefix.AsSpan().CopyTo(buffer);
        id.TryFormat(buffer[_cacheKeyPrefix.Length..], out _, "N");
    });

    public ValueTask<HttpClient> Get(CancellationToken cancellationToken = default)
    {
        string? configuredUrl = configuration["Klaviyo:ClientBaseUrl"];
        Uri? baseAddress = configuredUrl is null ? _defaultAddress : _validatedAddress;
        if (configuredUrl is not null && (baseAddress is null || baseAddress.OriginalString != configuredUrl))
        {
            if (!Uri.TryCreate(configuredUrl, UriKind.Absolute, out baseAddress) ||
                baseAddress.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(baseAddress.UserInfo) ||
                !string.IsNullOrEmpty(baseAddress.Query) || !string.IsNullOrEmpty(baseAddress.Fragment))
                throw new InvalidOperationException("Klaviyo:ClientBaseUrl must be an absolute HTTPS API base URL without credentials, query, or fragment.");

            _validatedAddress = baseAddress;
        }

        return httpClientCache.Get(_httpClientCacheKey, baseAddress!, static address => new HttpClientOptions
        {
            BaseAddress = ReferenceEquals(address, _defaultAddress) ? address : new Uri(address.AbsoluteUri.TrimEnd('/') + "/"),
            DefaultRequestHeaders = new Dictionary<string, string> { ["Accept"] = "application/vnd.api+json" }
        }, cancellationToken);
    }

    public void Dispose() => httpClientCache.RemoveSync(_httpClientCacheKey);

    public ValueTask DisposeAsync() => httpClientCache.Remove(_httpClientCacheKey);
}
