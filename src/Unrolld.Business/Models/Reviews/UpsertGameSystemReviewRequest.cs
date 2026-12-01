using System.ComponentModel.DataAnnotations;
using Unrolld.Business.Models.Common;

namespace Unrolld.Business.Models.Reviews;

public class UpsertGameSystemReviewRequest
{
    [Required]
    public Guid? GameSystemId { get; set; }

    [Range(1, 5)]
    public int Score { get; set; }

    [MaxLength(2000)]
    [NoNullByte]
    public string? Body { get; set; }
}
