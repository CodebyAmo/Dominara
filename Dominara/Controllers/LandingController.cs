

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Dominara.Controllers
{
    // Controls which page visitors see when they open
    // the main Dominara website address.
    [AllowAnonymous]
    public class LandingController : Controller
    {
        // Handles requests to the website's root URL.
        // Example: https://your-dominara-website.com/
        [HttpGet("/")]
        public IActionResult Index()
        {
            // Show the New Campaign page first.
            // Visitors can view this page without logging in.
            return RedirectToAction("Index", "Play");
        }
    }
}
