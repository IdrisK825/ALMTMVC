using ALMTMVC.Data;
using ALMTMVC.Models;
using ALMTMVC.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ALMTMVC.Controllers;

public class HomeController : Controller
{
    private const long MaxAttachmentSize =
        10 * 1024 * 1024;

    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg",
            ".jpeg",
            ".png",
            ".pdf"
        };

    private readonly ApplicationDbContext _context;
    private readonly IEmailService _emailService;
    private readonly ILogger<HomeController> _logger;
    private readonly IWebHostEnvironment _environment;

    public HomeController(
        ApplicationDbContext context,
        IEmailService emailService,
        ILogger<HomeController> logger,
        IWebHostEnvironment environment)
    {
        _context = context;
        _emailService = emailService;
        _logger = logger;
        _environment = environment;
    }

    public IActionResult Index()
    {
        return View();
    }

    public IActionResult About()
    {
        return View();
    }

    public IActionResult Services()
    {
        return View();
    }

    public IActionResult Projects()
    {
        return View();
    }

    // ==========================================
    // PUBLIC GALLERY
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Gallery()
    {
        var galleryItems =
            await _context
                .GalleryItems
                .AsNoTracking()
                .Where(item =>
                    item.IsPublished)
                .OrderByDescending(item =>
                    item.IsFeatured)
                .ThenBy(item =>
                    item.DisplayOrder)
                .ThenByDescending(item =>
                    item.CreatedAtUtc)
                .ToListAsync();

        return View(galleryItems);
    }

    // ==========================================
    // CONTACT
    // ==========================================

    [HttpGet]
    public IActionResult Contact()
    {
        return View(
            new ContactEnquiryViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Contact(
        ContactEnquiryViewModel model)
    {
        // Honeypot spam protection.
        if (!string.IsNullOrWhiteSpace(
            model.Website))
        {
            return RedirectToAction(
                nameof(ContactSuccess));
        }

        // ==========================================
        // VALIDATE ATTACHMENT
        // ==========================================

        if (model.Attachment is not null &&
            model.Attachment.Length > 0)
        {
            if (model.Attachment.Length >
                MaxAttachmentSize)
            {
                ModelState.AddModelError(
                    nameof(model.Attachment),
                    "The attachment cannot be larger than 10 MB.");
            }
            else
            {
                string extension =
                    Path.GetExtension(
                        model.Attachment.FileName);

                if (!AllowedExtensions.Contains(
                    extension))
                {
                    ModelState.AddModelError(
                        nameof(model.Attachment),
                        "Only JPG, JPEG, PNG and PDF files are allowed.");
                }
                else if (!await HasValidFileSignatureAsync(
                    model.Attachment,
                    extension))
                {
                    ModelState.AddModelError(
                        nameof(model.Attachment),
                        "The selected file does not appear to be a valid JPG, PNG or PDF file.");
                }
            }
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var enquiry =
            new ContactEnquiry
            {
                FullName =
                    model.FullName,

                Email =
                    model.Email,

                PhoneNumber =
                    model.PhoneNumber,

                CompanyName =
                    model.CompanyName,

                ServiceRequired =
                    model.ServiceRequired,

                ProjectLocation =
                    model.ProjectLocation,

                Message =
                    model.Message,

                ConsentToContact =
                    model.ConsentToContact,

                SubmittedAtUtc =
                    DateTime.UtcNow,

                Status =
                    "New"
            };

        string? savedFilePath =
            null;

        await using var transaction =
            await _context
                .Database
                .BeginTransactionAsync();

        try
        {
            // Save enquiry first so we receive its database ID.
            _context
                .ContactEnquiries
                .Add(enquiry);

            await _context
                .SaveChangesAsync();

            // ==========================================
            // SAVE ATTACHMENT
            // ==========================================

            if (model.Attachment is not null &&
                model.Attachment.Length > 0)
            {
                string extension =
                    Path.GetExtension(
                            model.Attachment.FileName)
                        .ToLowerInvariant();

                string storedFileName =
                    $"{Guid.NewGuid():N}{extension}";

                /*
                 * Store customer uploads OUTSIDE wwwroot.
                 *
                 * This prevents uploaded files from being publicly
                 * accessible just by guessing a URL.
                 */
                string uploadDirectory =
                    Path.Combine(
                        _environment.ContentRootPath,
                        "App_Data",
                        "EnquiryUploads");

                Directory.CreateDirectory(
                    uploadDirectory);

                savedFilePath =
                    Path.Combine(
                        uploadDirectory,
                        storedFileName);

                await using (
                    var fileStream =
                        new FileStream(
                            savedFilePath,
                            FileMode.CreateNew,
                            FileAccess.Write,
                            FileShare.None))
                {
                    await model
                        .Attachment
                        .CopyToAsync(
                            fileStream);
                }

                string originalFileName =
                    Path.GetFileName(
                        model.Attachment.FileName);

                var attachment =
                    new EnquiryAttachment
                    {
                        ContactEnquiryId =
                            enquiry.Id,

                        OriginalFileName =
                            originalFileName,

                        StoredFileName =
                            storedFileName,

                        ContentType =
                            GetSafeContentType(
                                extension),

                        FileSize =
                            model.Attachment.Length,

                        UploadedAtUtc =
                            DateTime.UtcNow
                    };

                _context
                    .EnquiryAttachments
                    .Add(attachment);

                var activity =
                    new EnquiryActivity
                    {
                        ContactEnquiryId =
                            enquiry.Id,

                        ActivityType =
                            "AttachmentUploaded",

                        Title =
                            "Customer attachment received",

                        Description =
                            originalFileName,

                        CreatedAtUtc =
                            DateTime.UtcNow
                    };

                _context
                    .EnquiryActivities
                    .Add(activity);

                await _context
                    .SaveChangesAsync();
            }

            await transaction
                .CommitAsync();
        }
        catch (Exception exception)
        {
            await transaction
                .RollbackAsync();

            // Remove the physical file if database saving failed.
            if (!string.IsNullOrWhiteSpace(
                    savedFilePath) &&
                System.IO.File.Exists(
                    savedFilePath))
            {
                try
                {
                    System.IO.File.Delete(
                        savedFilePath);
                }
                catch (Exception deleteException)
                {
                    _logger.LogWarning(
                        deleteException,
                        "Failed to remove orphaned enquiry attachment.");
                }
            }

            _logger.LogError(
                exception,
                "Failed to save customer enquiry.");

            ModelState.AddModelError(
                string.Empty,
                "Your enquiry could not be submitted. Please try again.");

            return View(model);
        }

        // ==========================================
        // SEND EMAILS
        // ==========================================

        try
        {
            await _emailService
                .SendCompanyNotificationAsync(
                    enquiry);

            await _emailService
                .SendCustomerConfirmationAsync(
                    enquiry);
        }
        catch (Exception exception)
        {
            /*
             * The enquiry has already been safely saved.
             * An email problem should not delete the enquiry.
             */
            _logger.LogError(
                exception,
                "Enquiry {EnquiryId} was saved, but email sending failed.",
                enquiry.Id);
        }

        TempData["CustomerName"] =
            model.FullName;

        return RedirectToAction(
            nameof(ContactSuccess));
    }

    // ==========================================
    // FILE SIGNATURE VALIDATION
    // ==========================================

    private static async Task<bool>
        HasValidFileSignatureAsync(
            IFormFile file,
            string extension)
    {
        if (file.Length == 0)
        {
            return false;
        }

        byte[] header =
            new byte[8];

        await using Stream stream =
            file.OpenReadStream();

        int bytesRead =
            await stream.ReadAsync(
                header.AsMemory(
                    0,
                    header.Length));

        if (bytesRead < 3)
        {
            return false;
        }

        switch (extension.ToLowerInvariant())
        {
            case ".jpg":
            case ".jpeg":
                return
                    header[0] == 0xFF &&
                    header[1] == 0xD8 &&
                    header[2] == 0xFF;

            case ".png":
                return
                    bytesRead >= 8 &&
                    header[0] == 0x89 &&
                    header[1] == 0x50 &&
                    header[2] == 0x4E &&
                    header[3] == 0x47 &&
                    header[4] == 0x0D &&
                    header[5] == 0x0A &&
                    header[6] == 0x1A &&
                    header[7] == 0x0A;

            case ".pdf":
                return
                    bytesRead >= 4 &&
                    header[0] == 0x25 &&
                    header[1] == 0x50 &&
                    header[2] == 0x44 &&
                    header[3] == 0x46;

            default:
                return false;
        }
    }

    private static string GetSafeContentType(
        string extension)
    {
        return extension
            .ToLowerInvariant() switch
        {
            ".jpg" =>
                "image/jpeg",

            ".jpeg" =>
                "image/jpeg",

            ".png" =>
                "image/png",

            ".pdf" =>
                "application/pdf",

            _ =>
                "application/octet-stream"
        };
    }

    // ==========================================
    // ACCESS DENIED
    // ==========================================

    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }

    // ==========================================
    // CONTACT SUCCESS
    // ==========================================

    [HttpGet]
    public IActionResult ContactSuccess()
    {
        return View();
    }
}