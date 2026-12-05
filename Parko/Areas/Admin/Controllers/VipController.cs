using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Parko.Data;
using Parko.Models;
using Parko.Services;

namespace Parko.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = IdentitySeeder.AdministratorRole)]
public class VipController : Controller
{
    private const int PageSize = 10;

    private readonly ParkoDbContext _db;
    private readonly ParkingService _parking;

    public VipController(
        ParkoDbContext db,
        ParkingService parking)
    {
        _db = db;
        _parking = parking;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search = null, int pageNumber = 1)
    {
        await _parking.ResetPointsAsync();

        // The alert covers every client, not only those on the current page.
        var lowPointClients = await _db.Clients
            .Include(client => client.VipPoint)
            .Where(client => client.VipPoint != null && client.VipPoint.LowPointsAlertPending)
            .ToListAsync();
        if (lowPointClients.Count > 0)
        {
            TempData["LowPointsAlert"] = $"Remaining 3 VIP points: {string.Join(", ", lowPointClients.Select(client => $"{client.FirstName} {client.LastName}"))}.";
            foreach (var client in lowPointClients)
            {
                client.VipPoint!.LowPointsAlertPending = false;
            }
            await _db.SaveChangesAsync();
        }

        IQueryable<Client> clients = _db.Clients
            .Include(client => client.VipPoint)
            .Include(client => client.VipCarRecords);

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            var plate = ParkingService.NormalizePlate(term);
            clients = clients.Where(client =>
                (client.FirstName + " " + client.LastName).Contains(term) ||
                client.Phone.Contains(term) ||
                client.Email.Contains(term) ||
                (plate != "" && client.VipCarRecords.Any(car => car.Vehicle.Contains(plate))));
        }

        var ordered = clients
            .OrderBy(client => client.LastName)
            .ThenBy(client => client.FirstName)
            .ThenBy(client => client.Id);

        return View(await PagedList<Client>.CreateAsync(ordered, pageNumber, PageSize));
    }

    [HttpGet]
    public IActionResult Create() => View(new VipCreateViewModel());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VipCreateViewModel input)
    {
        var plate = ParkingService.NormalizePlate(input.Vehicle);
        if (!ParkingService.IsValidPlate(plate))
        {
            ModelState.AddModelError(nameof(input.Vehicle), "Enter a valid license plate.");
        }

        await AddDuplicatePlateErrorAsync(plate, nameof(input.Vehicle));

        if (input.Year > DateTime.Now.Year + 1)
        {
            ModelState.AddModelError(nameof(input.Year), "The year is in the future.");
        }

        if (!ModelState.IsValid)
        {
            return View(input);
        }

        var client = new Client
        {
            FirstName = input.FirstName.Trim(),
            LastName = input.LastName.Trim(),
            Address = input.Address.Trim(),
            City = input.City.Trim(),
            Country = input.Country.Trim(),
            Phone = input.Phone.Trim(),
            Email = input.Email.Trim(),
            VipPoint = new VipPoint()
        };

        client.VipCarRecords.Add(new VipCarRecord
        {
            Vehicle = plate,
            Model = ParkingService.NormalizeVehicleModel(input.Model),
            Color = input.Color.Trim(),
            Year = input.Year
        });

        _db.Clients.Add(client);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            if (!await _db.VipCarRecords.AnyAsync(vipCar => vipCar.Vehicle == plate))
            {
                throw;
            }

            ModelState.AddModelError(nameof(input.Vehicle), "The number is already in the VIP database.");
            return View(input);
        }

        TempData["Ok"] = "VIP client created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditClient(int id)
    {
        var client = await _db.Clients
            .Include(existingClient => existingClient.VipPoint)
            .FirstOrDefaultAsync(existingClient => existingClient.Id == id);
        if (client == null)
        {
            return NotFound();
        }

        return View(new VipClientEditViewModel
        {
            Id = client.Id,
            FirstName = client.FirstName,
            LastName = client.LastName,
            Address = client.Address,
            City = client.City,
            Country = client.Country,
            Phone = client.Phone,
            Email = client.Email,
            Plan = client.VipPoint?.Plan ?? VipSubscriptionPlan.Vip40,
            CurrentMonthlyPoints = client.VipPoint?.Points ?? (int)VipSubscriptionPlan.Vip40,
            CurrentAddedPoints = client.VipPoint?.AddedPoints ?? 0
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditClient(VipClientEditViewModel input)
    {
        var client = await _db.Clients
            .Include(existingClient => existingClient.VipPoint)
            .FirstOrDefaultAsync(existingClient => existingClient.Id == input.Id);
        if (client == null)
        {
            return NotFound();
        }

        if (client.VipPoint != null && input.AdditionalPointsToAdd > int.MaxValue - client.VipPoint.AddedPoints)
        {
            ModelState.AddModelError(nameof(input.AdditionalPointsToAdd), "The added points total is too large.");
        }

        if (!ModelState.IsValid)
        {
            input.CurrentMonthlyPoints = client.VipPoint?.Points ?? (int)input.Plan;
            input.CurrentAddedPoints = client.VipPoint?.AddedPoints ?? 0;
            return View(input);
        }

        client.FirstName = input.FirstName.Trim();
        client.LastName = input.LastName.Trim();
        client.Address = input.Address.Trim();
        client.City = input.City.Trim();
        client.Country = input.Country.Trim();
        client.Phone = input.Phone.Trim();
        client.Email = input.Email.Trim();

        if (client.VipPoint == null)
        {
            client.VipPoint = new VipPoint
            {
                Plan = input.Plan,
                Points = (int)input.Plan,
                AddedPoints = input.AdditionalPointsToAdd,
                LastReset = DateTime.Now
            };
        }
        else
        {
            if (client.VipPoint.Plan != input.Plan)
            {
                client.VipPoint.Plan = input.Plan;
                client.VipPoint.Points = (int)input.Plan;
                client.VipPoint.LastReset = DateTime.Now;
                client.VipPoint.LowPointsAlertPending = false;
                client.VipPoint.LowPointsAlertSent = false;
            }

            client.VipPoint.AddedPoints += input.AdditionalPointsToAdd;
        }

        await _db.SaveChangesAsync();
        TempData["Ok"] = input.AdditionalPointsToAdd > 0
            ? $"VIP client updated and {input.AdditionalPointsToAdd} permanent points added."
            : "VIP client and subscription plan updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteClient(int id)
    {
        var client = await _db.Clients.FindAsync(id);
        if (client == null)
        {
            TempData["Err"] = "VIP client not found.";
            return RedirectToAction(nameof(Index));
        }

        _db.Clients.Remove(client);
        await _db.SaveChangesAsync();
        TempData["Ok"] = "VIP client and its VIP data deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> CreateCar(int clientId)
    {
        if (!await _db.Clients.AnyAsync(client => client.Id == clientId))
        {
            return NotFound();
        }

        return View("Car", new VipCarRecordEditViewModel { ClientId = clientId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateCar(VipCarRecordEditViewModel input)
    {
        await ValidateVipCarAsync(input);
        if (!ModelState.IsValid)
        {
            return View("Car", input);
        }

        _db.VipCarRecords.Add(new VipCarRecord
        {
            ClientId = input.ClientId,
            Vehicle = ParkingService.NormalizePlate(input.Vehicle),
            Model = ParkingService.NormalizeVehicleModel(input.Model),
            Color = input.Color.Trim(),
            Year = input.Year
        });

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var plate = ParkingService.NormalizePlate(input.Vehicle);
            if (!await _db.VipCarRecords.AnyAsync(vipCar => vipCar.Vehicle == plate))
            {
                throw;
            }

            ModelState.AddModelError(nameof(input.Vehicle), "The number is already in the VIP database.");
            return View("Car", input);
        }

        TempData["Ok"] = "VIP vehicle added.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> EditCar(int id)
    {
        var vipCar = await _db.VipCarRecords.FindAsync(id);
        if (vipCar == null)
        {
            return NotFound();
        }

        return View("Car", new VipCarRecordEditViewModel
        {
            Id = vipCar.Id,
            ClientId = vipCar.ClientId,
            Vehicle = vipCar.Vehicle,
            Model = vipCar.Model,
            Color = vipCar.Color,
            Year = vipCar.Year
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCar(VipCarRecordEditViewModel input)
    {
        var vipCar = await _db.VipCarRecords.FindAsync(input.Id);
        if (vipCar == null)
        {
            return NotFound();
        }

        input.ClientId = vipCar.ClientId;
        await ValidateVipCarAsync(input, vipCar.Id);
        if (!ModelState.IsValid)
        {
            return View("Car", input);
        }

        vipCar.Vehicle = ParkingService.NormalizePlate(input.Vehicle);
        vipCar.Model = ParkingService.NormalizeVehicleModel(input.Model);
        vipCar.Color = input.Color.Trim();
        vipCar.Year = input.Year;

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            var plate = ParkingService.NormalizePlate(input.Vehicle);
            if (!await _db.VipCarRecords.AnyAsync(existingCar =>
                existingCar.Vehicle == plate && existingCar.Id != vipCar.Id))
            {
                throw;
            }

            ModelState.AddModelError(nameof(input.Vehicle), "The number is already in the VIP database.");
            return View("Car", input);
        }

        TempData["Ok"] = "VIP vehicle details updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCar(int id)
    {
        var vipCar = await _db.VipCarRecords.FindAsync(id);
        if (vipCar == null)
        {
            TempData["Err"] = "VIP vehicle not found.";
            return RedirectToAction(nameof(Index));
        }

        _db.VipCarRecords.Remove(vipCar);
        await _db.SaveChangesAsync();
        TempData["Ok"] = "VIP vehicle deleted.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePoints(int clientId)
    {
        var vipPoints = await _db.VipPoints
            .FirstOrDefaultAsync(points => points.ClientId == clientId);
        if (vipPoints == null)
        {
            TempData["Err"] = "VIP points not found.";
            return RedirectToAction(nameof(Index));
        }

        vipPoints.AddedPoints = 0;
        await _db.SaveChangesAsync();
        TempData["Ok"] = "Permanent VIP Adding points deleted. The monthly subscription balance was kept.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateVipCarAsync(VipCarRecordEditViewModel input, int? currentId = null)
    {
        if (!await _db.Clients.AnyAsync(client => client.Id == input.ClientId))
        {
            ModelState.AddModelError(nameof(input.ClientId), "Select an existing VIP client.");
        }

        var plate = ParkingService.NormalizePlate(input.Vehicle);
        if (!ParkingService.IsValidPlate(plate))
        {
            ModelState.AddModelError(nameof(input.Vehicle), "Enter a valid license plate.");
        }

        if (await _db.VipCarRecords.AnyAsync(vipCar =>
            vipCar.Vehicle == plate && vipCar.Id != currentId))
        {
            ModelState.AddModelError(nameof(input.Vehicle), "The number is already in the VIP database.");
        }

        if (input.Year > DateTime.Now.Year + 1)
        {
            ModelState.AddModelError(nameof(input.Year), "The year is in the future.");
        }
    }

    private async Task AddDuplicatePlateErrorAsync(string plate, string fieldName)
    {
        if (await _db.VipCarRecords.AnyAsync(vipCar => vipCar.Vehicle == plate))
        {
            ModelState.AddModelError(fieldName, "The number is already in the VIP database.");
        }
    }
}
