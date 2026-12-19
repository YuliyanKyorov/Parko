using Microsoft.EntityFrameworkCore;
using Microsoft.Data.Sqlite;
using System.ComponentModel.DataAnnotations;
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
    [InlineData("  toyota corolla  ", "TOYOTA COROLLA")]
    [InlineData("volkswagen golf 7", "VOLKSWAGEN GOLF 7")]
    public void Normalize_vehicle_model_trims_and_uppercases(string source, string expected)
        => Assert.Equal(expected, ParkingService.NormalizeVehicleModel(source));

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
    public async Task Check_in_rejects_vehicle_models_over_35_characters()
    {
        await using var db = CreateDb();
        var result = await new ParkingService(db).CheckInAsync(new CheckInViewModel
        {
            Vehicle = "CA1234AB",
            Model = new string('A', 36)
        });

        Assert.False(result.ok);
        Assert.Equal("Enter valid vehicle details.", result.msg);
    }

    [Fact]
    public void Parking_input_models_enforce_a_35_character_vehicle_model_limit()
    {
        Assert.False(IsValid(new ParkCarViewModel { SpaceId = 1, Vehicle = "CA1234AB", Model = new string('A', 36) }));
        Assert.False(IsValid(new CheckInViewModel { Vehicle = "CA1234AB", Model = new string('A', 36) }));

        static bool IsValid(object model)
        {
            var validationResults = new List<ValidationResult>();
            return Validator.TryValidateObject(model, new ValidationContext(model), validationResults, validateAllProperties: true);
        }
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
    public async Task Check_out_rejects_barrier_durations_outside_one_to_fifteen_minutes()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);

        Assert.False((await service.CheckOutAsync(1, null, 0)).ok);
        Assert.False((await service.CheckOutAsync(1, null, 16)).ok);
    }

    [Fact]
    public async Task Payment_requests_and_barriers_reject_invalid_identifiers_and_owners()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        Assert.False((await service.RequestPaymentAsync(1, "owner", "cash")).ok);
        Assert.False((await service.ApprovePaymentRequestAsync(0)).ok);
        Assert.False((await service.RejectPaymentRequestAsync(0)).ok);
        Assert.False((await service.CancelPaymentRequestAsync(1, "")).ok);
        Assert.False((await service.AcknowledgePaymentRejectionAsync(0, "owner")).ok);
        Assert.False((await service.OpenPaymentBarrierAsync(1, "")).ok);
        Assert.False((await service.ClosePaymentBarrierAsync(0)).ok);
    }

    [Fact]
    public async Task Check_in_registers_vehicle_in_first_free_space_and_prevents_duplicate_plate()
    {
        await using var db = CreateDb();
        var service = new ParkingService(db);
        var first = await service.CheckInAsync(new CheckInViewModel { Vehicle = "ca 1234 ab", Model = "  Toyota  " });
        var duplicate = await service.CheckInAsync(new CheckInViewModel { Vehicle = "CA1234AB", Model = "Toyota" });

        Assert.True(first.ok);
        Assert.Contains("space 1", first.msg);
        Assert.False(duplicate.ok);
        Assert.Equal("This car is already in the parking lot.", duplicate.msg);
        var registeredCar = await db.Cars.SingleAsync();
        Assert.Equal("CA1234AB", registeredCar.Vehicle);
        Assert.Equal("TOYOTA", registeredCar.Model);
    }

    [Fact]
    public async Task Customer_payment_flow_requires_admin_verification_and_allows_admin_checkout()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "customer", Email = "customer@example.test" };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "Toyota", EntryTime = DateTime.Now.AddHours(-1),
            ParkingSpaceId = 1, OwnerUserId = owner.Id
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        Assert.True((await service.RequestPaymentAsync(car.Id, owner.Id, " card ")).ok);
        db.ChangeTracker.Clear();
        var verified = await service.ApprovePaymentRequestAsync(car.Id);
        Assert.True(verified.ok);
        Assert.Contains("recorded the payment as received", verified.msg);
        db.ChangeTracker.Clear();
        Assert.True((await service.OpenPaymentBarrierAsync(car.Id, owner.Id)).ok);
        db.ChangeTracker.Clear();
        // 25 minutes after payment: the first 15 are free, the remaining 10 cost 0.02 € each.
        Assert.True((await service.ClosePaymentBarrierAsync(car.Id, 25)).ok);

        car = await db.Cars.SingleAsync();
        Assert.Equal(car.PaymentConfirmedAt!.Value.AddMinutes(25), car.ReleaseTime);
        Assert.NotNull(car.PaymentConfirmedAt);
        Assert.NotNull(car.PaymentBarrierOpenedAt);
        Assert.Equal(1.40m, car.Price);
        Assert.Equal(1.40m, (await db.CashRegisterShifts.SingleAsync()).Total);
        Assert.Equal(2, await db.CashRegisterPayments.CountAsync());
        Assert.Contains(await db.CashRegisterPayments.ToListAsync(), payment => payment.PaymentMethod == "CARD" && payment.Amount == 1.20m);
        Assert.Contains(await db.CashRegisterPayments.ToListAsync(), payment => payment.PaymentMethod == "OVERTIME" && payment.Amount == 0.20m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(10)]
    [InlineData(15)]
    public async Task Closing_payment_barrier_within_the_free_exit_time_adds_no_overtime(int minutesAfterPayment)
    {
        await using var db = CreateDb();
        var car = await AddPaidCustomerCarAsync(db);
        var service = new ParkingService(db);

        var result = await service.ClosePaymentBarrierAsync(car.Id, minutesAfterPayment);

        Assert.True(result.ok);
        db.ChangeTracker.Clear();
        car = await db.Cars.SingleAsync();
        Assert.Equal(car.PaymentConfirmedAt!.Value.AddMinutes(minutesAfterPayment), car.ReleaseTime);
        Assert.Equal(1.20m, car.Price);
        Assert.Equal(1.20m, (await db.CashRegisterShifts.SingleAsync()).Total);
        Assert.DoesNotContain(await db.CashRegisterPayments.ToListAsync(), payment => payment.PaymentMethod == "OVERTIME");
    }

    [Theory]
    [InlineData(16, 0.02)]
    [InlineData(25, 0.20)]
    [InlineData(75, 1.20)]
    public async Task Closing_payment_barrier_charges_only_minutes_after_the_free_exit_time(int minutesAfterPayment, decimal expectedOvertime)
    {
        await using var db = CreateDb();
        var car = await AddPaidCustomerCarAsync(db);
        var service = new ParkingService(db);

        var result = await service.ClosePaymentBarrierAsync(car.Id, minutesAfterPayment);

        Assert.True(result.ok);
        db.ChangeTracker.Clear();
        car = await db.Cars.SingleAsync();
        Assert.Equal(1.20m + expectedOvertime, car.Price);
        var overtime = Assert.Single(await db.CashRegisterPayments.Where(payment => payment.PaymentMethod == "OVERTIME").ToListAsync());
        Assert.Equal(expectedOvertime, overtime.Amount);
        Assert.Equal(1.20m + expectedOvertime, (await db.CashRegisterShifts.SingleAsync()).Total);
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

        var result = await service.CheckOutAsync(car.Id, 60, 2, 10);

        Assert.True(result.ok);
        Assert.Equal(car.EntryTime.AddMinutes(70), car.ReleaseTime);
        Assert.Equal(1.40m, car.Price);
        Assert.Equal(1.40m, (await db.CashRegisterShifts.SingleAsync()).Total);
        Assert.Equal("CASH", (await db.CashRegisterPayments.SingleAsync()).PaymentMethod);
        Assert.True((await db.Cars.SingleAsync()).AdminBarrierOpenUntilUtc > DateTime.UtcNow);
    }

    [Fact]
    public async Task Administrator_can_check_out_vip_car_without_vip_barrier_request()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "legacy-vip", Email = "legacy-vip@example.test" };
        var client = new Client
        {
            FirstName = "Vip", LastName = "Customer", Address = "Street 1", City = "Sofia",
            Country = "Bulgaria", Phone = "+359 888 123456", Email = "vip@example.test"
        };
        db.Users.Add(owner);
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        db.VipCarRecords.Add(new VipCarRecord
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", Color = "BLUE", Year = 2020, ClientId = client.Id
        });
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", IsVip = true, OwnerUserId = owner.Id,
            EntryTime = DateTime.UtcNow.AddHours(-1), ParkingSpaceId = 1
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();

        var result = await new ParkingService(db).CheckOutAsync(car.Id, 60);

        Assert.True(result.ok);
        Assert.NotNull(car.ReleaseTime);
        Assert.Equal(1.20m, car.Price);
    }

    [Fact]
    public async Task Administrator_can_check_out_stale_payment_request_at_current_amount()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "pending", Email = "pending@example.test" };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", OwnerUserId = owner.Id,
            EntryTime = DateTime.UtcNow.AddHours(-1), ParkingSpaceId = 1,
            PaymentRequestMethod = "CARD", PaymentRequestedAt = DateTime.UtcNow.AddMinutes(-30)
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();

        var result = await new ParkingService(db).CheckOutAsync(car.Id, 60);

        Assert.True(result.ok);
        Assert.NotNull(car.ReleaseTime);
        Assert.Null(car.PaymentRequestedAt);
        Assert.Null(car.PaymentRequestMethod);
        Assert.Equal(1.20m, car.Price);
        Assert.Equal("CASH", (await db.CashRegisterPayments.SingleAsync()).PaymentMethod);
    }

    [Theory]
    [InlineData(1, 0, true, 0, 0)]
    [InlineData(0, 1, true, 0, 0)]
    [InlineData(0, 0, false, 0, 0)]
    public async Task Vip_checkout_uses_monthly_then_added_points_or_charges_the_vip_rate(
        int monthlyPoints,
        int addedPoints,
        bool expectedUsedPoint,
        int expectedMonthlyPoints,
        int expectedAddedPoints)
    {
        await using var db = CreateDb();
        var client = new Client
        {
            FirstName = "Vip", LastName = "Customer", Address = "Street 1", City = "Sofia",
            Country = "Bulgaria", Phone = "+359 888 123456", Email = "vip@example.test"
        };
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        var points = new VipPoint
        {
            ClientId = client.Id, Points = monthlyPoints, AddedPoints = addedPoints,
            LastReset = DateTime.Now
        };
        db.VipPoints.Add(points);
        db.VipCarRecords.Add(new VipCarRecord
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", Color = "BLUE", Year = 2020, ClientId = client.Id
        });
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", IsVip = true,
            EntryTime = DateTime.Now.AddHours(-1), ParkingSpaceId = 1
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();

        var result = await new ParkingService(db).CheckOutAsync(car.Id, 60, 2);

        Assert.True(result.ok);
        db.ChangeTracker.Clear();
        car = await db.Cars.SingleAsync();
        Assert.Equal(expectedUsedPoint, car.UsedPoint);
        Assert.Equal(expectedMonthlyPoints, (await db.VipPoints.SingleAsync()).Points);
        Assert.Equal(expectedAddedPoints, (await db.VipPoints.SingleAsync()).AddedPoints);
        Assert.Equal(expectedUsedPoint ? 0m : 1.20m, car.Price);
    }

    [Fact]
    public async Task Vip_free_stay_does_not_use_point_and_added_minutes_are_charged()
    {
        await using var db = CreateDb();
        var client = new Client
        {
            FirstName = "Vip", LastName = "Customer", Address = "Street 1", City = "Sofia",
            Country = "Bulgaria", Phone = "+359 888 123456", Email = "vip@example.test"
        };
        db.Clients.Add(client);
        await db.SaveChangesAsync();
        db.VipPoints.Add(new VipPoint
        {
            ClientId = client.Id, Points = 1, LastReset = DateTime.Now
        });
        db.VipCarRecords.Add(new VipCarRecord
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", Color = "BLUE", Year = 2020, ClientId = client.Id
        });
        var freeCar = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", IsVip = true,
            EntryTime = DateTime.UtcNow.AddMinutes(-10), ParkingSpaceId = 1
        };
        db.Cars.Add(freeCar);
        await db.SaveChangesAsync();

        var service = new ParkingService(db);
        Assert.True((await service.CheckOutAsync(freeCar.Id, 10)).ok);
        Assert.False(freeCar.UsedPoint);
        Assert.Equal(1, (await db.VipPoints.SingleAsync()).Points);
        Assert.Equal(0m, freeCar.Price);

        var chargedCar = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", IsVip = true,
            EntryTime = DateTime.UtcNow.AddMinutes(-60), ParkingSpaceId = 2
        };
        db.Cars.Add(chargedCar);
        await db.SaveChangesAsync();
        Assert.True((await service.CheckOutAsync(chargedCar.Id, 60, additionalMinutes: 10)).ok);
        Assert.True(chargedCar.UsedPoint);
        Assert.Equal(0.20m, chargedCar.Price);
    }

    [Fact]
    public async Task Manual_barrier_opens_for_completed_record_once_and_closes_after_selected_time()
    {
        await using var db = CreateDb();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", EntryTime = DateTime.Now.AddHours(-1),
            ReleaseTime = DateTime.Now, ParkingSpaceId = 1
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();
        var service = new ParkingService(db);

        var result = await service.OpenManualBarrierAsync(car.Id, 3);

        Assert.True(result.ok);
        Assert.True(car.AdminManualBarrierOpenedAtUtc.HasValue);
        Assert.True(car.AdminBarrierOpenUntilUtc > DateTime.UtcNow.AddMinutes(2));
        Assert.False((await service.OpenManualBarrierAsync(car.Id, 3)).ok);
        Assert.False((await service.OpenManualBarrierAsync(car.Id, 0)).ok);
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
        Assert.Equal("HONDA", car.Model);
    }

    [Fact]
    public async Task Customer_cannot_park_vip_vehicle_and_is_limited_to_twelve_active_cars()
    {
        await using var db = CreateDb();
        var owner = new ApplicationUser { UserName = "limited", Email = "limited@example.test" };
        db.Users.Add(owner);
        var client = new Client
        {
            FirstName = "Vip", LastName = "Customer", Address = "Street 1", City = "Sofia",
            Country = "Bulgaria", Phone = "+359 888 123456", Email = "vip@example.test"
        };
        db.Clients.Add(client);
        db.VipCarRecords.Add(new VipCarRecord
        {
            Vehicle = "CA1234AB", Model = "TOYOTA", Color = "BLUE", Year = 2020, Client = client
        });
        for (var i = 0; i < ParkingService.MaximumActiveCarsPerUser; i++)
        {
            db.Cars.Add(new Car
            {
                Vehicle = $"CB{i:000000}", Model = "CAR", EntryTime = DateTime.UtcNow,
                ParkingSpaceId = i + 1, Owner = owner
            });
        }
        await db.SaveChangesAsync();

        var service = new ParkingService(db);
        var vipResult = await service.ParkCarAsync(
            new ParkCarViewModel { Vehicle = "CA1234AB", Model = "TOYOTA", SpaceId = 99 }, owner.Id);
        var limitResult = await service.ParkCarAsync(
            new ParkCarViewModel { Vehicle = "CC1234AB", Model = "HONDA", SpaceId = 99 }, owner.Id);

        Assert.False(vipResult.ok);
        Assert.Contains("VIP client", vipResult.msg);
        Assert.False(limitResult.ok);
        Assert.Contains("12", limitResult.msg);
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

    // A customer car parked for one hour (1.20 €) whose payment was requested and approved by an administrator.
    private static async Task<Car> AddPaidCustomerCarAsync(ParkoDbContext db)
    {
        var owner = new ApplicationUser { UserName = "customer", Email = "customer@example.test" };
        db.Users.Add(owner);
        await db.SaveChangesAsync();
        var car = new Car
        {
            Vehicle = "CA1234AB", Model = "Toyota", EntryTime = DateTime.UtcNow.AddHours(-1),
            ParkingSpaceId = 1, OwnerUserId = owner.Id
        };
        db.Cars.Add(car);
        await db.SaveChangesAsync();

        var service = new ParkingService(db);
        Assert.True((await service.RequestPaymentAsync(car.Id, owner.Id, "CARD")).ok);
        db.ChangeTracker.Clear();
        Assert.True((await service.ApprovePaymentRequestAsync(car.Id)).ok);
        db.ChangeTracker.Clear();
        return car;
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
