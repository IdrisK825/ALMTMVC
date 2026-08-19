using System.ComponentModel.DataAnnotations;

namespace ALMTMVC.Models;

public class GalleryItem
{
    public int Id { get; set; }

    // ==========================================
    // PROJECT INFORMATION
    // ==========================================

    [Required]
    [StringLength(150)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [StringLength(50)]
    public string Category { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Description { get; set; }

    [StringLength(200)]
    public string? Location { get; set; }

    // ==========================================
    // IMAGE
    // ==========================================

    [Required]
    [StringLength(500)]
    public string ImagePath { get; set; } = string.Empty;

    [StringLength(200)]
    public string? ImageAltText { get; set; }

    // ==========================================
    // DISPLAY SETTINGS
    // ==========================================

    public bool IsPublished { get; set; } = true;

    public bool IsFeatured { get; set; }

    public int DisplayOrder { get; set; }

    // ==========================================
    // DATES
    // ==========================================

    public DateTime CreatedAtUtc { get; set; } =
        DateTime.UtcNow;

    public DateTime? UpdatedAtUtc { get; set; }
}