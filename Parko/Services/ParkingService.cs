using System.Collections.Generic;
using System.Data;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Parko.Data;
using Parko.Models;

namespace Parko.Services;

public partial class ParkingService(ParkoDbContext db)
{
    public const int MaximumCompletedHistoryRecords = 12;

    private readonly ParkoDbContext _db = db;

    // Cyrillic letters that look like Latin letters on Bulgarian plates are mapped to Latin,
    // so "СА1234АВ" typed in either alphabet is treated as the same plate.
    private static readonly Dictionary<char, char> CyrillicToLatin = new()
    {
        ['\u0410'] = 'A', ['\u0412'] = 'B', ['\u0415'] = 'E', ['\u041A'] = 'K', ['\u041C'] = 'M', ['\u041D'] = 'H',
        ['\u041E'] = 'O', ['\u0420'] = 'P', ['\u0421'] = 'C', ['\u0422'] = 'T', ['\u0423'] = 'Y', ['\u0425'] = 'X'
    };

    public static string NormalizePlate(string? plate)
    {
        var cleaned = MyRegex().Replace(plate ?? string.Empty, string.Empty).ToUpperInvariant();
        return string.Create(cleaned.Length, cleaned, (span, source) =>
        {
            for (var i = 0; i < source.Length; i++)
            {
                span[i] = CyrillicToLatin.TryGetValue(source[i], out var latin) ? latin : source[i];
            }
        });
    }

    public static bool IsValidPlate(string? plate)
        => !string.IsNullOrEmpty(plate) && PlateRegex().IsMatch(plate);

    public static string NormalizeVehicleModel(string? model)
        => (model ?? string.Empty).Trim().ToUpperInvariant();

    
    public static decimal Price(double minutes, bool isVip = false)
        => ParkingPricing.Calculate(minutes, isVip);

    public async Task ResetPointsAsync()
    {
        var now = DateTime.Now;
        foreach (var plan in Enum.GetValues<VipSubscriptionPlan>())
        {
            await _db.VipPoints
                .Where(point => point.Plan == plan &&
                    (point.LastReset.Year != now.Year || point.LastReset.Month != now.Month))
                .ExecuteUpdateAsync(updates => updates
                    .SetProperty(point => point.Points, (int)plan)
                    .SetProperty(point => point.LastReset, now));
        }
    }

    public async Task<VipCarRecord?> FindVipAsync(string plate)
    {
        await ResetPointsAsync();
        var normalizedPlate = NormalizePlate(plate);

        return await _db.VipCarRecords
            .Include(vipRecord => vipRecord.Client!)
            .ThenInclude(client => client.VipPoint)
            .FirstOrDefaultAsync(vipRecord => vipRecord.Vehicle == normalizedPlate);
    }

    public async Task<(bool ok, string msg)> CheckInAsync(CheckInViewModel model)
    {
        if (model is null)
        {
            return (false, "Enter valid vehicle details.");
        }

        var plate = NormalizePlate(model.Vehicle);
        var enteredModel = NormalizeVehicleModel(model.Model);
        if (!IsValidPlate(plate) || enteredModel.Length > 35)
        {
            return (false, "Enter valid vehicle details.");
        }

        var vip = await FindVipAsync(plate);
        var vehicleModel = NormalizeVehicleModel(vip?.Model ?? enteredModel);
        if (string.IsNullOrWhiteSpace(vehicleModel) || vehicleModel.Length > 35)
        {
            return (false, "Enter valid vehicle details.");
        }

                    await using var transaction = await _db.Database.BeginTransactionAsync();

            if (await _db.Cars.AnyAsync(car => car.Vehicle == plate && car.ReleaseTime == null))
            {
                return (false, "This car is already in the parking lot.");
            }

            int spaceId;
            if (model.SpaceId.HasValue)
            {
                spaceId = model.SpaceId.Value;
                if (!await _db.ParkingSpaces.AnyAsync(space => space.Id == spaceId))
                {
                    return (false, "The selected space does not exist.");
                }

                if (await _db.Cars.AnyAsync(car => car.ParkingSpaceId == spaceId && car.ReleaseTime == null))
                {
                    return (false, $"Space {spaceId} is occupied.");
                }
            }
            else
            {
                spaceId = await FindAvailableParkingSpaceId();
                if (spaceId == 0)
                {
                    return (false, "There are no available spaces.");
                }
            }

            var car = new Car
            {
                Vehicle = plate,
                Model = vehicleModel,
                EntryTime = DateTime.Now,
                ParkingSpaceId = spaceId,
                IsVip = vip != null
            };

            _db.Cars.Add(car);
            try
            {
                await _db.SaveChangesAsync();
                await transaction.CommitAsync();
                return (true, $"Registered at space {spaceId}." +
                    (vip != null ? " VIP: a point, if available, will be used when the vehicle exits." : ""));
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync();
                await transaction.DisposeAsync();
                _db.Entry(car).State = EntityState.Detached;

                if (await _db.Cars.AnyAsync(existingCar =>
                    existingCar.Vehicle == plate && existingCar.ReleaseTime == null))
                {
                    return (false, "This car is already in the parking lot.");
                }

                if (await _db.Cars.AnyAsync(existingCar =>
                    existingCar.ParkingSpaceId == spaceId && existingCar.ReleaseTime == null))
                {
                    return (false, $"Space {spaceId} is occupied.");
                }

                throw;
            }
        }


    public async Task<(bool ok, string msg)> ParkCarAsync(ParkCarViewModel model, string ownerId)
    {
        if (model is null || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "Enter valid vehicle details.");
        }

        var plate = NormalizePlate(model.Vehicle);
        var enteredModel = NormalizeVehicleModel(model.Model);
        if (!IsValidPlate(plate) || enteredModel.Length > 35)
        {
            return (false, "Enter valid vehicle details.");
        }

        // Ownership of a VIP plate cannot be verified for a customer account,
        // so only an administrator may register VIP vehicles (see CheckInAsync).
        if (await FindVipAsync(plate) != null)
        {
            return (false, "This license plate belongs to a VIP client. Please ask an administrator to register it.");
        }

        if (string.IsNullOrWhiteSpace(enteredModel))
        {
            return (false, "Enter valid vehicle details.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();

        if (!await _db.ParkingSpaces.AnyAsync(space => space.Id == model.SpaceId))
        {
            return (false, "The selected space does not exist.");
        }

        if (await _db.Cars.AnyAsync(car => car.Vehicle == plate && car.ReleaseTime == null))
        {
            return (false, "This car is already in the parking lot.");
        }

        if (await _db.Cars.AnyAsync(car => car.ParkingSpaceId == model.SpaceId && car.ReleaseTime == null))
        {
            return (false, "The parking space is occupied; try another slot.");
        }

        var car = new Car
        {
            Vehicle = plate,
            Model = enteredModel,
            EntryTime = DateTime.Now,
            ParkingSpaceId = model.SpaceId,
            OwnerUserId = ownerId,
            IsVip = false
        };

        _db.Cars.Add(car);

        try
        {
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return (true, $"Your vehicle has been parked in space {model.SpaceId}.");
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            _db.Entry(car).State = EntityState.Detached;

            if (await _db.Cars.AnyAsync(existingCar =>
                existingCar.ParkingSpaceId == model.SpaceId && existingCar.ReleaseTime == null))
            {
                return (false, "The parking space is occupied; try another slot.");
            }

            if (await _db.Cars.AnyAsync(existingCar => existingCar.Vehicle == plate && existingCar.ReleaseTime == null))
            {
                return (false, "This car is already in the parking lot.");
            }

            throw;
        }
    }

    public Task<(bool ok, string msg)> CheckOutAsync(int id, int? simMinutes, int barrierMinutes = 15, int additionalMinutes = 0)
        => CompleteCheckOutAsync(id, simMinutes, barrierMinutes, requireVipBarrierOpen: false, additionalMinutes);

    public Task<(bool ok, string msg)> CloseVipBarrierAsync(int id)
        => CompleteCheckOutAsync(id, null, 0, requireVipBarrierOpen: true);

    private async Task<(bool ok, string msg)> CompleteCheckOutAsync(
        int id,
        int? simMinutes,
        int barrierMinutes,
        bool requireVipBarrierOpen,
        int additionalMinutes = 0)
    {
        if (id <= 0 || simMinutes < 0 || additionalMinutes < 0)
        {
            return (false, id <= 0 ? "Car not found." : "Minutes must be non-negative.");
        }

        if (!requireVipBarrierOpen && (barrierMinutes < 1 || barrierMinutes > 15))
        {
            return (false, "Barrier time must be between 1 and 15 minutes.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var car = await _db.Cars
            .Include(existingCar => existingCar.Owner)
            .FirstOrDefaultAsync(existingCar => existingCar.Id == id);
        if (car == null || car.ReleaseTime != null)
        {
            return (false, "Car not found.");
        }

        if (requireVipBarrierOpen &&
            (!car.IsVip || !car.VipExitRequestedAt.HasValue || !car.VipBarrierOpenedAt.HasValue))
        {
            return (false, "The VIP exit request must be approved and the barrier opened first.");
        }

        if (!requireVipBarrierOpen && car.IsVip && !string.IsNullOrWhiteSpace(car.OwnerUserId))
        {
            return (false, "This VIP vehicle must leave through the approved barrier process.");
        }

        if (!requireVipBarrierOpen && car.PaymentRequestedAt.HasValue)
        {
            return (false, "This vehicle has a payment request that must be approved or cancelled first.");
        }

        var checkoutBaseTime = simMinutes.HasValue ? car.EntryTime.AddMinutes(simMinutes.Value) : DateTime.Now;
        car.ReleaseTime = checkoutBaseTime.AddMinutes(additionalMinutes);
        if (barrierMinutes > 0)
        {
            car.AdminBarrierOpenUntilUtc = DateTime.UtcNow.AddMinutes(barrierMinutes);
        }

        var minutes = (checkoutBaseTime - car.EntryTime).TotalMinutes;
        if (car.IsVip && !car.UsedPoint)
        {
            var vip = await FindVipAsync(car.Vehicle);
            car.UsedPoint = await TryUseVipPointAsync(vip?.Client?.VipPoint?.Id);
        }

        var price = car.UsedPoint ? 0m : Price(minutes, car.IsVip) + ParkingPricing.CalculateOvertime(additionalMinutes);

        car.Price = price;
        var cashRegisterShift = await _db.CashRegisterShifts
            .FirstOrDefaultAsync(shift => shift.ClosedAt == null);
        if (cashRegisterShift == null)
        {
            cashRegisterShift = new CashRegisterShift { StartedAt = DateTime.Now };
            _db.CashRegisterShifts.Add(cashRegisterShift);
        }

        cashRegisterShift.Total += price;
        _db.CashRegisterPayments.Add(new CashRegisterPayment
        {
            CashRegisterShift = cashRegisterShift,
            Vehicle = car.Vehicle,
            Model = car.Model,
            UserName = car.Owner?.UserName,
            Amount = price,
            PaymentMethod = "CASH",
            PaidAt = DateTime.Now
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (!string.IsNullOrWhiteSpace(car.OwnerUserId))
        {
            await TrimCompletedHistoryAsync(car.OwnerUserId);
        }

        return (true, (barrierMinutes > 0 ? $"Waiting... Barrier timer started for {barrierMinutes} min. " : "") +
               $"Space {car.ParkingSpaceId} is free. Stay: {Math.Round(minutes + additionalMinutes)} min. Price: {car.Price:F2} €" +
               (car.UsedPoint ? " (paid with 1 VIP point)" : ""));
    }

    public async Task<(bool ok, string msg)> OpenManualBarrierAsync(int id, int minutes)
    {
        if (id <= 0 || minutes is < 1 or > 15)
        {
            return (false, "Choose a barrier time between 1 and 15 minutes.");
        }

        var car = await _db.Cars.FirstOrDefaultAsync(existingCar =>
            existingCar.Id == id && existingCar.ReleaseTime != null);
        if (car == null)
        {
            return (false, "Completed parking record not found.");
        }

        if (car.AdminManualBarrierOpenedAtUtc.HasValue)
        {
            return (false, "The manual barrier has already been opened for this record.");
        }

        var now = DateTime.UtcNow;
        car.AdminManualBarrierOpenedAtUtc = now;
        car.AdminBarrierOpenUntilUtc = now.AddMinutes(minutes);
        await _db.SaveChangesAsync();

        return (true, $"Manual barrier opened for {minutes} minute(s).");
    }

    public async Task<(bool ok, string msg)> RequestVipExitAsync(int id, string ownerId)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "The vehicle could not be found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.OwnerUserId == ownerId && car.IsVip &&
                car.ReleaseTime == null && car.VipExitRequestedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.VipExitRequestedAt, DateTime.Now));

        return updatedCount == 1
            ? (true, "Exit request sent. Please wait for an administrator to open the barrier.")
            : (false, "This VIP vehicle cannot request an exit right now.");
    }

    public async Task<(bool ok, string msg)> OpenVipBarrierAsync(int id)
    {
        if (id <= 0)
        {
            return (false, "Vehicle not found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.IsVip && car.ReleaseTime == null &&
                car.VipExitRequestedAt != null && car.VipBarrierOpenedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.VipBarrierOpenedAt, DateTime.Now));

        return updatedCount == 1
            ? (true, "VIP barrier opened. Close it after the vehicle exits.")
            : (false, "There is no pending VIP exit request for this vehicle.");
    }

    public async Task<(bool ok, string msg)> RequestPaymentAsync(int id, string ownerId, string method)
    {
        var normalizedMethod = method?.Trim().ToUpperInvariant();
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId) || !IsSupportedPaymentMethod(normalizedMethod))
        {
            return (false, "Choose a valid payment method.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.OwnerUserId == ownerId && !car.IsVip &&
                car.ReleaseTime == null && car.PaymentRequestedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.PaymentRequestMethod, normalizedMethod)
                .SetProperty(car => car.PaymentRequestedAt, DateTime.Now)
                .SetProperty(car => car.PaymentApprovedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentQuote, (decimal?)null)
                .SetProperty(car => car.PaymentRejectedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentCompletedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentBarrierOpenedAt, (DateTime?)null));

        return updatedCount == 1
            ? (true, $"{normalizedMethod} payment request sent to the administrator.")
            : (false, "This vehicle cannot request payment right now.");
    }

    public async Task<(bool ok, string msg)> ApprovePaymentRequestAsync(int id)
    {
        if (id <= 0)
        {
            return (false, "Vehicle not found.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var car = await _db.Cars.FirstOrDefaultAsync(existingCar => existingCar.Id == id);
        if (car == null || car.ReleaseTime != null || car.IsVip ||
            string.IsNullOrWhiteSpace(car.OwnerUserId) || !car.PaymentRequestedAt.HasValue ||
            car.PaymentApprovedAt.HasValue || car.PaymentRejectedAt.HasValue ||
            !IsSupportedPaymentMethod(car.PaymentRequestMethod))
        {
            return (false, "There is no pending payment request for this vehicle.");
        }

        var approvedAt = DateTime.Now;
        var amount = Price((approvedAt - car.EntryTime).TotalMinutes);
        car.PaymentApprovedAt = approvedAt;
        car.PaymentQuote = amount;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, $"Payment approved. Deposit amount: {amount:F2} €.");
    }

    public async Task<(bool ok, string msg)> RejectPaymentRequestAsync(int id)
    {
        if (id <= 0)
        {
            return (false, "Payment request not found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && !car.IsVip && car.ReleaseTime == null &&
                car.PaymentRequestedAt != null && car.PaymentApprovedAt == null &&
                car.PaymentRejectedAt == null && car.PaymentCompletedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.PaymentRejectedAt, DateTime.Now));

        return updatedCount == 1
            ? (true, "Payment request declined. The customer will be notified.")
            : (false, "There is no pending payment request to decline.");
    }

    public async Task<(bool ok, string msg)> CancelPaymentRequestAsync(int id, string ownerId)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "Payment request not found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.OwnerUserId == ownerId && !car.IsVip &&
                car.ReleaseTime == null && car.PaymentRequestedAt != null &&
                car.PaymentRejectedAt == null && car.PaymentCompletedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.PaymentRequestMethod, (string?)null)
                .SetProperty(car => car.PaymentRequestedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentApprovedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentQuote, (decimal?)null)
                .SetProperty(car => car.PaymentRejectedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentCompletedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentBarrierOpenedAt, (DateTime?)null));

        return updatedCount == 1
            ? (true, "Payment request cancelled. Parking time continues.")
            : (false, "Payment request could not be cancelled.");
    }

    public async Task<(bool ok, string msg)> ConfirmPaymentAsync(int id, string ownerId)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "Vehicle not found.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var car = await _db.Cars
            .Include(existingCar => existingCar.Owner)
            .FirstOrDefaultAsync(existingCar => existingCar.Id == id && existingCar.OwnerUserId == ownerId);
        if (car == null || car.ReleaseTime != null || car.IsVip ||
            !car.PaymentRequestedAt.HasValue || !car.PaymentApprovedAt.HasValue ||
            !car.PaymentQuote.HasValue || car.PaymentRejectedAt.HasValue ||
            car.PaymentCompletedAt.HasValue || !IsSupportedPaymentMethod(car.PaymentRequestMethod))
        {
            return (false, "There is no approved payment to confirm.");
        }

        if (DateTime.Now - car.PaymentApprovedAt.Value > TimeSpan.FromMinutes(ParkingPricing.PaymentQuoteValidMinutes))
        {
            car.PaymentRequestMethod = null;
            car.PaymentRequestedAt = null;
            car.PaymentApprovedAt = null;
            car.PaymentQuote = null;
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            return (false, "The approved amount has expired. Send a new payment request. Parking time continues.");
        }

        car.PaymentCompletedAt = DateTime.Now;
        car.Price = car.PaymentQuote.Value;
        var cashRegisterShift = await _db.CashRegisterShifts
            .FirstOrDefaultAsync(shift => shift.ClosedAt == null);
        if (cashRegisterShift == null)
        {
            cashRegisterShift = new CashRegisterShift { StartedAt = DateTime.Now };
            _db.CashRegisterShifts.Add(cashRegisterShift);
        }

        cashRegisterShift.Total += car.Price.Value;
        _db.CashRegisterPayments.Add(new CashRegisterPayment
        {
            CashRegisterShift = cashRegisterShift,
            Vehicle = car.Vehicle,
            Model = car.Model,
            UserName = car.Owner?.UserName,
            Amount = car.Price.Value,
            PaymentMethod = car.PaymentRequestMethod!,
            PaidAt = DateTime.Now
        });

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        return (true, "The transaction completed.");
    }

    public async Task<(bool ok, string msg)> AcknowledgePaymentRejectionAsync(int id, string ownerId)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "Payment request not found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.OwnerUserId == ownerId && !car.IsVip &&
                car.ReleaseTime == null && car.PaymentRejectedAt != null &&
                car.PaymentCompletedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.PaymentRequestMethod, (string?)null)
                .SetProperty(car => car.PaymentRequestedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentApprovedAt, (DateTime?)null)
                .SetProperty(car => car.PaymentQuote, (decimal?)null)
                .SetProperty(car => car.PaymentRejectedAt, (DateTime?)null));

        return updatedCount == 1
            ? (true, "Parking time and charges continue.")
            : (false, "There is no declined payment to acknowledge.");
    }

    public async Task<(bool ok, string msg)> OpenPaymentBarrierAsync(int id, string ownerId)
    {
        if (id <= 0 || string.IsNullOrWhiteSpace(ownerId))
        {
            return (false, "Vehicle not found.");
        }

        var updatedCount = await _db.Cars
            .Where(car => car.Id == id && car.OwnerUserId == ownerId && !car.IsVip &&
                car.ReleaseTime == null && car.PaymentCompletedAt != null &&
                car.PaymentBarrierOpenedAt == null)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(car => car.PaymentBarrierOpenedAt, DateTime.Now));

        return updatedCount == 1
            ? (true, "Barrier opened. Please exit the parking area.")
            : (false, "The transaction must be completed before opening the barrier.");
    }

    public async Task<(bool ok, string msg)> ClosePaymentBarrierAsync(int id, int? additionalMinutes = null)
    {
        if (id <= 0 || additionalMinutes < 0)
        {
            return (false, id <= 0 ? "Vehicle not found." : "Minutes must be non-negative.");
        }

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var car = await _db.Cars.FirstOrDefaultAsync(existingCar => existingCar.Id == id);
        if (car == null || car.IsVip || car.ReleaseTime != null ||
            !car.PaymentCompletedAt.HasValue || !car.PaymentBarrierOpenedAt.HasValue)
        {
            return (false, "The customer must complete the transaction and open the barrier first.");
        }

        var releasedAt = DateTime.Now;
        var elapsedMinutes = Math.Max(0d, (releasedAt - car.PaymentCompletedAt!.Value).TotalMinutes);
        // Only the time after the grace period is charged; minutes added by the administrator are charged in full.
        var overtimeMinutes = Math.Max(0d, elapsedMinutes - ParkingPricing.PaymentExitGraceMinutes) +
            (additionalMinutes ?? 0);
        var overtimeCharge = ParkingPricing.CalculateOvertime(overtimeMinutes);
        if (overtimeCharge > 0m)
        {
            car.Price = (car.Price ?? car.PaymentQuote ?? 0m) + overtimeCharge;
            var shift = await _db.CashRegisterShifts.FirstOrDefaultAsync(existingShift => existingShift.ClosedAt == null);
            if (shift == null)
            {
                shift = new CashRegisterShift { StartedAt = releasedAt };
                _db.CashRegisterShifts.Add(shift);
            }
            shift.Total += overtimeCharge;
            _db.CashRegisterPayments.Add(new CashRegisterPayment
            {
                CashRegisterShift = shift,
                Vehicle = car.Vehicle,
                Model = car.Model,
                UserName = car.OwnerUserId == null ? null : await _db.Users
                    .Where(user => user.Id == car.OwnerUserId)
                    .Select(user => user.UserName)
                    .FirstOrDefaultAsync(),
                Amount = overtimeCharge,
                PaymentMethod = "OVERTIME",
                PaidAt = releasedAt
            });
        }

        car.ReleaseTime = releasedAt;
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        if (!string.IsNullOrWhiteSpace(car.OwnerUserId))
        {
            await TrimCompletedHistoryAsync(car.OwnerUserId);
        }

        return (true, overtimeCharge > 0m
            ? $"Barrier closed. {Math.Ceiling(overtimeMinutes):0} overtime minutes added {overtimeCharge:F2} €; total is {car.Price:F2} €. Space {car.ParkingSpaceId} is free."
            : $"Barrier closed. Space {car.ParkingSpaceId} is free.");
    }

    private static bool IsSupportedPaymentMethod(string? method)
        => method is "PAY" or "SMS" or "CARD";

    public async Task<CashRegisterShift> GetOpenCashRegisterShiftAsync()
    {
        var shift = await _db.CashRegisterShifts
            .FirstOrDefaultAsync(existingShift => existingShift.ClosedAt == null);
        if (shift != null)
        {
            return shift;
        }

        shift = new CashRegisterShift { StartedAt = DateTime.Now };
        _db.CashRegisterShifts.Add(shift);
        await _db.SaveChangesAsync();
        return shift;
    }

    public async Task ResetCashRegisterAsync()
    {
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var currentShift = await _db.CashRegisterShifts
            .FirstOrDefaultAsync(shift => shift.ClosedAt == null);
        var now = DateTime.Now;

        if (currentShift != null)
        {
            currentShift.ClosedAt = now;
        }

        _db.CashRegisterShifts.Add(new CashRegisterShift { StartedAt = now });
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task TrimCompletedHistoryAsync(string ownerId)
    {
        if (string.IsNullOrWhiteSpace(ownerId))
        {
            return;
        }

        var olderRecords = await _db.Cars
            .Where(car => car.OwnerUserId == ownerId && car.ReleaseTime != null)
            .OrderByDescending(car => car.ReleaseTime)
            .ThenByDescending(car => car.Id)
            .Skip(MaximumCompletedHistoryRecords)
            .ToListAsync();

        if (olderRecords.Count == 0)
        {
            return;
        }

        _db.Cars.RemoveRange(olderRecords);
        await _db.SaveChangesAsync();
    }

    public async Task<CarDeletionResult> DeleteReleasedCarAsync(int id)
    {
        var car = await _db.Cars.FindAsync(id);
        if (car == null)
        {
            return CarDeletionResult.NotFound;
        }

        if (car.ReleaseTime == null)
        {
            return CarDeletionResult.CarStillParked;
        }

        _db.Cars.Remove(car);
        await _db.SaveChangesAsync();
        return CarDeletionResult.Deleted;
    }

    private async Task<bool> TryUseVipPointAsync(int? vipPointId)
    {
        if (!vipPointId.HasValue)
        {
            return false;
        }

        var monthlyUpdatedCount = await _db.VipPoints
            .Where(point => point.Id == vipPointId.Value && point.Points > 0)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(point => point.Points, point => point.Points - 1));

        if (monthlyUpdatedCount == 1)
        {
            return true;
        }

        var addedUpdatedCount = await _db.VipPoints
            .Where(point => point.Id == vipPointId.Value && point.AddedPoints > 0)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(point => point.AddedPoints, point => point.AddedPoints - 1));

        return addedUpdatedCount == 1;
    }

    private async Task<int> FindAvailableParkingSpaceId()
    {
        var occupiedSpaces = await _db.Cars
            .Where(car => car.ReleaseTime == null)
            .Select(car => car.ParkingSpaceId)
            .Distinct()
            .ToListAsync();

        return Enumerable.Range(1, 100).FirstOrDefault(id => !occupiedSpaces.Contains(id));
    }

    [GeneratedRegex(@"[\s-]")]
    private static partial Regex MyRegex();

    [GeneratedRegex(@"^[A-ZА-Я0-9]{4,12}$")]
    private static partial Regex PlateRegex();
    
}

public enum CarDeletionResult
{
    Deleted,
    NotFound,
    CarStillParked
}
