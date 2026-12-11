using Microsoft.AspNetCore.Mvc;

namespace Demo.Controllers;

public class HomeController : Controller
{
    // GET: Home/Index (the catalog is the landing page now)
    public IActionResult Index()
    {
        return RedirectToAction("Index", "Catalog");
    }

    // GET: Home/Error/{code} (shown for 404, 403 and unhandled errors)
    [Route("/Home/Error/{code?}")]
    public IActionResult Error(int? code)
    {
        ViewBag.Message = code switch
        {
            404 => "Page not found.",
            403 => "Access denied.",
            _   => "Something went wrong.",
        };

        return View();
    }
}
