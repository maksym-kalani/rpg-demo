using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.Reviews;

public class GameSystemReviewQueryRequest : PagedRequest
{
    public Guid? GameSystemId { get; set; }

    [NoNullByte]
    public string? UserId { get; set; }
}
