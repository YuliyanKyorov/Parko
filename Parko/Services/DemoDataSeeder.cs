using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Parko.Data;
using Parko.Models;

namespace Parko.Services;

// Fills an EMPTY database with sample users, VIP clients, parked cars, completed
// visits and cash register reports so every screen of the application has data.
// It is called from Program.cs in the Development environment only.
public static class DemoDataSeeder
{
    public const string DemoPassword = "Demo123!";

    public static async Task<bool> SeedAsync(ParkoDbContext db, UserManager<ApplicationUser> userManager)
    {
        // Never touch a database that already contains business data.
        if (await db.Clients.AnyAsync() || await db.Cars.AnyAsync() || await db.CashRegisterPayments.AnyAsync())
        {
            return false;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        var now = DateTime.UtcNow;

        // ---------- Customer accounts ----------
        var ivan = await EnsureUserAsync(userManager, "ivan.petrov", "ivan.petrov@parko.local");
        var maria = await EnsureUserAsync(userManager, "maria.georgieva", "maria.georgieva@parko.local");
        var georgi = await EnsureUserAsync(userManager, "georgi.dimitrov", "georgi.dimitrov@parko.local");
        await EnsureUserAsync(userManager, "anna.ivanova", "anna.ivanova@parko.local");

        // ---------- VIP clients, their vehicles and points ----------
        var vipReset = DateTime.Now; // VIP points use local time, like the rest of the VIP logic.
        db.Clients.AddRange(
            new Client
            {
                FirstName = "Petar",
                LastName = "Stoyanov",
                Address = "bul. Vitosha 45",
                City = "Sofia",
                Country = "Bulgaria",
                Phone = "+359888123456",
                Email = "petar.stoyanov@example.com",
                VipPoint = new VipPoint { Plan = VipSubscriptionPlan.Vip80, Points = 74, AddedPoints = 0, LastReset = vipReset },
                VipCarRecords =
                {
                    new VipCarRecord { Vehicle = "CB1234KA", Model = "BMW X5", Color = "Black", Year = 2021 }
                }
            },
            new Client
            {
                FirstName = "Elena",
                LastName = "Koleva",
                Address = "ul. Knyaz Boris I 12",
                City = "Plovdiv",
                Country = "Bulgaria",
                Phone = "+359877234567",
                Email = "elena.koleva@example.com",
                VipPoint = new VipPoint { Plan = VipSubscriptionPlan.Vip60, Points = 57, AddedPoints = 10, LastReset = vipReset },
                VipCarRecords =
                {
                    new VipCarRecord { Vehicle = "PB5678MH", Model = "AUDI A4", Color = "Silver", Year = 2019 },
                    new VipCarRecord { Vehicle = "PB9012TX", Model = "VW GOLF", Color = "Blue", Year = 2017 }
                }
            },
            new Client
            {
                // Only 3 points left: the administrator sees the low-points alert on the VIP page.
                FirstName = "Nikolay",
                LastName = "Todorov",
                Address = "ul. Slivnitsa 8",
                City = "Varna",
                Country = "Bulgaria",
                Phone = "+359899345678",
                Email = "nikolay.todorov@example.com",
                VipPoint = new VipPoint
                {
                    Plan = VipSubscriptionPlan.Vip40,
                    Points = 3,
                    AddedPoints = 0,
                    LastReset = vipReset,
                    LowPointsAlertPending = true,
                    LowPointsAlertSent = true
                },
                VipCarRecords =
                {
                    new VipCarRecord { Vehicle = "CA4455HP", Model = "MERCEDES C220", Color = "White", Year = 2020 }
                }
            },
            new Client
            {
                // Monthly points are used up; permanent "VIP Adding" points are spent next.
                FirstName = "Desislava",
                LastName = "Marinova",
                Address = "ul. Aleksandrovska 31",
                City = "Burgas",
                Country = "Bulgaria",
                Phone = "+359878456789",
                Email = "desislava.marinova@example.com",
                VipPoint = new VipPoint { Plan = VipSubscriptionPlan.Vip40, Points = 0, AddedPoints = 6, LastReset = vipReset },
                VipCarRecords =
                {
                    new VipCarRecord { Vehicle = "E7788KM", Model = "TOYOTA YARIS", Color = "Red", Year = 2018 }
                }
            });

        // ---------- Cash register: close the empty seeded report and open a new one ----------
        var previousShift = await db.CashRegisterShifts.FirstOrDefaultAsync(shift => shift.ClosedAt == null);
        if (previousShift == null)
        {
            previousShift = new CashRegisterShift { StartedAt = now.AddDays(-7) };
            db.CashRegisterShifts.Add(previousShift);
        }

        previousShift.ClosedAt = now.AddDays(-1);
        await db.SaveChangesAsync(); // Save first: only one shift may be open at a time.

        var currentShift = new CashRegisterShift { StartedAt = previousShift.ClosedAt!.Value };
        db.CashRegisterShifts.Add(currentShift);
        await db.SaveChangesAsync();

        // ---------- Completed visits: previous (closed) report ----------
        AddVisit(db, previousShift, "CA5151BH", "OPEL CORSA", ivan, 9, now.AddDays(-2), 300, "CASH");
        AddVisit(db, previousShift, "A3003MM", "SKODA OCTAVIA", georgi, 22, now.AddDays(-3), 95, "CARD");
        AddVisit(db, previousShift, "K2020OO", "FIAT PUNTO", null, 27, now.AddDays(-4), 1500, "CASH");

        // ---------- Completed visits: current report (today) ----------
        AddVisit(db, currentShift, "CA5151BH", "OPEL CORSA", ivan, 9, now.AddMinutes(-600), 130, "PAY");
        AddVisit(db, currentShift, "PB6262TH", "HONDA JAZZ", maria, 18, now.AddMinutes(-420), 45, "SMS");
        AddVisit(db, currentShift, "E1111PP", "RENAULT CLIO", null, 27, now.AddMinutes(-300), 70, "CASH");
        AddVisit(db, currentShift, "B7777CH", "BMW 320D", null, 33, now.AddMinutes(-500), 480, "CASH");
        AddVisit(db, currentShift, "CB1234KA", "BMW X5", null, 40, now.AddMinutes(-400), 200, "CASH", isVip: true);

        // ---------- Vehicles that are parked right now ----------
        // Regular customer car, no payment request yet.
        db.Cars.Add(new Car
        {
            Vehicle = "CA1001BP",
            Model = "OPEL ASTRA",
            EntryTime = now.AddMinutes(-95),
            ParkingSpaceId = 5,
            OwnerUserId = ivan.Id
        });

        // Customer car with a pending CARD payment request (the administrator can approve or decline it).
        db.Cars.Add(new Car
        {
            Vehicle = "PB2002KH",
            Model = "HONDA CIVIC",
            EntryTime = now.AddMinutes(-40),
            ParkingSpaceId = 14,
            OwnerUserId = maria.Id,
            PaymentRequestMethod = "CARD",
            PaymentRequestedAt = now.AddMinutes(-3)
        });

        // Customer car whose SMS payment was confirmed: waiting for the barrier to be opened and closed.
        var confirmedEntry = now.AddMinutes(-250);
        var confirmedAt = now.AddMinutes(-5);
        var confirmedAmount = ParkingPricing.Calculate((confirmedAt - confirmedEntry).TotalMinutes);
        db.Cars.Add(new Car
        {
            Vehicle = "A3003MM",
            Model = "SKODA OCTAVIA",
            EntryTime = confirmedEntry,
            ParkingSpaceId = 22,
            OwnerUserId = georgi.Id,
            PaymentRequestMethod = "SMS",
            PaymentRequestedAt = now.AddMinutes(-7),
            PaymentConfirmedAt = confirmedAt,
            Price = confirmedAmount
        });
        db.CashRegisterPayments.Add(new CashRegisterPayment
        {
            CashRegisterShift = currentShift,
            Vehicle = "A3003MM",
            Model = "SKODA OCTAVIA",
            UserName = georgi.UserName,
            Amount = confirmedAmount,
            PaymentMethod = "SMS",
            PaidAt = confirmedAt
        });
        currentShift.Total += confirmedAmount;

        // Walk-in car registered by an administrator (no customer account).
        db.Cars.Add(new Car
        {
            Vehicle = "X9090CH",
            Model = "FORD FIESTA",
            EntryTime = now.AddMinutes(-20),
            ParkingSpaceId = 31
        });

        // VIP vehicles: checked out by an administrator, a point is used only when a fee applies.
        db.Cars.Add(new Car
        {
            Vehicle = "CB1234KA",
            Model = "BMW X5",
            EntryTime = now.AddMinutes(-180),
            ParkingSpaceId = 40,
            IsVip = true
        });
        db.Cars.Add(new Car
        {
            Vehicle = "PB5678MH",
            Model = "AUDI A4",
            EntryTime = now.AddMinutes(-30),
            ParkingSpaceId = 41,
            IsVip = true
        });

        await db.SaveChangesAsync();
        await transaction.CommitAsync();

        Console.WriteLine(
            $"Demo data created. Customer logins: ivan.petrov, maria.georgieva, georgi.dimitrov, anna.ivanova (password: {DemoPassword}).");
        return true;
    }

    private static async Task<ApplicationUser> EnsureUserAsync(
        UserManager<ApplicationUser> userManager,
        string userName,
        string email)
    {
        var user = await userManager.FindByNameAsync(userName);
        if (user != null)
        {
            return user;
        }

        user = new ApplicationUser { UserName = userName, Email = email, EmailConfirmed = true };
        var createResult = await userManager.CreateAsync(user, DemoPassword);
        EnsureSucceeded(createResult, $"creating the demo user '{userName}'");

        var roleResult = await userManager.AddToRoleAsync(user, IdentitySeeder.UserRole);
        EnsureSucceeded(roleResult, $"assigning the user role to '{userName}'");
        return user;
    }

    // Adds one completed parking visit and its payment to the given cash register report.
    private static void AddVisit(
        ParkoDbContext db,
        CashRegisterShift shift,
        string plate,
        string model,
        ApplicationUser? owner,
        int spaceId,
        DateTime entry,
        int stayMinutes,
        string method,
        bool isVip = false)
    {
        var leftAt = entry.AddMinutes(stayMinutes);
        var standardFee = ParkingPricing.Calculate(stayMinutes);
        var fee = isVip ? 0m : standardFee;
        var customerPaidByRequest = owner != null && method != "CASH";

        var car = new Car
        {
            Vehicle = plate,
            Model = model,
            EntryTime = entry,
            ParkingSpaceId = spaceId,
            OwnerUserId = owner?.Id,
            IsVip = isVip,
            UsedPoint = isVip && standardFee > 0m,
            Price = fee
        };

        DateTime paidAt;
        if (customerPaidByRequest)
        {
            // Customer flow: payment request -> administrator confirmation -> barrier opened -> barrier closed.
            paidAt = leftAt;
            car.PaymentRequestMethod = method;
            car.PaymentRequestedAt = leftAt.AddMinutes(-2);
            car.PaymentConfirmedAt = leftAt;
            car.PaymentBarrierOpenedAt = leftAt.AddMinutes(1);
            car.ReleaseTime = leftAt.AddMinutes(3);
        }
        else
        {
            // Administrator checkout: the fee is recorded as cash and the barrier opens for 5 minutes.
            paidAt = leftAt;
            car.ReleaseTime = leftAt;
            car.AdminBarrierOpenUntilUtc = leftAt.AddMinutes(5);
        }

        db.Cars.Add(car);
        db.CashRegisterPayments.Add(new CashRegisterPayment
        {
            CashRegisterShift = shift,
            Vehicle = plate,
            Model = model,
            UserName = owner?.UserName,
            Amount = fee,
            PaymentMethod = customerPaidByRequest ? method : "CASH",
            PaidAt = paidAt
        });
        shift.Total += fee;
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Identity failed while {operation}: {string.Join("; ", result.Errors.Select(error => error.Description))}");
        }
    }
}
