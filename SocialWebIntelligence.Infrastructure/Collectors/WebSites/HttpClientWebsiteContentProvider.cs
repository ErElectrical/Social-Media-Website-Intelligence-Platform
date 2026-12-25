
using Microsoft.Extensions.Logging;
using System;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites
{
    public sealed class HttpClientWebsiteContentProvider
        : IWebsiteContentProvider
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<HttpClientWebsiteContentProvider> _logger;

        /// <summary>
        /// Initializes the provider with a managed HTTP client and logger.
        /// </summary>
        public HttpClientWebsiteContentProvider(
            HttpClient httpClient,
            ILogger<HttpClientWebsiteContentProvider> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
        }

        public async Task<WebsitePageContent> GetPageAsync(
            string url,
            CancellationToken cancellationToken = default)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
                (uri.Scheme != Uri.UriSchemeHttp &&
                 uri.Scheme != Uri.UriSchemeHttps))
            {
                throw new ArgumentException(
                    "A valid HTTP or HTTPS URL is required.",
                    nameof(url));
            }

            using var response = await _httpClient.GetAsync(
                uri,
                HttpCompletionOption.ResponseHeadersRead,
                cancellationToken);

            //response.EnsureSuccessStatusCode();

            // Inspect unsuccessful responses before throwing an exception.
            // This helps identify whether the restriction comes from a CDN,
            // reverse proxy, authentication layer or the target application.
            // Inspect unsuccessful responses before reporting an extraction failure.
            //if (!response.IsSuccessStatusCode)
            //{
            //    // Capture a limited response preview instead of loading the entire
            //    // error response into memory.
            //    var errorBody = await ReadResponsePreviewAsync(
            //        response.Content,
            //        1000,
            //        cancellationToken);

            //    Console.WriteLine("========== WEBSITE RESPONSE ==========");
            //    Console.WriteLine($"Status: {(int)response.StatusCode}");
            //    Console.WriteLine($"Reason: {response.ReasonPhrase}");
            //    Console.WriteLine($"Requested URL: {uri}");
            //    Console.WriteLine(
            //        $"Final URL: {response.RequestMessage?.RequestUri}");

            //    // Log general HTTP response headers.
            //    foreach (var header in response.Headers)
            //    {
            //        Console.WriteLine(
            //            $"{header.Key}: {string.Join(", ", header.Value)}");
            //    }

            //    // Log content-specific headers separately.
            //    foreach (var header in response.Content.Headers)
            //    {
            //        Console.WriteLine(
            //            $"{header.Key}: {string.Join(", ", header.Value)}");
            //    }

            //    Console.WriteLine("Response body preview:");
            //    Console.WriteLine(errorBody);

            //    Console.WriteLine("======================================");

            //    throw new HttpRequestException(
            //        $"Website returned HTTP {(int)response.StatusCode}.",
            //        null,
            //        response.StatusCode);
            //}

            if (!response.IsSuccessStatusCode)
            {
                // Record useful HTTP diagnostics without logging complete URLs,
                // cookies, authorization headers or potentially sensitive page content.
                var requestedHost = uri.Host;

                var finalHost = response.RequestMessage?.RequestUri?.Host
                                ?? requestedHost;

                var contentType = response.Content.Headers.ContentType?.MediaType;

                var retryAfter = response.Headers.RetryAfter?.Delta?.ToString()
                                 ?? response.Headers.RetryAfter?.Date?.ToString("O")
                                 ?? "Not provided";

                _logger.LogWarning(
                    "Website returned HTTP {StatusCode} ({Reason}). " +
                    "Requested host: {RequestedHost}. Final host: {FinalHost}. " +
                    "Content type: {ContentType}. Retry-After: {RetryAfter}.",
                    (int)response.StatusCode,
                    response.ReasonPhrase,
                    requestedHost,
                    finalHost,
                    contentType,
                    retryAfter);

                throw new HttpRequestException(
                    $"Website returned HTTP {(int)response.StatusCode}.",
                    null,
                    response.StatusCode);
            }

            var html = await response.Content.ReadAsStringAsync(
                cancellationToken);

            var finalUrl = response.RequestMessage?.RequestUri?.ToString()
                           ?? uri.ToString();

            return new WebsitePageContent(
                html,
                (int)response.StatusCode,
                finalUrl);
        }

        /// <summary>
        /// Reads a limited preview of an HTTP response body.
        /// Prevents large error pages from being loaded entirely into memory
        /// when only a small diagnostic sample is required.
        /// </summary>
        private static async Task<string> ReadResponsePreviewAsync(
            HttpContent content,
            int maxCharacters,
            CancellationToken cancellationToken)
        {
            await using var stream = await content.ReadAsStreamAsync(
                cancellationToken);

            using var reader = new System.IO.StreamReader(stream);

            var buffer = new char[maxCharacters];

            var charactersRead = await reader.ReadBlockAsync(
                buffer.AsMemory(),
                cancellationToken);

            return new string(buffer, 0, charactersRead);
        }
    }
}
