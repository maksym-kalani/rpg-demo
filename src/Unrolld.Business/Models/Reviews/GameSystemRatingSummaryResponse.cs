namespace Unrolld.Business.Models.Reviews;

public class GameSystemRatingSummaryResponse
{
    public Guid GameSystemId { get; set; }
    public double AverageScore { get; set; }
    public int ReviewCount { get; set; }
}
