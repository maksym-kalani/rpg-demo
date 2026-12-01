namespace Unrolld.Business.Models.Reviews;

public class GameSystemReviewResponse
{
    public Guid Id { get; set; }
    public Guid GameSystemId { get; set; }
    public string UserId { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public bool IsAuthorDeleted { get; set; }
    public int Score { get; set; }
    public string? Body { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
