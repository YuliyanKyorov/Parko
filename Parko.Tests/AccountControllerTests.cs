using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Moq;
using Parko.Controllers;
using Parko.Models;
using Parko.Services;
using Xunit;

namespace Parko.Tests;

public class AccountControllerTests
{
    [Fact]
    public async Task Login_redirects_to_home_after_success_even_when_return_url_is_provided()
    {
        var accountService = new Mock<IAccountService>();
        accountService.Setup(service => service.LoginAsync("sam", "secret", false))
            .ReturnsAsync(Microsoft.AspNetCore.Identity.SignInResult.Success);
        var controller = new AccountController(accountService.Object);
        controller.TempData = new TempDataDictionary(new DefaultHttpContext(), Mock.Of<ITempDataProvider>());

        var result = await controller.Login(new LoginViewModel
        {
            Login = "sam",
            Password = "secret",
            ReturnUrl = "/Parking/Index"
        });

        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal("Index", redirect.ActionName);
        Assert.Equal("Home", redirect.ControllerName);
        Assert.True((bool)controller.TempData["ShowParkingCountdown"]!);
    }
}
