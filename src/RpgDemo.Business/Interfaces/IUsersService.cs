using RpgDemo.Business.Models.Common;
using RpgDemo.Business.Models.Users;

namespace RpgDemo.Business.Interfaces;

public interface IUsersService
{
    Task<PagedResponse<UserResponse>> QueryAsync(UserQueryRequest request, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
}
