using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.GameSystem;

public class GameSystemQueryRequest : PagedRequest
{
    /// <summary>Case-insensitive contains match on Name.</summary>
    public string? Name { get; set; }
}
