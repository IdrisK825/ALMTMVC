namespace ALMTMVC.ViewModels;

public class AdminUsersIndexViewModel
{
    public IReadOnlyList<AdminUserViewModel> Users { get; set; }
        = Array.Empty<AdminUserViewModel>();

    public int TotalUsers { get; set; }

    public int AdminUsers { get; set; }

    public int LockedUsers { get; set; }
}