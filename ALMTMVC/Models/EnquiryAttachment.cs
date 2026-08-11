using System.ComponentModel.DataAnnotations;

namespace ALMTMVC.Models;

public class EnquiryAttachment
{
    public int Id { get; set; }

    public int ContactEnquiryId { get; set; }

    public ContactEnquiry ContactEnquiry { get; set; } = null!;

    [Required]
    [StringLength(255)]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [StringLength(255)]
    public string StoredFileName { get; set; } = string.Empty;

    [Required]
    [StringLength(100)]
    public string ContentType { get; set; } = string.Empty;

    public long FileSize { get; set; }

    public DateTime UploadedAtUtc { get; set; } = DateTime.UtcNow;
}