using Parko.Models;

namespace Parko.Services;

public interface IUserManagementService
{
    Task<PagedList<RegisteredUserViewModel>> GetRegisteredUsersAsync(string? search = null, int pageNumber = 1);

    Task<UserDeletionResult> DeleteUserAsync(string userId);
}

public enum UserDeletionResult
{
    Deleted,
    NotFound,
    Administrator,
    CarStillParked,
    Failed
}
