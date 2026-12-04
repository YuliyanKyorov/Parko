using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Parko.Data;
using Parko.Models;
using Parko.Services;
namespace Parko.Controllers;

[Authorize]
public class ParkingController : Controller
{
    private readonly ParkoDbContext _db;
    private readonly ParkingService _parking;

    public ParkingController(ParkoDbContext db, ParkingService parking)
    {
        _db = db;
        _parking = parking;
    }

    public async Task<IActionResult> Index()
    {
        var isAdmin = User.IsInRole(IdentitySeeder.AdministratorRole);
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        var parkingSpaces = await _db.ParkingSpaces
            .OrderBy(space => space.Id)
            .Select(space => space.Id)
            .ToListAsync();

        var occupiedSpaces = await _db.Cars
            .Where(car => car.ReleaseTime == null)
            .Select(car => car.ParkingSpaceId)
            .Distinct()
            .ToListAsync();

        var vipOccupiedSpaces = await _db.Cars
            .Where(car => car.ReleaseTime == null && car.IsVip)
            .Select(car => car.ParkingSpaceId)
            .Distinct()
            .ToListAsync();

        var activeCars = isAdmin
            ? await _db.Cars
                .Where(car => car.ReleaseTime == null)
                .ToDictionaryAsync(car => car.ParkingSpaceId)
            : new Dictionary<int, Car>();

        var myCars = new List<Car>();
        if (!isAdmin && !string.IsNullOrWhiteSpace(userId))
        {
            var myActiveCars = await _db.Cars
                .Where(car => car.OwnerUserId == userId && car.ReleaseTime == null)
                .OrderByDescending(car => car.EntryTime)
                .ThenByDescending(car => car.Id)
                .ToListAsync();
            var myCompletedCars = await _db.Cars
                .Where(car => car.OwnerUserId == userId && car.ReleaseTime != null)
                .OrderByDescending(car => car.ReleaseTime)
                .ThenByDescending(car => car.Id)
                .Take(ParkingService.MaximumCompletedHistoryRecords)
                .ToListAsync();

            myCars = myActiveCars
                .Concat(myCompletedCars)
                .OrderByDescending(car => car.EntryTime)
                .ThenByDescending(car => car.Id)
                .ToList();
        }

        return View(new ParkingDashboardViewModel
        {
            ParkingSpaces = parkingSpaces,
            AvailableSpaces = parkingSpaces.Except(occupiedSpaces).ToList(),
            OccupiedSpaces = occupiedSpaces,
            VipOccupiedSpaces = vipOccupiedSpaces,
            SpaceMap = new ParkingSpaceMapViewModel
            {
                IsInteractive = true,
                ShowVehicleDetails = isAdmin,
                Spaces = parkingSpaces.Select(spaceId => new ParkingSpaceStatusViewModel
                {
                    Id = spaceId,
                    IsOccupied = occupiedSpaces.Contains(spaceId),
                    IsVip = vipOccupiedSpaces.Contains(spaceId),
                    Vehicle = activeCars.TryGetValue(spaceId, out var activeCar) ? activeCar.Vehicle : null,
                    Model = activeCars.TryGetValue(spaceId, out activeCar) ? activeCar.Model : null
                }).ToList()
            },
            MyCars = myCars,
            IsAdmin = isAdmin
        });
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    public async Task<IActionResult> Board()
    {
        var activeCars = await _db.Cars
            .Include(car => car.Owner)
            .Where(car => car.ReleaseTime == null)
            .ToListAsync();
        var recentReleasedCars = await _db.Cars
            .Include(car => car.Owner)
            .Where(car => car.ReleaseTime != null)
            .OrderByDescending(car => car.Id)
            .Take(50)
            .ToListAsync();

        var spaces = await _db.ParkingSpaces
            .Include(space => space.Cars.Where(car => car.ReleaseTime == null))
            .OrderBy(space => space.Id)
            .ToListAsync();
        var cashRegisterShift = await _parking.GetOpenCashRegisterShiftAsync();

        return PartialView("_Board", new ParkingBoardViewModel
        {
            SpaceMap = new ParkingSpaceMapViewModel
            {
                ShowVehicleDetails = true,
                Spaces = spaces.Select(space => new ParkingSpaceStatusViewModel
                {
                    Id = space.Id,
                    IsOccupied = space.Current != null,
                    IsVip = space.Current?.IsVip == true,
                    Vehicle = space.Current?.Vehicle,
                    Model = space.Current?.Model
                }).ToList()
            },
            Cars = activeCars.Concat(recentReleasedCars).OrderByDescending(car => car.Id).ToList(),
            CashRegisterShift = cashRegisterShift
        });
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpGet]
    public async Task<IActionResult> CashReport(int? id)
    {
        CashRegisterShift? shift;
        if (id.HasValue)
        {
            shift = await _db.CashRegisterShifts
                .Include(registerShift => registerShift.Payments.OrderBy(payment => payment.PaidAt))
                .FirstOrDefaultAsync(registerShift => registerShift.Id == id.Value);
            if (shift == null)
            {
                return NotFound();
            }
        }
        else
        {
            var openShift = await _parking.GetOpenCashRegisterShiftAsync();
            shift = await _db.CashRegisterShifts
                .Include(registerShift => registerShift.Payments.OrderBy(payment => payment.PaidAt))
                .FirstAsync(registerShift => registerShift.Id == openShift.Id);
        }

        var previousShifts = await _db.CashRegisterShifts
            .Where(registerShift => registerShift.ClosedAt != null)
            .OrderByDescending(registerShift => registerShift.ClosedAt)
            .Take(20)
            .ToListAsync();

        return View(new CashRegisterViewModel
        {
            Shift = shift,
            PreviousShifts = previousShifts,
            CanReset = !shift.ClosedAt.HasValue
        });
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetCashRegister()
    {
        await _parking.ResetCashRegisterAsync();
        TempData["Ok"] = "Cash register reset. The previous report has been saved.";
        return RedirectToAction(nameof(CashReport));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpGet]
    public async Task<IActionResult> Lookup(string plate)
    {
        var vipRecord = await _parking.FindVipAsync(plate);
        if (vipRecord?.Client == null)
        {
            return Json(new { vip = false });
        }

        var client = vipRecord.Client;
        return Json(new
        {
            vip = true,
            model = vipRecord.Model,
            color = vipRecord.Color,
            year = vipRecord.Year,
            owner = $"{client.FirstName} {client.LastName}",
            city = client.City,
            country = client.Country,
            phone = client.Phone,
            points = client.VipPoint?.TotalAvailablePoints,
            subscriptionPoints = client.VipPoint?.Points,
            addedPoints = client.VipPoint?.AddedPoints,
            days = client.VipPoint?.ChargingDays
        });
    }

    [HttpGet]
    public async Task<IActionResult> LookupVipModel(string plate)
    {
        var normalizedPlate = ParkingService.NormalizePlate(plate);
        if (!ParkingService.IsValidPlate(normalizedPlate))
        {
            return Json(new { vip = false });
        }

        var model = await _db.VipCarRecords
            .Where(record => record.Vehicle == normalizedPlate)
            .Select(record => record.Model)
            .FirstOrDefaultAsync();

        return model == null
            ? Json(new { vip = false })
            : Json(new { vip = true, model = ParkingService.NormalizeVehicleModel(model) });
    }

    [HttpGet]
    public async Task<IActionResult> MyParkingStatus()
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var status = await _db.Cars
            .Where(car => car.OwnerUserId == userId && car.ReleaseTime == null)
            .OrderBy(car => car.Id)
            .Select(car => new
            {
                car.Id,
                car.IsVip,
                VipExitRequested = car.VipExitRequestedAt != null,
                VipBarrierOpened = car.VipBarrierOpenedAt != null,
                PaymentRequested = car.PaymentRequestedAt != null,
                PaymentApproved = car.PaymentApprovedAt != null,
                PaymentRejected = car.PaymentRejectedAt != null,
                PaymentCompleted = car.PaymentCompletedAt != null,
                PaymentBarrierOpened = car.PaymentBarrierOpenedAt != null,
                PaymentMethod = car.PaymentRequestMethod
            })
            .ToListAsync();

        return Json(status);
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(CheckInViewModel input)
    {
        if (!ModelState.IsValid)
        {
            TempData["Err"] = string.Join(" ", ModelState.Values
                .SelectMany(errorCollection => errorCollection.Errors)
                .Select(error => error.ErrorMessage));
            return RedirectToAction(nameof(Index));
        }

        var (isSuccessful, message) = await _parking.CheckInAsync(input);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(
        int id,
        [Range(1, 15)] int barrierMinutes = 15,
        [Range(0, int.MaxValue)] int? additionalMinutes = null)
    {
        if (!ModelState.IsValid)
        {
            TempData["Err"] = "Choose a barrier time from 1 to 15 minutes. Added time must be zero or more.";
            return RedirectToAction(nameof(Index));
        }

        var (isSuccessful, message) = await _parking.CheckOutAsync(id, null, barrierMinutes, additionalMinutes ?? 0);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenManualBarrier(int id, [Range(1, 15)] int minutes)
    {
        if (!ModelState.IsValid)
        {
            TempData["Err"] = "Choose a barrier time from 1 to 15 minutes.";
            return RedirectToAction(nameof(Index));
        }

        var (isSuccessful, message) = await _parking.OpenManualBarrierAsync(id, minutes);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestVipExit(int id)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.RequestVipExitAsync(id, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestPayment(int id, string method)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.RequestPaymentAsync(id, userId, method);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApprovePaymentRequest(int id)
    {
        var (isSuccessful, message) = await _parking.ApprovePaymentRequestAsync(id);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectPaymentRequest(int id)
    {
        var (isSuccessful, message) = await _parking.RejectPaymentRequestAsync(id);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelPaymentRequest(int id)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.CancelPaymentRequestAsync(id, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ConfirmPayment(int id)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.ConfirmPaymentAsync(id, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AcknowledgePaymentRejection(int id)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.AcknowledgePaymentRejectionAsync(id, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenPaymentBarrier(int id)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (userId == null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.OpenPaymentBarrierAsync(id, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ClosePaymentBarrier(int id, [Range(0, int.MaxValue)] int? additionalMinutes)
    {
        if (!ModelState.IsValid)
        {
            TempData["Err"] = "Minutes must be non-negative.";
            return RedirectToAction(nameof(Index));
        }
        var (isSuccessful, message) = await _parking.ClosePaymentBarrierAsync(id, additionalMinutes);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> OpenVipBarrier(int id)
    {
        var (isSuccessful, message) = await _parking.OpenVipBarrierAsync(id);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseVipBarrier(int id)
    {
        var (isSuccessful, message) = await _parking.CloseVipBarrierAsync(id);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles = IdentitySeeder.AdministratorRole)]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCar(int id)
    {
        var result = await _parking.DeleteReleasedCarAsync(id);
        TempData[result == CarDeletionResult.Deleted ? "Ok" : "Err"] = result switch
        {
            CarDeletionResult.Deleted => "Parking record deleted.",
            CarDeletionResult.NotFound => "Parking record not found.",
            CarDeletionResult.CarStillParked => "Check out the vehicle before deleting its parking record.",
            _ => "The parking record could not be deleted."
        };

        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Reserve(ParkCarViewModel input)
    {
        if (User.IsInRole(IdentitySeeder.AdministratorRole))
        {
            return Forbid();
        }

        if (!ModelState.IsValid)
        {
            TempData["Err"] = string.Join(" ", ModelState.Values
                .SelectMany(value => value.Errors)
                .Select(error => error.ErrorMessage));
            return RedirectToAction(nameof(Index));
        }

        var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (userId is null)
        {
            return Challenge();
        }

        var (isSuccessful, message) = await _parking.ParkCarAsync(input, userId);
        TempData[isSuccessful ? "Ok" : "Err"] = message;
        return RedirectToAction(nameof(Index));
    }
}
