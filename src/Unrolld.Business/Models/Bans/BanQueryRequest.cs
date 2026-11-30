using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.Bans;

public class BanQueryRequest : PagedRequest
{
    public string? TargetUserId { get; set; }

    public string? IssuerUserId { get; set; }

    public bool ActiveOnly { get; set; } = false;
}
