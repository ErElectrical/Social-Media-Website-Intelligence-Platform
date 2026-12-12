using Microsoft.AspNetCore.Mvc;

namespace SocialWebIntelligence.Web.Controllers
{
    public class SocialMediaController : Controller
    {
        public IActionResult Index()
        {
            ViewData["Title"] = "Social Media Intelligence";

            return View();
        }
    }
}