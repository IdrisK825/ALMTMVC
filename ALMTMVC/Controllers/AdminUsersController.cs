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
}