using Microsoft.AspNetCore.Http;

namespace SolarTrack.Api.Models;

/// <summary>The multipart form for POST /api/jobs/{id}/report.</summary>
public class ReportUploadForm
{
    /// <summary>Generated on the phone; makes a retried upload return the earlier result.</summary>
    public string ClientRequestId { get; set; } = "";
    /// <summary>"completed" (default) or "failed" (a failure report needs only notes).</summary>
    public string? Outcome { get; set; }
    public string? Notes { get; set; }
    /// <summary>The phone's time when Submit report was tapped (UTC). Kept even if the report is sent much later.</summary>
    public DateTime? SubmittedAt { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    /// <summary>JSON array, for example [{"checklistItemId":5,"isChecked":true}].</summary>
    public string? Checklist { get; set; }
    /// <summary>Optional JSON array parallel to Photos, for example [{"caption":"Roof","takenAt":"2026-12-11T05:00:00Z"}].</summary>
    public string? PhotoInfo { get; set; }
    public List<IFormFile>? Photos { get; set; }
    public IFormFile? Signature { get; set; }
}

public class ChecklistAnswerRequest
{
    public int ChecklistItemId { get; set; }
    public bool IsChecked { get; set; }
}

public class PhotoInfoRequest
{
    public string? Caption { get; set; }
    public DateTime? TakenAt { get; set; }
}

public class ReportChecklistDto
{
    public int ChecklistItemId { get; set; }
    public string Label { get; set; } = "";
    public bool IsRequired { get; set; }
    public bool IsChecked { get; set; }
}

public class ReportPhotoDto
{
    public int Id { get; set; }
    public string? Caption { get; set; }
    public DateTime TakenAt { get; set; }
    public string FileHash { get; set; } = "";
}

/// <summary>A report as the office sees it. The position stored with a report is never shown (section 8.1).</summary>
public class ReportDto
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Outcome { get; set; } = "";
    public string Notes { get; set; } = "";
    public DateTime SubmittedAt { get; set; }
    public int SubmittedBy { get; set; }
    public string SubmittedByName { get; set; } = "";
    public bool HasSignature { get; set; }
    public string? SignatureHash { get; set; }
    public string ReportHash { get; set; } = "";
    public List<ReportChecklistDto> Checklist { get; set; } = new();
    public List<ReportPhotoDto> Photos { get; set; } = new();
}

public class ReportVerificationDto
{
    public bool IsValid { get; set; }
    public string StoredHash { get; set; } = "";
    public string ComputedHash { get; set; } = "";
    public DateTime CheckedAt { get; set; }
    public List<string> Problems { get; set; } = new();
}

/// <summary>A report row with everything needed to hash it (internal; includes the position).</summary>
public class ReportRecord
{
    public int Id { get; set; }
    public int JobId { get; set; }
    public string Outcome { get; set; } = "";
    public string Notes { get; set; } = "";
    public string? SignaturePath { get; set; }
    public string? SignatureHash { get; set; }
    public string ReportHash { get; set; } = "";
    public DateTime SubmittedAt { get; set; }
    public int SubmittedBy { get; set; }
    public decimal? SubmittedLatitude { get; set; }
    public decimal? SubmittedLongitude { get; set; }
    public string ClientRequestId { get; set; } = "";
}

public class PhotoRecord
{
    public int Id { get; set; }
    public int ReportId { get; set; }
    public string FilePath { get; set; } = "";
    public string FileHash { get; set; } = "";
    public string? Caption { get; set; }
    public DateTime TakenAt { get; set; }
}

public class ChecklistResultRecord
{
    public int ChecklistItemId { get; set; }
    public bool IsChecked { get; set; }
}

public class NewReport
{
    public int JobId { get; set; }
    public string Outcome { get; set; } = "";
    public string Notes { get; set; } = "";
    public string? SignaturePath { get; set; }
    public string? SignatureHash { get; set; }
    public string ReportHash { get; set; } = "";
    public DateTime SubmittedAt { get; set; }
    public int SubmittedBy { get; set; }
    public decimal? SubmittedLatitude { get; set; }
    public decimal? SubmittedLongitude { get; set; }
    public string ClientRequestId { get; set; } = "";
    public List<ChecklistResultRecord> Checklist { get; set; } = new();
    public List<NewPhoto> Photos { get; set; } = new();
}

public class NewPhoto
{
    public string FilePath { get; set; } = "";
    public string FileHash { get; set; } = "";
    public string? Caption { get; set; }
    public DateTime TakenAt { get; set; }
}
