using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Parko.Data;
using Parko.Models;
using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class AccountServiceTests
{
    [Theory]
    [InlineData(" ", "mail@example.test", "password")]
    [InlineData("user", " ", "password")]
    [InlineData("user", "mail@example.test", " ")]
    public async Task Register_requires_username_email_and_password(string user, string email, string password)
    {
        var users = CreateUserManager();
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        var result = await service.RegisterAsync(user, email, password);

        Assert.False(result.Succeeded);
        Assert.Equal("InvalidInput", Assert.Single(result.Errors).Code);
        users.Verify(manager => manager.CreateAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Register_trims_account_details_and_assigns_user_role()
    {
        var users = CreateUserManager();
        ApplicationUser? created = null;
        users.Setup(manager => manager.CreateAsync(It.IsAny<ApplicationUser>(), "secret"))
            .Callback<ApplicationUser, string>((user, _) => created = user).ReturnsAsync(IdentityResult.Success);
        users.Setup(manager => manager.AddToRoleAsync(It.IsAny<ApplicationUser>(), IdentitySeeder.UserRole))
            .ReturnsAsync(IdentityResult.Success);
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        var result = await service.RegisterAsync("  sam  ", " sam@example.test ", "secret");

        Assert.True(result.Succeeded);
        Assert.Equal("sam", created!.UserName);
        Assert.Equal("sam@example.test", created.Email);
    }

    [Fact]
    public async Task Register_returns_creation_errors_without_assigning_role()
    {
        var users = CreateUserManager();
        var failure = IdentityResult.Failed(new IdentityError { Code = "Duplicate", Description = "Already exists" });
        users.Setup(manager => manager.CreateAsync(It.IsAny<ApplicationUser>(), "secret")).ReturnsAsync(failure);
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        var result = await service.RegisterAsync("sam", "sam@example.test", "secret");

        Assert.Same(failure, result);
        users.Verify(manager => manager.AddToRoleAsync(It.IsAny<ApplicationUser>(), It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Register_removes_account_when_role_assignment_fails()
    {
        var users = CreateUserManager();
        var roleFailure = IdentityResult.Failed(new IdentityError { Description = "Role missing" });
        users.Setup(manager => manager.CreateAsync(It.IsAny<ApplicationUser>(), "secret")).ReturnsAsync(IdentityResult.Success);
        users.Setup(manager => manager.AddToRoleAsync(It.IsAny<ApplicationUser>(), IdentitySeeder.UserRole)).ReturnsAsync(roleFailure);
        users.Setup(manager => manager.DeleteAsync(It.IsAny<ApplicationUser>())).ReturnsAsync(IdentityResult.Success);
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        var result = await service.RegisterAsync("sam", "sam@example.test", "secret");

        Assert.Same(roleFailure, result);
        users.Verify(manager => manager.DeleteAsync(It.IsAny<ApplicationUser>()), Times.Once);
    }

    [Fact]
    public async Task Register_throws_when_failed_role_assignment_leaves_account_behind()
    {
        var users = CreateUserManager();
        users.Setup(manager => manager.CreateAsync(It.IsAny<ApplicationUser>(), "secret")).ReturnsAsync(IdentityResult.Success);
        users.Setup(manager => manager.AddToRoleAsync(It.IsAny<ApplicationUser>(), IdentitySeeder.UserRole))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Role missing" }));
        users.Setup(manager => manager.DeleteAsync(It.IsAny<ApplicationUser>()))
            .ReturnsAsync(IdentityResult.Failed(new IdentityError { Description = "Delete failed" }));
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RegisterAsync("sam", "sam@example.test", "secret"));
    }

    [Theory]
    [InlineData(" ", "password")]
    [InlineData("user", " ")]
    public async Task Login_rejects_missing_credentials(string login, string password)
    {
        var users = CreateUserManager();
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        Assert.Equal(SignInResult.Failed, await service.LoginAsync(login, password, false));
        users.Verify(manager => manager.FindByNameAsync(It.IsAny<string>()), Times.Never);
    }

    [Fact]
    public async Task Login_looks_up_username_then_email_and_fails_for_unknown_user()
    {
        var users = CreateUserManager();
        users.Setup(manager => manager.FindByNameAsync("person@example.test")).ReturnsAsync((ApplicationUser?)null);
        users.Setup(manager => manager.FindByEmailAsync("person@example.test")).ReturnsAsync((ApplicationUser?)null);
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());

        Assert.Equal(SignInResult.Failed, await service.LoginAsync(" person@example.test ", "password", true));
        users.Verify(manager => manager.FindByEmailAsync("person@example.test"), Times.Once);
    }

    [Fact]
    public async Task Login_signs_in_a_user_found_by_username()
    {
        var users = CreateUserManager();
        var user = new ApplicationUser { UserName = "sam" };
        users.Setup(manager => manager.FindByNameAsync("sam")).ReturnsAsync(user);
        var signIn = CreateMockSignInManager(users.Object);
        signIn.Setup(manager => manager.PasswordSignInAsync(user, "secret", true, true))
            .ReturnsAsync(SignInResult.Success);
        var service = new AccountService(users.Object, signIn.Object, CreateDb());

        Assert.Equal(SignInResult.Success, await service.LoginAsync(" sam ", "secret", true));
        signIn.Verify(manager => manager.PasswordSignInAsync(user, "secret", true, true), Times.Once);
    }

    [Fact]
    public async Task Logout_signs_out_current_user()
    {
        var users = CreateUserManager();
        var signIn = CreateMockSignInManager(users.Object);
        signIn.Setup(manager => manager.SignOutAsync()).Returns(Task.CompletedTask);
        var service = new AccountService(users.Object, signIn.Object, CreateDb());

        await service.LogoutAsync();

        signIn.Verify(manager => manager.SignOutAsync(), Times.Once);
    }

    [Fact]
    public async Task Close_account_returns_not_found_or_invalid_password_for_bad_input()
    {
        var users = CreateUserManager();
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());
        Assert.Equal(AccountClosureResult.NotFound, await service.CloseAccountAsync(" ", "password"));
        Assert.Equal(AccountClosureResult.InvalidPassword, await service.CloseAccountAsync("id", " "));
        Assert.Equal(AccountClosureResult.NotFound, await service.CloseAccountAsync("missing", "password"));
    }

    [Fact]
    public async Task Close_account_protects_administrator_and_rejects_wrong_password()
    {
        var users = CreateUserManager();
        var user = new ApplicationUser { Id = "owner" };
        users.Setup(manager => manager.FindByIdAsync("owner")).ReturnsAsync(user);
        users.Setup(manager => manager.IsInRoleAsync(user, IdentitySeeder.AdministratorRole)).ReturnsAsync(true);
        var service = new AccountService(users.Object, CreateSignInManager(users.Object), CreateDb());
        Assert.Equal(AccountClosureResult.Administrator, await service.CloseAccountAsync("owner", "password"));

        users.Setup(manager => manager.IsInRoleAsync(user, IdentitySeeder.AdministratorRole)).ReturnsAsync(false);
        users.Setup(manager => manager.CheckPasswordAsync(user, "wrong")).ReturnsAsync(false);
        Assert.Equal(AccountClosureResult.InvalidPassword, await service.CloseAccountAsync("owner", "wrong"));
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object, Options.Create(new IdentityOptions()), new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(), Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(), new IdentityErrorDescriber(), null!,
            Mock.Of<ILogger<UserManager<ApplicationUser>>>());
    }

    private static SignInManager<ApplicationUser> CreateSignInManager(UserManager<ApplicationUser> users)
        => new(users, Mock.Of<IHttpContextAccessor>(), Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()), Mock.Of<ILogger<SignInManager<ApplicationUser>>>(),
            Mock.Of<IAuthenticationSchemeProvider>(), Mock.Of<IUserConfirmation<ApplicationUser>>());

    private static Mock<SignInManager<ApplicationUser>> CreateMockSignInManager(UserManager<ApplicationUser> users)
        => new(users, Mock.Of<IHttpContextAccessor>(), Mock.Of<IUserClaimsPrincipalFactory<ApplicationUser>>(),
            Options.Create(new IdentityOptions()), Mock.Of<ILogger<SignInManager<ApplicationUser>>>(),
            Mock.Of<IAuthenticationSchemeProvider>(), Mock.Of<IUserConfirmation<ApplicationUser>>());

    private static ParkoDbContext CreateDb()
    {
        var options = new DbContextOptionsBuilder<ParkoDbContext>().UseSqlite("Data Source=:memory:").Options;
        var db = new ParkoDbContext(options);
        db.Database.OpenConnection();
        ((Microsoft.Data.Sqlite.SqliteConnection)db.Database.GetDbConnection()).CreateFunction<string?, int>(
            "DATALENGTH", value => value is null ? 0 : System.Text.Encoding.Unicode.GetByteCount(value));
        db.Database.EnsureCreated();
        return db;
    }
}
