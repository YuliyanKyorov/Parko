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
public class SearchController : Controller
{
    private readonly ParkoDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public SearchController(ParkoDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search = null, string category = "All")
    {
        var term = search?.Trim() ?? "";
        var model = new AdminSearchViewModel
        {
            Search = term,
            Category = IsValidCategory(category) ? category : "All"
        };

        if (term.Length == 0)
        {
            return View(model);
        }

        var plate = ParkingService.NormalizePlate(term);

        if (model.Category is "All" or "Users")
        {
            model.Users = await _userManager.Users
                .AsNoTracking()
                .Where(user =>
                    (user.UserName != null && user.UserName.Contains(term)) ||
                    (user.Email != null && user.Email.Contains(term)))
                .OrderBy(user => user.UserName)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .Select(user => new RegisteredUserViewModel
                {
                    Id = user.Id,
                    UserName = user.UserName ?? "",
                    Email = user.Email
                })
                .ToListAsync();
        }

        if (model.Category is "All" or "Cars")
        {
            model.Cars = await _db.Cars
                .AsNoTracking()
                .Include(car => car.Owner)
                .Include(car => car.ParkingSpace)
                .Where(car =>
                    car.Vehicle.Contains(plate.Length > 0 ? plate : term) ||
                    car.Model.Contains(term) ||
                    (car.Owner != null &&
                        ((car.Owner.UserName != null && car.Owner.UserName.Contains(term)) ||
                         (car.Owner.Email != null && car.Owner.Email.Contains(term)))))
                .OrderByDescending(car => car.EntryTime)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .ToListAsync();
        }

        if (model.Category is "All" or "ParkingSpaces")
        {
            IQueryable<ParkingSpace> spaces = _db.ParkingSpaces
                .AsNoTracking()
                .Include(space => space.Cars)
                    .ThenInclude(car => car.Owner);

            if (int.TryParse(term, out var spaceId))
            {
                spaces = spaces.Where(space => space.Id == spaceId);
            }
            else
            {
                spaces = spaces.Where(space =>
                    space.Cars.Any(car =>
                        car.ReleaseTime == null &&
                        (car.Vehicle.Contains(plate.Length > 0 ? plate : term) ||
                         car.Model.Contains(term))));
            }

            model.ParkingSpaces = await spaces
                .OrderBy(space => space.Id)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .ToListAsync();
        }

        if (model.Category is "All" or "Clients")
        {
            model.Clients = await _db.Clients
                .AsNoTracking()
                .Include(client => client.VipPoint)
                .Include(client => client.VipCarRecords)
                .Where(client =>
                    (client.FirstName + " " + client.LastName).Contains(term) ||
                    client.Phone.Contains(term) ||
                    client.Email.Contains(term) ||
                    client.Address.Contains(term) ||
                    client.City.Contains(term) ||
                    client.Country.Contains(term))
                .OrderBy(client => client.LastName)
                .ThenBy(client => client.FirstName)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .ToListAsync();
        }

        if (model.Category is "All" or "Payments")
        {
            model.Payments = await _db.CashRegisterPayments
                .AsNoTracking()
                .Include(payment => payment.CashRegisterShift)
                .Where(payment =>
                    payment.Vehicle.Contains(plate.Length > 0 ? plate : term) ||
                    payment.Model.Contains(term) ||
                    (payment.UserName != null && payment.UserName.Contains(term)) ||
                    payment.PaymentMethod.Contains(term))
                .OrderByDescending(payment => payment.PaidAt)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .ToListAsync();
        }

        if (model.Category is "All" or "VIP")
        {
            model.VipCarRecords = await _db.VipCarRecords
                .AsNoTracking()
                .Include(vipCar => vipCar.Client)!
                    .ThenInclude(client => client!.VipPoint)
                .Where(vipCar =>
                    vipCar.Vehicle.Contains(plate.Length > 0 ? plate : term) ||
                    vipCar.Model.Contains(term) ||
                    vipCar.Color.Contains(term) ||
                    vipCar.Client != null &&
                        ((vipCar.Client.FirstName + " " + vipCar.Client.LastName).Contains(term) ||
                         vipCar.Client.Phone.Contains(term) ||
                         vipCar.Client.Email.Contains(term)))
                .OrderBy(vipCar => vipCar.Vehicle)
                .Take(AdminSearchViewModel.MaximumResultsPerCategory)
                .ToListAsync();
        }

        return View(model);
    }

    private static bool IsValidCategory(string category)
    {
        return category is "All" or "Users" or "Cars" or "ParkingSpaces"
            or "Clients" or "Payments" or "VIP";
    }
}
