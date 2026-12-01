namespace Unrolld.Data.Entities;

public class GameSystemReview
{
    public Guid Id { get; set; }
    public Guid GameSystemId { get; set; }
    public GameSystem GameSystem { get; set; } = default!;
    public string UserId { get; set; } = default!;
    public AppUser User { get; set; } = default!;
    public int Score { get; set; }
    public string? Body { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
