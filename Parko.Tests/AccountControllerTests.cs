using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using MyTested.AspNetCore.Mvc;
using Parko.Controllers;
using Parko.Models;
using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class AccountControllerTests
{
    [Fact]
    public void Login_returns_the_login_view_and_model()
        => MyController<AccountController>
            .Instance(instance => instance
                .WithDependencies(Mock.Of<IAccountService>(), CreateUserManager().Object))
            .Calling(controller => controller.Login((string?)null))
            .ShouldReturn()
            .View(result => result
                .WithModelOfType<LoginViewModel>()
                .Passing(model => Assert.Null(model.ReturnUrl)));

    [Fact]
    public void Register_returns_the_registration_view_and_model()
        => MyController<AccountController>
            .Instance(instance => instance
                .WithDependencies(Mock.Of<IAccountService>(), CreateUserManager().Object))
            .Calling(controller => controller.Register())
            .ShouldReturn()
            .View(result => result
                .WithModelOfType<RegisterViewModel>());

    [Fact]
    public async Task Login_redirects_to_a_local_return_url_after_success()
    {
        var accountService = new Mock<IAccountService>();
        accountService.Setup(service => service.LoginAsync("sam", "secret", false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        var users = CreateUserManager();
        users.Setup(manager => manager.FindByNameAsync("sam")).ReturnsAsync((ApplicationUser?)null);
        users.Setup(manager => manager.FindByEmailAsync("sam")).ReturnsAsync((ApplicationUser?)null);
        var controller = new AccountController(accountService.Object, users.Object);
        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(helper => helper.IsLocalUrl("/Parking/Index")).Returns(true);
        controller.Url = urlHelper.Object;

        var result = await controller.Login(new LoginViewModel
        {
            Login = "sam",
            Password = "secret",
            ReturnUrl = "/Parking/Index"
        });

        var redirect = Assert.IsType<LocalRedirectResult>(result);
        Assert.Equal("/Parking/Index", redirect.Url);
        Assert.True((bool)controller.TempData["ShowParkingCountdown"]!);
    }

    [Fact]
    public async Task Login_ignores_external_return_url_after_success()
    {
        var accountService = new Mock<IAccountService>();
        accountService.Setup(service => service.LoginAsync("sam", "secret", false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        var users = CreateUserManager();
        users.Setup(manager => manager.FindByNameAsync("sam")).ReturnsAsync((ApplicationUser?)null);
        users.Setup(manager => manager.FindByEmailAsync("sam")).ReturnsAsync((ApplicationUser?)null);
        var controller = new AccountController(accountService.Object, users.Object);
        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());
        var urlHelper = new Mock<IUrlHelper>();
        urlHelper.Setup(helper => helper.IsLocalUrl("https://example.com")).Returns(false);
        controller.Url = urlHelper.Object;

        var result = await controller.Login(new LoginViewModel
        {
            Login = "sam", Password = "secret", ReturnUrl = "https://example.com"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
    }

    private static Mock<UserManager<ApplicationUser>> CreateUserManager()
    {
        var store = new Mock<IUserStore<ApplicationUser>>();
        return new Mock<UserManager<ApplicationUser>>(
            store.Object,
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            Array.Empty<IUserValidator<ApplicationUser>>(),
            Array.Empty<IPasswordValidator<ApplicationUser>>(),
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            Mock.Of<ILogger<UserManager<ApplicationUser>>>());
    }
}
