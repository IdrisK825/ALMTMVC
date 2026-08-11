using ALMTMVC.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ALMTMVC.Controllers;

[Authorize(Roles = "Admin")]
public class AdminUsersController : Controller
{
    private readonly UserManager<IdentityUser> _userManager;

    public AdminUsersController(
        UserManager<IdentityUser> userManager)
    {
        _userManager = userManager;
    }

    // ==========================================
    // USER LIST
    // ==========================================

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var users =
            await _userManager.Users
                .OrderBy(
                    user =>
                        user.Email ??
                        user.UserName)
                .ToListAsync();

        var adminUsers =
            await _userManager
                .GetUsersInRoleAsync("Admin");

        HashSet<string> adminUserIds =
            adminUsers
                .Select(user => user.Id)
                .ToHashSet();

        string? currentUserId =
            _userManager.GetUserId(User);

        var userViewModels =
            users
                .Select(
                    user =>
                        new AdminUserViewModel
                        {
                            Id =
                                user.Id,

                            Email =
                                user.Email ??
                                string.Empty,

                            UserName =
                                user.UserName ??
                                string.Empty,

                            IsAdmin =
                                adminUserIds.Contains(
                                    user.Id),

                            EmailConfirmed =
                                user.EmailConfirmed,

                            IsLockedOut =
                                user.LockoutEnd.HasValue &&
                                user.LockoutEnd.Value >
                                    DateTimeOffset.UtcNow
                        })
                .ToList();

        ViewBag.CurrentUserId =
            currentUserId;

        var viewModel =
            new AdminUsersIndexViewModel
            {
                Users =
                    userViewModels,

                TotalUsers =
                    userViewModels.Count,

                AdminUsers =
                    userViewModels.Count(
                        user =>
                            user.IsAdmin),

                LockedUsers =
                    userViewModels.Count(
                        user =>
                            user.IsLockedOut)
            };

        return View(viewModel);
    }

    // ==========================================
    // CREATE ADMIN USER
    // ==========================================

    [HttpGet]
    public IActionResult Create()
    {
        return View(
            new CreateAdminUserViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CreateAdminUserViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        string email =
            model.Email.Trim();

        IdentityUser? existingUser =
            await _userManager
                .FindByEmailAsync(email);

        if (existingUser is not null)
        {
            ModelState.AddModelError(
                nameof(model.Email),
                "A user with this email address already exists.");

            return View(model);
        }

        var user =
            new IdentityUser
            {
                UserName =
                    email,

                Email =
                    email,

                EmailConfirmed =
                    true,

                LockoutEnabled =
                    true
            };

        IdentityResult createResult =
            await _userManager
                .CreateAsync(
                    user,
                    model.Password);

        if (!createResult.Succeeded)
        {
            foreach (IdentityError error
                     in createResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }

        IdentityResult roleResult =
            await _userManager
                .AddToRoleAsync(
                    user,
                    "Admin");

        if (!roleResult.Succeeded)
        {
            await _userManager
                .DeleteAsync(user);

            foreach (IdentityError error
                     in roleResult.Errors)
            {
                ModelState.AddModelError(
                    string.Empty,
                    error.Description);
            }

            return View(model);
        }

        TempData["AdminSuccess"] =
            $"Administrator account {email} was created successfully.";

        return RedirectToAction(
            nameof(Index));
    }

    // ==========================================
    // LOCK USER
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> LockUser(
        string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest();
        }

        string? currentUserId =
            _userManager.GetUserId(User);

        if (id == currentUserId)
        {
            TempData["AdminError"] =
                "You cannot lock the account you are currently signed into.";

            return RedirectToAction(
                nameof(Index));
        }

        IdentityUser? user =
            await _userManager
                .FindByIdAsync(id);

        if (user is null)
        {
            return NotFound();
        }

        bool isAdmin =
            await _userManager
                .IsInRoleAsync(
                    user,
                    "Admin");

        if (isAdmin)
        {
            var adminUsers =
                await _userManager
                    .GetUsersInRoleAsync(
                        "Admin");

            int activeAdminCount = 0;

            foreach (IdentityUser adminUser
                     in adminUsers)
            {
                bool locked =
                    adminUser.LockoutEnd.HasValue &&
                    adminUser.LockoutEnd.Value >
                        DateTimeOffset.UtcNow;

                if (!locked)
                {
                    activeAdminCount++;
                }
            }

            if (activeAdminCount <= 1)
            {
                TempData["AdminError"] =
                    "The last active administrator cannot be locked.";

                return RedirectToAction(
                    nameof(Index));
            }
        }

        if (!user.LockoutEnabled)
        {
            IdentityResult enableLockoutResult =
                await _userManager
                    .SetLockoutEnabledAsync(
                        user,
                        true);

            if (!enableLockoutResult.Succeeded)
            {
                TempData["AdminError"] =
                    "The account could not be prepared for lockout.";

                return RedirectToAction(
                    nameof(Index));
            }
        }

        IdentityResult lockResult =
            await _userManager
                .SetLockoutEndDateAsync(
                    user,
                    DateTimeOffset.MaxValue);

        if (!lockResult.Succeeded)
        {
            TempData["AdminError"] =
                "The account could not be locked.";

            return RedirectToAction(
                nameof(Index));
        }

        string userName =
            user.Email ??
            user.UserName ??
            "User";

        TempData["AdminSuccess"] =
            $"{userName} was locked successfully.";

        return RedirectToAction(
            nameof(Index));
    }

    // ==========================================
    // UNLOCK USER
    // ==========================================

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnlockUser(
        string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return BadRequest();
        }

        IdentityUser? user =
            await _userManager
                .FindByIdAsync(id);

        if (user is null)
        {
            return NotFound();
        }

        IdentityResult unlockResult =
            await _userManager
                .SetLockoutEndDateAsync(
                    user,
                    null);

        if (!unlockResult.Succeeded)
        {
            TempData["AdminError"] =
                "The account could not be unlocked.";

            return RedirectToAction(
                nameof(Index));
        }

        await _userManager
            .ResetAccessFailedCountAsync(
                user);

        string userName =
            user.Email ??
            user.UserName ??
            "User";

        TempData["AdminSuccess"] =
            $"{userName} was unlocked successfully.";

        return RedirectToAction(
            nameof(Index));
    }
}