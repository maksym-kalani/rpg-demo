using System.ComponentModel.DataAnnotations;

namespace Unrolld.Business.Models.GameSystem;

public class UpdateGameSystemRequest
{
    [Required]
    [MaxLength(200)]
    public string Name { get; set; } = default!;

    [MaxLength(2000)]
    public string? Description { get; set; }

    [MaxLength(500)]
    public string? CoverImageUrl { get; set; }
}
