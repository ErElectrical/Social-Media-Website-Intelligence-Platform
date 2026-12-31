using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SocialWebIntelligence.Core.DTOs
{
    /// <summary>
    /// Contains the information captured from a browser-rendered page.
    ///
    /// PURPOSE:
    /// Keeps browser inspection results separate from YouTube database
    /// entities. Later extraction services can convert this result into
    /// channel and video models.
    /// </summary>
    public  class YouTubeBrowserPageResult
    {
        /// <summary>
        /// The final URL after any page redirects.
        /// </summary>
        public string FinalUrl { get; init; } = string.Empty;

        /// <summary>
        /// The title reported by the browser.
        /// </summary>
        public string PageTitle { get; init; } = string.Empty;

        /// <summary>
        /// Visible text from the rendered page body.
        /// </summary>
        public string VisibleText { get; init; } = string.Empty;

        /// <summary>
        /// HTML after the browser has rendered the page.
        /// </summary>
        public string Html { get; init; } = string.Empty;

        /// <summary>
        /// HTTP status returned by the main page navigation.
        /// </summary>
        public int StatusCode { get; init; }
    }
}
