using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Parko.Data;
using Parko.Models;
using Parko.Services;

namespace Parko.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = IdentitySeeder.AdministratorRole)]
public class DashboardController : Controller
{
    private readonly ParkoDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ParkoDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var model = new AdminDashboardViewModel
        {
            RegisteredUserCount = await _userManager.Users.CountAsync(),
            CarCount = await _db.Cars.CountAsync(),
            OccupiedSpaceCount = await _db.Cars.CountAsync(car => car.ReleaseTime == null),
            ClientCount = await _db.Clients.CountAsync(),
            PaymentCount = await _db.CashRegisterPayments.CountAsync(),
            VipClientCount = await _db.Clients.CountAsync(client => client.VipPoint != null)
        };

        return View(model);
    }
}
