using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Models.GameSystem;

public class GameSystemQueryRequest : PagedRequest
{
    /// <summary>Case-insensitive contains match on Name.</summary>
    public string? Name { get; set; }
}
