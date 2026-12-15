using Microsoft.AspNetCore.Mvc;

namespace SocialWebIntelligence.Web.Controllers
{
    public class SocialMediaController : Controller
    {
        public IActionResult Index()
        {
            ViewData["ModuleName"] = "Social Media Intelligence";

            return View();
        }
    }
}