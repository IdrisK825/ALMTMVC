using System.ComponentModel.DataAnnotations;

namespace ALMTMVC.ViewModels;

public class AdminNoteViewModel
{
    public int EnquiryId { get; set; }

    [Required(ErrorMessage = "Please enter a note.")]
    [StringLength(
        2000,
        MinimumLength = 2,
        ErrorMessage =
            "The note must contain between 2 and 2000 characters.")]
    public string Note { get; set; } = string.Empty;
}