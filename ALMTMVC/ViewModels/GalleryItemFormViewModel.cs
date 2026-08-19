using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ALMTMVC.ViewModels;

public class GalleryItemFormViewModel
{
    public int Id { get; set; }

    // ==========================================
    // PROJECT INFORMATION
    // ==========================================

    [Required(ErrorMessage = "Please enter a project title.")]
    [StringLength(
        150,
        ErrorMessage = "The title cannot exceed 150 characters.")]
    [Display(Name = "Project title")]
    public string Title { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please select a category.")]
    [StringLength(50)]
    public string Category { get; set; } = string.Empty;

    [StringLength(
        500,
        ErrorMessage = "The description cannot exceed 500 characters.")]
    public string? Description { get; set; }

    [StringLength(
        200,
        ErrorMessage = "The location cannot exceed 200 characters.")]
    [Display(Name = "Project location")]
    public string? Location { get; set; }

    // ==========================================
    // IMAGE
    // ==========================================

    [Display(Name = "Project image")]
    public IFormFile? ImageFile { get; set; }

    [StringLength(200)]
    [Display(Name = "Image alt text")]
    public string? ImageAltText { get; set; }

    public string? ExistingImagePath { get; set; }

    // ==========================================
    // DISPLAY SETTINGS
    // ==========================================

    [Display(Name = "Publish on gallery")]
    public bool IsPublished { get; set; } = true;

    [Display(Name = "Featured project")]
    public bool IsFeatured { get; set; }

    [Range(
        0,
        9999,
        ErrorMessage = "Display order must be between 0 and 9999.")]
    [Display(Name = "Display order")]
    public int DisplayOrder { get; set; }
}