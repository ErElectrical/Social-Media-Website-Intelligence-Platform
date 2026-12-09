using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SocialWebIntelligence.Core.DTOs
{
    public class NewsInformation
    {
        // Main headline of the news article.
        public string? Title { get; set; }

        // Original publication date as displayed or provided by the website.
        // Keeping the raw value initially avoids incorrect timezone assumptions.
        public string? PublishedDate { get; set; }

        // Author or journalist responsible for the article.
        public string? Author { get; set; }

        // Short summary or description of the article.
        public string? Description { get; set; }

        // Main textual content of the article.
        public string? Content { get; set; }

        // URL of the article's featured image, when available.
        public string? FeaturedImageUrl { get; set; }
    }
}
