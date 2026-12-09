
using System.Threading;
using System.Threading.Tasks;

namespace SocialWebIntelligence.Infrastructure.Collectors.Websites
{
    public interface IWebsiteContentProvider
    {
        Task<WebsitePageContent> GetPageAsync(
            string url,
            CancellationToken cancellationToken = default);
    }

    public  sealed class WebsitePageContent
    {
        public string Html { get; }
        public int StatusCode { get; }
        public string FinalUrl { get; }

        public WebsitePageContent(
            string html,
            int statusCode,
            string finalUrl)
        {
            Html = html;
            StatusCode = statusCode;
            FinalUrl = finalUrl;
        }
    }
}
