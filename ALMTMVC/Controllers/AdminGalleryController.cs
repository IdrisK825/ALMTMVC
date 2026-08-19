using ALMTMVC.Data;
using ALMTMVC.Models;
using ALMTMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ALMTMVC.Controllers;

[Authorize(Roles = "Admin")]
public class AdminGalleryController : Controller
{
    private static readonly string[] AllowedCategories =
    {
        "Installation",
        "Modernisation",
        "Maintenance",
        "Components"
    };

    private static readonly string[] AllowedContentTypes =
    {
        "image/jpeg",
        "image/png",
        "image/webp"
    };

    private const long MaxImageSize =
        5 * 1024 * 1024;

    private readonly ApplicationDbContext _context;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<AdminGalleryController> _logger;

    public AdminGalleryController(
        ApplicationDbContext context,
        IWebHostEnvironment environment,
        ILogger<AdminGalleryController> logger)
    {
        _context = context;
        _environment = environment;
        _logger = logger;
    }

    // ==========================================
    // GALLERY MANAGEMENT LIST
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var galleryItems =
            await _context
                .GalleryItems
                .AsNoTracking()
                .OrderBy(item => item.DisplayOrder)
                .ThenByDescending(item => item.CreatedAtUtc)
                .ToListAsync();

        return View(galleryItems);
    }

    // ==========================================
    // CREATE GALLERY ITEM
    // ==========================================

    [HttpGet]
    public IActionResult Create()
    {
        return View(
            new GalleryItemFormViewModel
            {
                IsPublished = true
            });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        GalleryItemFormViewModel model)
    {
        ValidateCategory(model.Category);

        if (model.ImageFile is null)
        {
            ModelState.AddModelError(
                nameof(model.ImageFile),
                "Please select a project image.");
        }
        else
        {
            ValidateImage(
                model.ImageFile,
                nameof(model.ImageFile));
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string imagePath;

        try
        {
            imagePath =
                await SaveImageAsync(
                    model.ImageFile!);
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Gallery image upload failed.");

            ModelState.AddModelError(
                nameof(model.ImageFile),
                "The image could not be uploaded. Please try again.");

            return View(model);
        }

        var galleryItem =
            new GalleryItem
            {
                Title =
                    model.Title.Trim(),

                Category =
                    model.Category.Trim(),

                Description =
                    string.IsNullOrWhiteSpace(
                        model.Description)
                        ? null
                        : model.Description.Trim(),

                Location =
                    string.IsNullOrWhiteSpace(
                        model.Location)
                        ? null
                        : model.Location.Trim(),

                ImagePath =
                    imagePath,

                ImageAltText =
                    string.IsNullOrWhiteSpace(
                        model.ImageAltText)
                        ? model.Title.Trim()
                        : model.ImageAltText.Trim(),

                IsPublished =
                    model.IsPublished,

                IsFeatured =
                    model.IsFeatured,

                DisplayOrder =
                    model.DisplayOrder,

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .GalleryItems
            .Add(galleryItem);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            "The gallery item was created successfully.";

        return RedirectToAction(
            nameof(Index));
    }

    // ==========================================
    // CATEGORY VALIDATION
    // ==========================================

    private void ValidateCategory(
        string? category)
    {
        if (string.IsNullOrWhiteSpace(category) ||
            !AllowedCategories.Contains(category))
        {
            ModelState.AddModelError(
                nameof(GalleryItemFormViewModel.Category),
                "Please select a valid gallery category.");
        }
    }

    // ==========================================
    // IMAGE VALIDATION
    // ==========================================

    private void ValidateImage(
        IFormFile imageFile,
        string modelPropertyName)
    {
        if (imageFile.Length <= 0)
        {
            ModelState.AddModelError(
                modelPropertyName,
                "The selected image is empty.");

            return;
        }

        if (imageFile.Length > MaxImageSize)
        {
            ModelState.AddModelError(
                modelPropertyName,
                "The image cannot exceed 5 MB.");
        }

        if (!AllowedContentTypes.Contains(
            imageFile.ContentType))
        {
            ModelState.AddModelError(
                modelPropertyName,
                "Only JPG, PNG and WebP images are allowed.");
        }

        string extension =
            Path.GetExtension(
                    imageFile.FileName)
                .ToLowerInvariant();

        string[] allowedExtensions =
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

        if (!allowedExtensions.Contains(
            extension))
        {
            ModelState.AddModelError(
                modelPropertyName,
                "The selected file type is not supported.");
        }
    }

    // ==========================================
    // SAVE IMAGE
    // ==========================================

    private async Task<string> SaveImageAsync(
        IFormFile imageFile)
    {
        string extension =
            Path.GetExtension(
                    imageFile.FileName)
                .ToLowerInvariant();

        string generatedFileName =
            $"{Guid.NewGuid():N}{extension}";

        string uploadDirectory =
            Path.Combine(
                _environment.WebRootPath,
                "uploads",
                "gallery");

        Directory.CreateDirectory(
            uploadDirectory);

        string fullPath =
            Path.Combine(
                uploadDirectory,
                generatedFileName);

        await using FileStream fileStream =
            new(
                fullPath,
                FileMode.Create);

        await imageFile
            .CopyToAsync(
                fileStream);

        return
            $"/uploads/gallery/{generatedFileName}";
    }
}