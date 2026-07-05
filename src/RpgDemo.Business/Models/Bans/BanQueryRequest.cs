namespace RpgDemo.Business.Models.Bans;

public class BanQueryRequest
{
    public string? TargetUserId { get; set; }

    public string? IssuerUserId { get; set; }

    public bool ActiveOnly { get; set; } = false;

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
