namespace ALMTMVC.ViewModels;

public class AdminUserViewModel
{
    public string Id { get; set; } = string.Empty;

    public string Email { get; set; } = string.Empty;

    public string UserName { get; set; } = string.Empty;

    public bool IsAdmin { get; set; }

    public bool EmailConfirmed { get; set; }

    public bool IsLockedOut { get; set; }
}