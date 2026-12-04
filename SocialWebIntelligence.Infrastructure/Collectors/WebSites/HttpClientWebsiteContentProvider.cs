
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

        public HttpClientWebsiteContentProvider(HttpClient httpClient)
        {
            _httpClient = httpClient;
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

            response.EnsureSuccessStatusCode();

            var html = await response.Content.ReadAsStringAsync(
                cancellationToken);

            var finalUrl = response.RequestMessage?.RequestUri?.ToString()
                           ?? uri.ToString();

            return new WebsitePageContent(
                html,
                (int)response.StatusCode,
                finalUrl);
        }
    }
}
