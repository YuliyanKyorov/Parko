using Microsoft.AspNetCore.Mvc;
using Parko.Models;
using Parko.Services;

namespace Parko.Controllers;

public class HomeController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return RedirectToAction("Index", "Dashboard", new { area = "Admin" });
        }

        return View(new LoginViewModel());
    }
}
