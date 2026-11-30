using Unrolld.Business.Models.Common;
using Unrolld.Business.Models.Users;

namespace Unrolld.Business.Interfaces;

public interface IUsersService
{
    Task<PagedResponse<UserResponse>> QueryAsync(UserQueryRequest request, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
}
