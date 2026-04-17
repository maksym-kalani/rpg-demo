using System.ComponentModel.DataAnnotations;

namespace RpgDemo.Business.Models;

public class GameSystemModel
{
    public Guid Id { get; set; }

    [Required]
    public string Name { get; set; } = default!;
    public string? Description { get; set; }
    public string? CoverImageUrl { get; set; }
    public DateTime CreatedAt { get; set; }
}