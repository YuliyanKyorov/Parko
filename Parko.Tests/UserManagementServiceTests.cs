using Microsoft.AspNetCore.Identity;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Parko.Data;
using Parko.Models;
using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class UserManagementServiceTests
{
    [Fact]
    public async Task Registered_users_excludes_administrators_and_orders_by_name()
    {
        await using var db = CreateDb();
        var administrator = new ApplicationUser { UserName = "zadmin", Email = "admin@example.test" };
        var userB = new ApplicationUser { UserName = "b-user", Email = "b@example.test" };
        var userA = new ApplicationUser { UserName = "a-user", Email = "a@example.test" };
        db.Users.AddRange(administrator, userB, userA);
        await db.SaveChangesAsync();
        var manager = CreateUserManager(db);
        manager.Setup(m => m.GetUsersInRoleAsync(IdentitySeeder.AdministratorRole))
            .ReturnsAsync(new List<ApplicationUser> { administrator });

        var result = await new UserManagementService(manager.Object, db).GetRegisteredUsersAsync();

        Assert.Equal(new[] { "a-user", "b-user" }, result.Select(user => user.UserName));
        Assert.DoesNotContain(result, user => user.Id == administrator.Id);
    }

    [Fact]
    public async Task Delete_user_handles_missing_admin_and_parked_accounts()
    {
        await using var db = CreateDb();
        var administrator = new ApplicationUser { UserName = "admin", Email = "admin@example.test" };
        var owner = new ApplicationUser { UserName = "owner", Email = "owner@example.test" };
        db.Users.AddRange(administrator, owner);
        await db.SaveChangesAsync();
        db.Cars.Add(new Car
        {
            Vehicle = "CA1234AB", Model = "Car", EntryTime = DateTime.Now,
            ParkingSpaceId = 1, OwnerUserId = owner.Id
        });
        await db.SaveChangesAsync();
        var manager = CreateUserManager(db);
        manager.Setup(m => m.FindByIdAsync(administrator.Id)).ReturnsAsync(administrator);
        manager.Setup(m => m.FindByIdAsync(owner.Id)).ReturnsAsync(owner);
        manager.Setup(m => m.IsInRoleAsync(administrator, IdentitySeeder.AdministratorRole)).ReturnsAsync(true);
        manager.Setup(m => m.IsInRoleAsync(owner, IdentitySeeder.AdministratorRole)).ReturnsAsync(false);
        var service = new UserManagementService(manager.Object, db);

        Assert.Equal(UserDeletionResult.NotFound, await service.DeleteUserAsync(" "));
        Assert.Equal(UserDeletionResult.NotFound, await service.DeleteUserAsync("missing"));
        Assert.Equal(UserDeletionResult.Administrator, await service.DeleteUserAsync(administrator.Id));
        Assert.Equal(UserDeletionResult.CarStillParked, await service.DeleteUserAsync(owner.Id));
    }

    [Fact]
    public async Task Delete_user_returns_deleted_or_failed_from_identity_result()
    {
        await using var db = CreateDb();
        var user = new ApplicationUser { UserName = "customer", Email = "customer@example.test" };
        db.Users.Add(user);
        await db.SaveChangesAsync();
        var manager = CreateUserManager(db);
        manager.Setup(m => m.FindByIdAsync(user.Id)).ReturnsAsync(user);
        manager.Setup(m => m.IsInRoleAsync(user, IdentitySeeder.AdministratorRole)).ReturnsAsync(false);
        manager.Setup(m => m.DeleteAsync(user)).ReturnsAsync(IdentityResult.Success);
        var service = new UserManagementService(manager.Object, db);

        Assert.Equal(UserDeletionResult.Deleted, await service.DeleteUserAsync(user.Id));
        manager.Setup(m => m.DeleteAsync(user)).ReturnsAsync(IdentityResult.Failed(new IdentityError()));
        Assert.Equal(UserDeletionResult.Failed, await service.DeleteUserAsync(user.Id));
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager(ParkoDbContext db)
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        var manager = new Mock<UserManager<ApplicationUser>>(
            store.Object, Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(), Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
            Mock.Of<ILogger<UserManager<ApplicationUser>>>());
        manager.SetupGet(m => m.Users).Returns(db.Users);
        return manager;
    }

    private static ParkoDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ParkoDbContext>().UseSqlite("Data Source=:memory:").Options;
        var db = new ParkoDbContext(options);
        db.Database.OpenConnection();
        ((SqliteConnection)db.Database.GetDbConnection()).CreateFunction<string?, int>(
            "DATALENGTH", value => value is null ? 0 : System.Text.Encoding.Unicode.GetByteCount(value));
        db.Database.EnsureCreated();
        return db;
    }
}
