using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.GameSystem;

public class GameSystemQueryRequest : PagedRequest
{
    public string? Name { get; set; }
}
