using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace SolarTrack.Api.Services;

/// <summary>What goes into a report hash (section 8.5).</summary>
public class ReportHashInput
{
    public int JobId { get; set; }
    public int TechnicianId { get; set; }
    public DateTime SubmittedAtUtc { get; set; }
    public string Notes { get; set; } = "";
    /// <summary>checklist item id -> checked</summary>
    public IReadOnlyList<(int ItemId, bool IsChecked)> Checklist { get; set; } = Array.Empty<(int, bool)>();
    /// <summary>SHA-256 of each stored photo, with the photo id (used only for sorting).</summary>
    public IReadOnlyList<(int PhotoId, string Hash)> Photos { get; set; } = Array.Empty<(int, string)>();
    public string? SignatureHash { get; set; }
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
}

/// <summary>
/// SHA-256 over a canonical text: the fields in a fixed order, one per line as name=value, UTF-8,
/// times as UTC ISO 8601 to the second, checklist answers sorted by checklist item id, photo hashes sorted
/// by photo id, and a missing position or signature written as "none".
/// </summary>
public static class ReportHasher
{
    public static string CanonicalText(ReportHashInput input)
    {
        var sb = new StringBuilder();
        sb.Append("job_id=").Append(input.JobId.ToString(CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("technician_id=").Append(input.TechnicianId.ToString(CultureInfo.InvariantCulture)).Append('\n');
        sb.Append("submitted_at=").Append(FormatTime(input.SubmittedAtUtc)).Append('\n');
        sb.Append("notes=").Append(EscapeLine(input.Notes)).Append('\n');

        var checklist = input.Checklist.OrderBy(c => c.ItemId)
            .Select(c => $"{c.ItemId.ToString(CultureInfo.InvariantCulture)}:{(c.IsChecked ? 1 : 0)}");
        sb.Append("checklist=").Append(string.Join(",", checklist)).Append('\n');

        var photos = input.Photos.OrderBy(p => p.PhotoId).Select(p => p.Hash.ToLowerInvariant());
        sb.Append("photo_hashes=").Append(string.Join(",", photos)).Append('\n');

        sb.Append("signature_hash=").Append(string.IsNullOrEmpty(input.SignatureHash) ? "none" : input.SignatureHash.ToLowerInvariant()).Append('\n');

        string position = input.Latitude == null || input.Longitude == null
            ? "none"
            : input.Latitude.Value.ToString("F6", CultureInfo.InvariantCulture) + "," +
              input.Longitude.Value.ToString("F6", CultureInfo.InvariantCulture);
        sb.Append("position=").Append(position);
        return sb.ToString();
    }

    public static string Hash(ReportHashInput input) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(CanonicalText(input)))).ToLowerInvariant();

    public static string Sha256Hex(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private static string FormatTime(DateTime utc) =>
        DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    /// <summary>Notes may contain line breaks; they are written as \n so every field stays on one line.</summary>
    private static string EscapeLine(string text) =>
        text.Replace("\\", "\\\\").Replace("\r\n", "\n").Replace("\r", "\n").Replace("\n", "\\n");
}
