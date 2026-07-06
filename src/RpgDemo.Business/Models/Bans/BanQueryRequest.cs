using RpgDemo.Business.Models.Common;

namespace RpgDemo.Business.Models.Bans;

public class BanQueryRequest : PagedRequest
{
    public string? TargetUserId { get; set; }

    public string? IssuerUserId { get; set; }

    public bool ActiveOnly { get; set; } = false;
}
