using System.Text;
using ALMTMVC.Data;
using ALMTMVC.Models;
using ALMTMVC.Services;
using ALMTMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ALMTMVC.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private const int DefaultPageSize = 10;

    private static readonly string[] AllowedStatuses =
    {
        "New",
        "Contacted",
        "Quoted",
        "Completed",
        "Closed",
        "Spam"
    };

    private static readonly string[] AllowedAssignmentFilters =
    {
        "assigned-to-me",
        "unassigned"
    };

    private readonly ApplicationDbContext _context;
    private readonly IEmailService _emailService;
    private readonly ILogger<AdminController> _logger;
    private readonly IWebHostEnvironment _environment;
    private readonly UserManager<IdentityUser> _userManager;

    public AdminController(
        ApplicationDbContext context,
        IEmailService emailService,
        ILogger<AdminController> logger,
        IWebHostEnvironment environment,
        UserManager<IdentityUser> userManager)
    {
        _context = context;
        _emailService = emailService;
        _logger = logger;
        _environment = environment;
        _userManager = userManager;
    }

    // ==========================================
    // ADMIN DASHBOARD
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Index(
        string? searchTerm,
        string? statusFilter,
        bool priorityOnly = false,
        string? assignmentFilter = null,
        int page = 1)
    {
        searchTerm =
            searchTerm?.Trim() ?? string.Empty;

        statusFilter =
            statusFilter?.Trim() ?? string.Empty;

        assignmentFilter =
            assignmentFilter?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(
                assignmentFilter) &&
            !AllowedAssignmentFilters.Contains(
                assignmentFilter))
        {
            assignmentFilter =
                string.Empty;
        }

        page =
            Math.Max(page, 1);

        string? currentUserId =
            _userManager.GetUserId(User);

        IQueryable<ContactEnquiry> filteredQuery =
            BuildFilteredQuery(
                searchTerm,
                statusFilter,
                priorityOnly,
                assignmentFilter,
                currentUserId);

        int filteredCount =
            await filteredQuery.CountAsync();

        int totalPages =
            Math.Max(
                1,
                (int)Math.Ceiling(
                    filteredCount /
                    (double)DefaultPageSize));

        if (page > totalPages)
        {
            page = totalPages;
        }

        var enquiries =
            await filteredQuery
                .OrderByDescending(
                    enquiry =>
                        enquiry.IsPriority)
                .ThenByDescending(
                    enquiry =>
                        enquiry.SubmittedAtUtc)
                .Skip(
                    (page - 1) *
                    DefaultPageSize)
                .Take(DefaultPageSize)
                .ToListAsync();

        int assignedToMeCount = 0;

        if (!string.IsNullOrWhiteSpace(
            currentUserId))
        {
            assignedToMeCount =
                await _context
                    .ContactEnquiries
                    .CountAsync(
                        enquiry =>
                            enquiry.AssignedToUserId ==
                            currentUserId);
        }

        var viewModel =
            new AdminDashboardViewModel
            {
                Enquiries =
                    enquiries,

                TotalEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(),

                NewEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "New"),

                ContactedEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "Contacted"),

                CompletedEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "Completed"),

                QuotedEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "Quoted"),

                ClosedEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "Closed"),

                SpamEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.Status ==
                                "Spam"),

                PriorityEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.IsPriority),

                AssignedToMeEnquiries =
                    assignedToMeCount,

                UnassignedEnquiries =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.AssignedToUserId ==
                                    null ||
                                enquiry.AssignedToUserId ==
                                    string.Empty),

                EnquiriesLast7Days =
                    await _context
                        .ContactEnquiries
                        .CountAsync(
                            enquiry =>
                                enquiry.SubmittedAtUtc >=
                                DateTime.UtcNow
                                    .AddDays(-7)),

                FilteredEnquiries =
                    filteredCount,

                SearchTerm =
                    searchTerm,

                StatusFilter =
                    statusFilter,

                PriorityOnly =
                    priorityOnly,

                AssignmentFilter =
                    assignmentFilter,

                CurrentPage =
                    page,

                PageSize =
                    DefaultPageSize,

                TotalPages =
                    totalPages
            };

        return View(viewModel);
    }

    // ==========================================
    // EXPORT ENQUIRIES TO CSV
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Export(
        string? searchTerm,
        string? statusFilter,
        bool priorityOnly = false,
        string? assignmentFilter = null)
    {
        searchTerm =
            searchTerm?.Trim() ?? string.Empty;

        statusFilter =
            statusFilter?.Trim() ?? string.Empty;

        assignmentFilter =
            assignmentFilter?.Trim() ?? string.Empty;

        if (!string.IsNullOrWhiteSpace(
                assignmentFilter) &&
            !AllowedAssignmentFilters.Contains(
                assignmentFilter))
        {
            assignmentFilter =
                string.Empty;
        }

        string? currentUserId =
            _userManager.GetUserId(User);

        IQueryable<ContactEnquiry> filteredQuery =
            BuildFilteredQuery(
                searchTerm,
                statusFilter,
                priorityOnly,
                assignmentFilter,
                currentUserId);

        var enquiries =
            await filteredQuery
                .OrderByDescending(
                    enquiry =>
                        enquiry.IsPriority)
                .ThenByDescending(
                    enquiry =>
                        enquiry.SubmittedAtUtc)
                .ToListAsync();

        var csv =
            new StringBuilder();

        csv.Append('\uFEFF');

        csv.AppendLine(
            "ID,Full Name,Email,Phone Number,Company," +
            "Service Required,Project Location,Message," +
            "Consent to Contact,Submitted Date,Status," +
            "Priority,Assignment");

        foreach (var enquiry in enquiries)
        {
            string assignmentText;

            if (string.IsNullOrWhiteSpace(
                enquiry.AssignedToUserId))
            {
                assignmentText =
                    "Unassigned";
            }
            else if (
                !string.IsNullOrWhiteSpace(
                    currentUserId) &&
                enquiry.AssignedToUserId ==
                    currentUserId)
            {
                assignmentText =
                    "Assigned to me";
            }
            else
            {
                assignmentText =
                    "Assigned";
            }

            csv.AppendLine(
                string.Join(
                    ",",
                    EscapeCsv(
                        enquiry.Id.ToString()),

                    EscapeCsv(
                        enquiry.FullName),

                    EscapeCsv(
                        enquiry.Email),

                    EscapeCsv(
                        enquiry.PhoneNumber),

                    EscapeCsv(
                        enquiry.CompanyName),

                    EscapeCsv(
                        enquiry.ServiceRequired),

                    EscapeCsv(
                        enquiry.ProjectLocation),

                    EscapeCsv(
                        enquiry.Message),

                    EscapeCsv(
                        enquiry.ConsentToContact
                            ? "Yes"
                            : "No"),

                    EscapeCsv(
                        enquiry
                            .SubmittedAtUtc
                            .ToLocalTime()
                            .ToString(
                                "yyyy-MM-dd HH:mm")),

                    EscapeCsv(
                        enquiry.Status),

                    EscapeCsv(
                        enquiry.IsPriority
                            ? "Yes"
                            : "No"),

                    EscapeCsv(
                        assignmentText)));
        }

        byte[] fileContents =
            Encoding.UTF8.GetBytes(
                csv.ToString());

        string fileName =
            $"ALMT-Enquiries-" +
            $"{DateTime.Now:yyyy-MM-dd-HHmm}.csv";

        return File(
            fileContents,
            "text/csv; charset=utf-8",
            fileName);
    }

    // ==========================================
    // ENQUIRY DETAILS AND TIMELINE
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Details(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .AsNoTracking()
                .Include(
                    enquiry =>
                        enquiry.Activities)
                .Include(
                    enquiry =>
                        enquiry.Attachments)
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        enquiry.Activities =
            enquiry.Activities
                .OrderByDescending(
                    activity =>
                        activity.CreatedAtUtc)
                .ToList();

        enquiry.Attachments =
            enquiry.Attachments
                .OrderByDescending(
                    attachment =>
                        attachment.UploadedAtUtc)
                .ToList();

        // ==========================================
        // ASSIGNED USER DISPLAY INFORMATION
        // ==========================================

        if (!string.IsNullOrWhiteSpace(
            enquiry.AssignedToUserId))
        {
            IdentityUser? assignedUser =
                await _userManager
                    .FindByIdAsync(
                        enquiry.AssignedToUserId);

            ViewBag.AssignedUserEmail =
                assignedUser?.Email ??
                assignedUser?.UserName ??
                "Unknown administrator";
        }
        else
        {
            ViewBag.AssignedUserEmail =
                null;
        }

        string? currentUserId =
            _userManager.GetUserId(User);

        ViewBag.IsAssignedToCurrentUser =
            !string.IsNullOrWhiteSpace(
                currentUserId) &&
            enquiry.AssignedToUserId ==
                currentUserId;

        // ==========================================
        // ADMIN USERS AVAILABLE FOR ASSIGNMENT
        // ==========================================

        var adminUsers =
            await _userManager
                .GetUsersInRoleAsync(
                    "Admin");

        var assignmentViewModel =
            new EnquiryAssignmentViewModel
            {
                EnquiryId =
                    enquiry.Id,

                AssignedToUserId =
                    enquiry.AssignedToUserId,

                AdminUsers =
                    adminUsers
                        .OrderBy(
                            user =>
                                user.Email ??
                                user.UserName)
                        .Select(
                            user =>
                                new SelectListItem
                                {
                                    Value =
                                        user.Id,

                                    Text =
                                        user.Email ??
                                        user.UserName ??
                                        "Administrator",

                                    Selected =
                                        user.Id ==
                                        enquiry
                                            .AssignedToUserId
                                })
                        .ToList()
            };

        ViewBag.AssignmentViewModel =
            assignmentViewModel;

        return View(enquiry);
    }

    // ==========================================
    // PRIVATE ADMIN NOTE
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddNote(
        AdminNoteViewModel model)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id ==
                        model.EnquiryId);

        if (enquiry is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            string errorMessage =
                ModelState.Values
                    .SelectMany(
                        value =>
                            value.Errors)
                    .Select(
                        error =>
                            error.ErrorMessage)
                    .FirstOrDefault()
                ?? "Please enter a valid note.";

            TempData["AdminError"] =
                errorMessage;

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        model.EnquiryId
                });
        }

        string note =
            model.Note.Trim();

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "AdminNote",

                Title =
                    "Private admin note",

                Description =
                    note,

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            "The private note was added successfully.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id =
                    enquiry.Id
            });
    }

    // ==========================================
    // TOGGLE ENQUIRY PRIORITY
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePriority(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        enquiry.IsPriority =
            !enquiry.IsPriority;

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "PriorityChanged",

                Title =
                    enquiry.IsPriority
                        ? "Enquiry marked as priority"
                        : "Priority removed",

                Description =
                    enquiry.IsPriority
                        ? "This enquiry was marked as a priority."
                        : "This enquiry is no longer marked as a priority.",

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            enquiry.IsPriority
                ? "The enquiry was marked as priority."
                : "Priority was removed from the enquiry.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id =
                    enquiry.Id
            });
    }

    // ==========================================
    // ASSIGN ENQUIRY TO SELECTED ADMIN
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignUser(
        int enquiryId,
        string assignedToUserId)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id ==
                        enquiryId);

        if (enquiry is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(
            assignedToUserId))
        {
            TempData["AdminError"] =
                "Please select an administrator.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        IdentityUser? selectedUser =
            await _userManager
                .FindByIdAsync(
                    assignedToUserId);

        if (selectedUser is null)
        {
            TempData["AdminError"] =
                "The selected administrator could not be found.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        bool isAdmin =
            await _userManager
                .IsInRoleAsync(
                    selectedUser,
                    "Admin");

        if (!isAdmin)
        {
            TempData["AdminError"] =
                "The selected user is not an administrator.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        if (enquiry.AssignedToUserId ==
            selectedUser.Id)
        {
            TempData["AdminSuccess"] =
                "This enquiry is already assigned to that administrator.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        string selectedUserName =
            selectedUser.Email ??
            selectedUser.UserName ??
            "Administrator";

        string? previousAssignedUserName =
            null;

        if (!string.IsNullOrWhiteSpace(
            enquiry.AssignedToUserId))
        {
            IdentityUser? previousUser =
                await _userManager
                    .FindByIdAsync(
                        enquiry.AssignedToUserId);

            previousAssignedUserName =
                previousUser?.Email ??
                previousUser?.UserName;
        }

        enquiry.AssignedToUserId =
            selectedUser.Id;

        enquiry.AssignedAtUtc =
            DateTime.UtcNow;

        string description;

        if (!string.IsNullOrWhiteSpace(
            previousAssignedUserName))
        {
            description =
                $"Assignment changed from " +
                $"{previousAssignedUserName} " +
                $"to {selectedUserName}.";
        }
        else
        {
            description =
                $"Enquiry assigned to " +
                $"{selectedUserName}.";
        }

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "AssignmentChanged",

                Title =
                    "Enquiry assigned",

                Description =
                    description,

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            $"The enquiry was assigned to " +
            $"{selectedUserName}.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id =
                    enquiry.Id
            });
    }

    // ==========================================
    // ASSIGN ENQUIRY TO CURRENT ADMIN
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AssignToMe(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        string? currentUserId =
            _userManager.GetUserId(User);

        if (string.IsNullOrWhiteSpace(
            currentUserId))
        {
            return Forbid();
        }

        if (enquiry.AssignedToUserId ==
            currentUserId)
        {
            TempData["AdminSuccess"] =
                "This enquiry is already assigned to you.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        IdentityUser? currentUser =
            await _userManager
                .GetUserAsync(User);

        string assignedUser =
            currentUser?.Email ??
            currentUser?.UserName ??
            "Current administrator";

        string? previousAssignedUserId =
            enquiry.AssignedToUserId;

        string? previousAssignedUserName =
            null;

        if (!string.IsNullOrWhiteSpace(
            previousAssignedUserId))
        {
            IdentityUser? previousUser =
                await _userManager
                    .FindByIdAsync(
                        previousAssignedUserId);

            previousAssignedUserName =
                previousUser?.Email ??
                previousUser?.UserName;
        }

        enquiry.AssignedToUserId =
            currentUserId;

        enquiry.AssignedAtUtc =
            DateTime.UtcNow;

        string description;

        if (!string.IsNullOrWhiteSpace(
            previousAssignedUserName))
        {
            description =
                $"Assignment changed from " +
                $"{previousAssignedUserName} " +
                $"to {assignedUser}.";
        }
        else
        {
            description =
                $"Enquiry assigned to " +
                $"{assignedUser}.";
        }

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "AssignmentChanged",

                Title =
                    "Enquiry assigned",

                Description =
                    description,

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            "The enquiry was assigned to you successfully.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id =
                    enquiry.Id
            });
    }

    // ==========================================
    // UNASSIGN ENQUIRY
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Unassign(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        if (string.IsNullOrWhiteSpace(
            enquiry.AssignedToUserId))
        {
            TempData["AdminSuccess"] =
                "This enquiry is already unassigned.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }

        IdentityUser? assignedUser =
            await _userManager
                .FindByIdAsync(
                    enquiry.AssignedToUserId);

        string assignedUserName =
            assignedUser?.Email ??
            assignedUser?.UserName ??
            "administrator";

        enquiry.AssignedToUserId =
            null;

        enquiry.AssignedAtUtc =
            null;

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "AssignmentChanged",

                Title =
                    "Enquiry unassigned",

                Description =
                    $"Assignment removed from " +
                    $"{assignedUserName}.",

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            "The enquiry is now unassigned.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id =
                    enquiry.Id
            });
    }

    // ==========================================
    // DOWNLOAD ATTACHMENT
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(
        int id)
    {
        var attachment =
            await _context
                .EnquiryAttachments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    attachment =>
                        attachment.Id == id);

        if (attachment is null)
        {
            return NotFound();
        }

        string uploadDirectory =
            Path.Combine(
                _environment
                    .ContentRootPath,
                "App_Data",
                "EnquiryUploads");

        string filePath =
            Path.Combine(
                uploadDirectory,
                attachment.StoredFileName);

        if (!System.IO.File.Exists(
            filePath))
        {
            _logger.LogWarning(
                "Attachment file {StoredFileName} could not be found.",
                attachment.StoredFileName);

            return NotFound();
        }

        string fullUploadDirectory =
            Path.GetFullPath(
                uploadDirectory);

        string fullFilePath =
            Path.GetFullPath(
                filePath);

        if (!fullFilePath.StartsWith(
            fullUploadDirectory +
            Path.DirectorySeparatorChar,
            StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogWarning(
                "Blocked invalid attachment path for attachment {AttachmentId}.",
                attachment.Id);

            return NotFound();
        }

        byte[] fileBytes =
            await System.IO.File
                .ReadAllBytesAsync(
                    fullFilePath);

        return File(
            fileBytes,
            attachment.ContentType,
            attachment.OriginalFileName);
    }

    // ==========================================
    // REPLY TO CUSTOMER
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Reply(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        var viewModel =
            new ReplyEnquiryViewModel
            {
                EnquiryId =
                    enquiry.Id,

                CustomerName =
                    enquiry.FullName,

                CustomerEmail =
                    enquiry.Email,

                ServiceRequired =
                    enquiry.ServiceRequired,

                Subject =
                    $"Regarding your " +
                    $"{enquiry.ServiceRequired} enquiry",

                Message = $"""
                    Hi {enquiry.FullName},

                    Thank you for contacting Almighty Lift Consultants regarding your {enquiry.ServiceRequired} enquiry.

                    We have reviewed your request and would be happy to assist you.

                    Kind regards,
                    Almighty Lift Consultants
                    """
            };

        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reply(
        ReplyEnquiryViewModel model)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id ==
                        model.EnquiryId);

        if (enquiry is null)
        {
            return NotFound();
        }

        model.CustomerName =
            enquiry.FullName;

        model.CustomerEmail =
            enquiry.Email;

        model.ServiceRequired =
            enquiry.ServiceRequired;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            await _emailService
                .SendAdminReplyAsync(
                    enquiry,
                    model.Subject,
                    model.Message);

            string previousStatus =
                enquiry.Status;

            if (enquiry.Status == "New")
            {
                enquiry.Status =
                    "Contacted";
            }

            var replyActivity =
                new EnquiryActivity
                {
                    ContactEnquiryId =
                        enquiry.Id,

                    ActivityType =
                        "ReplySent",

                    Title =
                        "Reply sent to customer",

                    Description =
                        $"Subject: " +
                        $"{model.Subject}\n\n" +
                        $"{model.Message}",

                    CreatedAtUtc =
                        DateTime.UtcNow
                };

            _context
                .EnquiryActivities
                .Add(replyActivity);

            if (previousStatus !=
                enquiry.Status)
            {
                var statusActivity =
                    new EnquiryActivity
                    {
                        ContactEnquiryId =
                            enquiry.Id,

                        ActivityType =
                            "StatusChanged",

                        Title =
                            "Enquiry status changed",

                        Description =
                            $"{previousStatus} → " +
                            $"{enquiry.Status}",

                        CreatedAtUtc =
                            DateTime.UtcNow
                    };

                _context
                    .EnquiryActivities
                    .Add(statusActivity);
            }

            await _context
                .SaveChangesAsync();

            TempData["AdminSuccess"] =
                $"Your reply was sent successfully to " +
                $"{enquiry.Email}.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id =
                        enquiry.Id
                });
        }
        catch (Exception exception)
        {
            _logger.LogError(
                exception,
                "Admin reply failed for enquiry {EnquiryId}.",
                enquiry.Id);

            ModelState.AddModelError(
                string.Empty,
                "The reply could not be sent. " +
                "Please check the email configuration " +
                "and try again.");

            return View(model);
        }
    }

    // ==========================================
    // UPDATE STATUS
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        int id,
        string status)
    {
        if (!AllowedStatuses.Contains(
            status))
        {
            TempData["AdminError"] =
                "The selected enquiry status is invalid.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id
                });
        }

        var enquiry =
            await _context
                .ContactEnquiries
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        string previousStatus =
            enquiry.Status;

        if (previousStatus == status)
        {
            TempData["AdminSuccess"] =
                "The enquiry status is already set to that value.";

            return RedirectToAction(
                nameof(Details),
                new
                {
                    id
                });
        }

        enquiry.Status =
            status;

        var activity =
            new EnquiryActivity
            {
                ContactEnquiryId =
                    enquiry.Id,

                ActivityType =
                    "StatusChanged",

                Title =
                    "Enquiry status changed",

                Description =
                    $"{previousStatus} → " +
                    $"{status}",

                CreatedAtUtc =
                    DateTime.UtcNow
            };

        _context
            .EnquiryActivities
            .Add(activity);

        await _context
            .SaveChangesAsync();

        TempData["AdminSuccess"] =
            "The enquiry status was updated successfully.";

        return RedirectToAction(
            nameof(Details),
            new
            {
                id
            });
    }

    // ==========================================
    // DELETE ENQUIRY
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(
        int id)
    {
        var enquiry =
            await _context
                .ContactEnquiries
                .Include(
                    enquiry =>
                        enquiry.Attachments)
                .FirstOrDefaultAsync(
                    enquiry =>
                        enquiry.Id == id);

        if (enquiry is null)
        {
            return NotFound();
        }

        string uploadDirectory =
            Path.Combine(
                _environment
                    .ContentRootPath,
                "App_Data",
                "EnquiryUploads");

        var attachmentPaths =
            enquiry.Attachments
                .Select(
                    attachment =>
                        Path.Combine(
                            uploadDirectory,
                            attachment
                                .StoredFileName))
                .ToList();

        _context
            .ContactEnquiries
            .Remove(enquiry);

        await _context
            .SaveChangesAsync();

        foreach (string path
                 in attachmentPaths)
        {
            try
            {
                if (System.IO.File.Exists(
                    path))
                {
                    System.IO.File.Delete(
                        path);
                }
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Could not remove attachment file {FilePath}.",
                    path);
            }
        }

        TempData["AdminSuccess"] =
            "The enquiry was deleted successfully.";

        return RedirectToAction(
            nameof(Index));
    }

    // ==========================================
    // SHARED FILTER QUERY
    // ==========================================

    private IQueryable<ContactEnquiry>
        BuildFilteredQuery(
            string searchTerm,
            string statusFilter,
            bool priorityOnly,
            string assignmentFilter,
            string? currentUserId)
    {
        IQueryable<ContactEnquiry> query =
            _context
                .ContactEnquiries
                .AsNoTracking();

        // ==========================================
        // TEXT SEARCH
        // ==========================================

        if (!string.IsNullOrWhiteSpace(
            searchTerm))
        {
            query =
                query.Where(
                    enquiry =>
                        enquiry.FullName
                            .Contains(
                                searchTerm) ||

                        enquiry.Email
                            .Contains(
                                searchTerm) ||

                        enquiry.ServiceRequired
                            .Contains(
                                searchTerm) ||

                        (enquiry.CompanyName != null &&
                         enquiry.CompanyName
                             .Contains(
                                 searchTerm)) ||

                        (enquiry.PhoneNumber != null &&
                         enquiry.PhoneNumber
                             .Contains(
                                 searchTerm)) ||

                        (enquiry.ProjectLocation != null &&
                         enquiry.ProjectLocation
                             .Contains(
                                 searchTerm)));
        }

        // ==========================================
        // STATUS FILTER
        // ==========================================

        if (!string.IsNullOrWhiteSpace(
                statusFilter) &&
            AllowedStatuses.Contains(
                statusFilter))
        {
            query =
                query.Where(
                    enquiry =>
                        enquiry.Status ==
                        statusFilter);
        }

        // ==========================================
        // PRIORITY FILTER
        // ==========================================

        if (priorityOnly)
        {
            query =
                query.Where(
                    enquiry =>
                        enquiry.IsPriority);
        }

        // ==========================================
        // ASSIGNMENT FILTER
        // ==========================================

        if (assignmentFilter ==
            "assigned-to-me")
        {
            if (string.IsNullOrWhiteSpace(
                currentUserId))
            {
                query =
                    query.Where(
                        enquiry =>
                            false);
            }
            else
            {
                query =
                    query.Where(
                        enquiry =>
                            enquiry.AssignedToUserId ==
                            currentUserId);
            }
        }
        else if (
            assignmentFilter ==
            "unassigned")
        {
            query =
                query.Where(
                    enquiry =>
                        enquiry.AssignedToUserId ==
                            null ||
                        enquiry.AssignedToUserId ==
                            string.Empty);
        }

        return query;
    }

    // ==========================================
    // CSV SAFETY
    // ==========================================

    private static string EscapeCsv(
        string? value)
    {
        value ??=
            string.Empty;

        if (value.StartsWith('=') ||
            value.StartsWith('+') ||
            value.StartsWith('-') ||
            value.StartsWith('@'))
        {
            value =
                "'" + value;
        }

        value =
            value.Replace(
                "\"",
                "\"\"");

        return $"\"{value}\"";
    }
}