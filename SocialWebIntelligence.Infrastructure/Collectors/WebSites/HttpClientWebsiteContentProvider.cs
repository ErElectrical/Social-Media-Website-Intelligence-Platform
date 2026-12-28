
using Microsoft.Extensions.Logging;
using System;
using System.Diagnostics;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Net.Sockets;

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

            // Measure the complete operation, including downloading and decoding
            // the response body.
            var stopwatch = Stopwatch.StartNew();

            HttpResponseMessage response;

            try
            {
                response = await _httpClient.GetAsync(
                    uri,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken);
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                // HttpClient timeout normally surfaces as an OperationCanceledException
                // or TaskCanceledException when the caller did not cancel the request.
                stopwatch.Stop();

                _logger.LogWarning(
                    "HTTP collection timed out for host {Host} after {DurationMs} ms.",
                    uri.Host,
                    stopwatch.ElapsedMilliseconds);

                throw;
            }
            catch (HttpRequestException exception)
            {
                stopwatch.Stop();

                LogConnectionFailure(uri, exception, stopwatch.ElapsedMilliseconds);

                throw;
            }

            using (response)
            {
                var contentLength = response.Content.Headers.ContentLength;

                if (!response.IsSuccessStatusCode)
                {
                    stopwatch.Stop();

                    var finalHost = response.RequestMessage?.RequestUri?.Host
                                    ?? uri.Host;

                    var contentType =
                        response.Content.Headers.ContentType?.MediaType;

                    var retryAfter =
                        response.Headers.RetryAfter?.Delta?.ToString()
                        ?? response.Headers.RetryAfter?.Date?.ToString("O")
                        ?? "Not provided";

                    _logger.LogWarning(
                        "Website returned HTTP {StatusCode} ({Reason}). " +
                        "Requested host: {RequestedHost}. Final host: {FinalHost}. " +
                        "Content type: {ContentType}. Declared response size: {ContentLengthBytes} bytes. " +
                        "Retry-After: {RetryAfter}. Duration: {DurationMs} ms.",
                        (int)response.StatusCode,
                        response.ReasonPhrase,
                        uri.Host,
                        finalHost,
                        contentType,
                        contentLength,
                        retryAfter,
                        stopwatch.ElapsedMilliseconds);

                    // Preserve the HTTP status so the caller can classify
                    // access restrictions, rate limits, and other HTTP failures.
                    throw new HttpRequestException(
                        $"Website returned HTTP {(int)response.StatusCode}.",
                        null,
                        response.StatusCode);
                }

                string html;

                try
                {
                    html = await response.Content.ReadAsStringAsync(
                        cancellationToken);
                }
                catch (OperationCanceledException)
                    when (!cancellationToken.IsCancellationRequested)
                {
                    stopwatch.Stop();

                    _logger.LogWarning(
                        "Reading the HTTP response body timed out for host {Host} " +
                        "after {DurationMs} ms.",
                        uri.Host,
                        stopwatch.ElapsedMilliseconds);

                    throw;
                }
                catch (HttpRequestException exception)
                {
                    stopwatch.Stop();

                    LogConnectionFailure(uri, exception, stopwatch.ElapsedMilliseconds);

                    throw;
                }

                stopwatch.Stop();

                var finalUrl = response.RequestMessage?.RequestUri?.ToString()
                               ?? uri.ToString();

                // Content-Length is the server-declared response-body size in bytes.
                // html.Length is the decoded string length in characters.
                _logger.LogInformation(
                    "HTTP collection completed for host {Host}. " +
                    "Status: {StatusCode}. Duration: {DurationMs} ms. " +
                    "Declared response size: {ContentLengthBytes} bytes. " +
                    "Decoded HTML length: {HtmlCharacterCount} characters. " +
                    "Final URL: {FinalUrl}.",
                    uri.Host,
                    (int)response.StatusCode,
                    stopwatch.ElapsedMilliseconds,
                    contentLength,
                    html.Length,
                    finalUrl);

                return new WebsitePageContent(
                    html,
                    (int)response.StatusCode,
                    finalUrl);
            }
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


        /// <summary>
        /// Logs transport-level failures separately from HTTP responses such as
        /// 403 Forbidden or 429 Too Many Requests.
        /// </summary>
        private void LogConnectionFailure(
            Uri uri,
            HttpRequestException exception,
            long durationMs)
        {
            // SocketException provides more specific network failure information
            // when the underlying transport exposes it.
            var socketException = exception.InnerException as SocketException;

            _logger.LogWarning(
                exception,
                "HTTP collection failed for host {Host}. " +
                "Failure type: {FailureType}. Socket error: {SocketError}. " +
                "Duration: {DurationMs} ms.",
                uri.Host,
                exception.GetType().Name,
                socketException?.SocketErrorCode.ToString() ?? "Not available",
                durationMs);
        }
    }
}
