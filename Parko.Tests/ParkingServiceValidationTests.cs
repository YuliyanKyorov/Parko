using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using Parko.Data;
using Parko.Models;
using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class ParkingServiceValidationTests
{
    [Theory]
    [InlineData(" ca 1234 ab ", "CA1234AB")]
    [InlineData("СА-1234-АВ", "CA1234AB")]
    [InlineData(null, "")]
    public void Normalize_plate_removes_separators_and_maps_lookalike_letters(string? source, string expected)
        => Assert.Equal(expected, ParkingService.NormalizePlate(source));

    [Theory]
    [InlineData("CA1234AB", true)]
    [InlineData("СА1234АВ", true)]
    [InlineData("123", false)]
    [InlineData("CA-1234", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void Is_valid_plate_enforces_length_and_allowed_characters(string? plate, bool expected)
        => Assert.Equal(expected, ParkingService.IsValidPlate(plate));

    [Fact]
    public async Task Check_in_rejects_invalid_plate_before_database_access()
    {
        await using var db = CreateDb();
        var result = await new ParkingService(db).CheckInAsync(new CheckInViewModel { Vehicle = "bad", Model = "Car" });
        Assert.False(result.ok);
        Assert.Equal("Enter valid vehicle details.", result.msg);
    }

    [Fact]
    public async Task Check_in_rejects_missing_model_before_database_access()
    {
        await using var db = CreateDb();
        var result = await new ParkingService(db).CheckInAsync(new CheckInViewModel { Vehicle = "CA1234AB", Model = " " });
        Assert.False(result.ok);
        Assert.Equal("Enter valid vehicle details.", result.msg);
    }

    [Fact]
    public async Task Park_car_requires_valid_owner_and_vehicle_details()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        var missingOwner = await service.ParkCarAsync(new ParkCarViewModel { Vehicle = "CA1234AB", Model = "Car", SpaceId = 1 }, " ");
        var invalidPlate = await service.ParkCarAsync(new ParkCarViewModel { Vehicle = "bad", Model = "Car", SpaceId = 1 }, "owner");
        Assert.False(missingOwner.ok);
        Assert.False(invalidPlate.ok);
        Assert.Equal("Enter valid vehicle details.", invalidPlate.msg);
    }

    [Fact]
    public async Task Check_out_rejects_invalid_id_or_negative_simulated_time()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        Assert.Equal((false, "Car not found."), await service.CheckOutAsync(0, null));
        Assert.Equal((false, "Minutes must be non-negative."), await service.CheckOutAsync(1, -1));
    }

    [Fact]
    public async Task Payment_and_barrier_requests_reject_invalid_identifiers_and_owners()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        Assert.False((await service.RequestVipExitAsync(1, " ")).ok);
        Assert.False((await service.OpenVipBarrierAsync(0)).ok);
        Assert.False((await service.RequestPaymentAsync(1, "owner", "cash")).ok);
        Assert.False((await service.ApprovePaymentRequestAsync(0)).ok);
        Assert.False((await service.RejectPaymentRequestAsync(0)).ok);
        Assert.False((await service.CancelPaymentRequestAsync(1, "")).ok);
        Assert.False((await service.ConfirmPaymentAsync(1, "")).ok);
        Assert.False((await service.AcknowledgePaymentRejectionAsync(0, "owner")).ok);
        Assert.False((await service.OpenPaymentBarrierAsync(1, "")).ok);
        Assert.False((await service.ClosePaymentBarrierAsync(0)).ok);
        Assert.False((await service.CloseVipBarrierAsync(0)).ok);
    }

    [Fact]
    public async Task Check_in_registers_vehicle_in_first_free_space_and_prevents_duplicate_plate()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        var first = await service.CheckInAsync(new CheckInViewModel { Vehicle = "CA 1234 AB", Model = "  Toyota  " });
        var duplicate = await service.CheckInAsync(new CheckInViewModel { Vehicle = "CA1234AB", Model = "Toyota" });

        Assert.True(first.ok);
        Assert.Contains("space 1", first.msg);
        Assert.False(duplicate.ok);
        Assert.Equal("This car is already in the parking lot.", duplicate.msg);
        Assert.Equal("Toyota", (await db.Cars.SingleAsync()).Model);
    }

    [Fact]
    public async Task Customer_payment_flow_approves_confirms_and_closes_barrier()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "customer", Email = "customer@example.test" };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "Toyota", EntryTime = DateTime.Now.AddHours(-2),
            ParkingSpaceId = 1, OwnerUserId = owner.Id
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        Assert.True((await service.RequestPaymentAsync(car.Id, owner.Id, " card ")).ok);
        db.ChangeTracker.Clear();
        Assert.True((await service.ApprovePaymentRequestAsync(car.Id)).ok);
        db.ChangeTracker.Clear();
        Assert.True((await service.ConfirmPaymentAsync(car.Id, owner.Id)).ok);
        db.ChangeTracker.Clear();
        Assert.True((await service.OpenPaymentBarrierAsync(car.Id, owner.Id)).ok);
        db.ChangeTracker.Clear();
        Assert.True((await service.ClosePaymentBarrierAsync(car.Id)).ok);

        car = await db.Cars.SingleAsync();
        Assert.NotNull(car.ReleaseTime);
        Assert.NotNull(car.PaymentCompletedAt);
        Assert.NotNull(car.PaymentBarrierOpenedAt);
        Assert.Single(db.CashRegisterPayments);
        Assert.Equal("CARD", (await db.CashRegisterPayments.SingleAsync()).PaymentMethod);
    }

    [Fact]
    public async Task Checkout_closes_car_records_cash_and_updates_open_shift()
    {
        await using var db = CreateDb();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "Toyota", EntryTime = DateTime.Now.AddMinutes(-60), ParkingSpaceId = 1
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        var result = await service.CheckOutAsync(car.Id, 60);

        Assert.True(result.ok);
        Assert.Equal(car.EntryTime.AddMinutes(60), car.ReleaseTime);
        Assert.Equal(1.20m, car.Price);
        Assert.Equal(1.20m, (await db.CashRegisterShifts.SingleAsync()).Total);
        Assert.Equal("CASH", (await db.CashRegisterPayments.SingleAsync()).PaymentMethod);
    }

    [Fact]
    public async Task Cash_register_reset_closes_current_shift_and_opens_another()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        var original = await service.GetOpenCashRegisterShiftAsync();
        Assert.Same(original, await service.GetOpenCashRegisterShiftAsync());

        await service.ResetCashRegisterAsync();

        Assert.NotNull(original.ClosedAt);
        Assert.NotEqual(original.Id, (await service.GetOpenCashRegisterShiftAsync()).Id);
    }

    [Fact]
    public async Task Park_car_assigns_owner_and_requested_space()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "parker", Email = "parker@example.test" };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        var result = await service.ParkCarAsync(
            new ParkCarViewModel { Vehicle = "CB1234AB", Model = "Honda", SpaceId = 7 }, owner.Id);

        Assert.True(result.ok);
        var car = await db.Cars.SingleAsync();
        Assert.Equal(owner.Id, car.OwnerUserId);
        Assert.Equal(7, car.ParkingSpaceId);
    }

    [Fact]
    public async Task Completed_history_keeps_only_the_most_recent_twelve_records()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "history", Email = "history@example.test" };
        db.Users.Add(owner);
        for (var i = 0; i < 14; i++)
        {
            db.Cars.Add(new Car
            {
                Vehicle = $"CA{i:000000}", Model = "Car", EntryTime = DateTime.Now.AddDays(-i - 1),
                ReleaseTime = DateTime.Now.AddDays(-i), ParkingSpaceId = i + 1, OwnerUserId = owner.Id
            });
        }
        await db.SaveChangesAsync();

        await new ParkingService(db).TrimCompletedHistoryAsync(owner.Id);

        Assert.Equal(ParkingService.MaximumCompletedHistoryRecords, await db.Cars.CountAsync());
        Assert.Equal(DateTime.Now.Date.AddDays(-11), (await db.Cars.OrderBy(c => c.ReleaseTime).FirstAsync()).ReleaseTime!.Value.Date);
    }

    [Fact]
    public async Task Released_car_can_be_deleted_but_active_car_is_protected()
    {
        await using var db = CreateDb();
        var active = new Car { Vehicle = "CA1234AB", Model = "Toyota", EntryTime = DateTime.Now, ParkingSpaceId = 1 };
        var released = new Car { Vehicle = "CB1234AB", Model = "Honda", EntryTime = DateTime.Now.AddHours(-1), ReleaseTime = DateTime.Now, ParkingSpaceId = 2 };
        db.Cars.AddRange(active, released);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        Assert.Equal(CarDeletionResult.NotFound, await service.DeleteReleasedCarAsync(999));
        Assert.Equal(CarDeletionResult.CarStillParked, await service.DeleteReleasedCarAsync(active.Id));
        Assert.Equal(CarDeletionResult.Deleted, await service.DeleteReleasedCarAsync(released.Id));
        Assert.Single(db.Cars);
    }

    private static ParkoDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ParkoDbContext>()
            .UseSqlite("Data Source=:memory:")
            .Options;
        var db = new ParkoDbContext(options);
        db.Database.OpenConnection();
        ((SqliteConnection)db.Database.GetDbConnection()).CreateFunction<string?, int>(
            "DATALENGTH", value => value is null ? 0 : System.Text.Encoding.Unicode.GetByteCount(value));
        db.Database.EnsureCreated();
        return db;
    }
}
