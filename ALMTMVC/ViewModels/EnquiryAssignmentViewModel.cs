using Microsoft.AspNetCore.Mvc.Rendering;

namespace ALMTMVC.ViewModels;

public class EnquiryAssignmentViewModel
{
    public int EnquiryId { get; set; }

    public string? AssignedToUserId { get; set; }

    public IReadOnlyList<SelectListItem> AdminUsers { get; set; }
        = Array.Empty<SelectListItem>();
}