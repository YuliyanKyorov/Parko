using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Parko.Data;
using Parko.Models;

namespace Parko.Services;

public class UserManagementService : IUserManagementService
{
    public const int PageSize = 10;

    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ParkoDbContext _db;

    public UserManagementService(UserManager<ApplicationUser> userManager, ParkoDbContext db)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<PagedList<RegisteredUserViewModel>> GetRegisteredUsersAsync(string? search = null, int pageNumber = 1)
    {
        var administrators = await _userManager.GetUsersInRoleAsync(IdentitySeeder.AdministratorRole);
        var administratorIds = administrators.Select(user => user.Id).ToArray();

        var users = _userManager.Users
            .Where(user => !administratorIds.Contains(user.Id));

        var term = search?.Trim();
        if (!string.IsNullOrEmpty(term))
        {
            users = users.Where(user =>
                (user.UserName != null && user.UserName.Contains(term)) ||
                (user.Email != null && user.Email.Contains(term)));
        }

        var rows = users
            .OrderBy(user => user.UserName)
            .ThenBy(user => user.Id)
            .Select(user => new RegisteredUserViewModel
            {
                Id = user.Id,
                UserName = user.UserName ?? "",
                Email = user.Email
            });

        return await PagedList<RegisteredUserViewModel>.CreateAsync(rows, pageNumber, PageSize);
    }

    public async Task<UserDeletionResult> DeleteUserAsync(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
        {
            return UserDeletionResult.NotFound;
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return UserDeletionResult.NotFound;
        }

        if (await _userManager.IsInRoleAsync(user, IdentitySeeder.AdministratorRole))
        {
            return UserDeletionResult.Administrator;
        }

        if (await _db.Cars.AnyAsync(car => car.OwnerUserId == userId && car.ReleaseTime == null))
        {
            return UserDeletionResult.CarStillParked;
        }

        var result = await _userManager.DeleteAsync(user);
        return result.Succeeded ? UserDeletionResult.Deleted : UserDeletionResult.Failed;
    }
}
