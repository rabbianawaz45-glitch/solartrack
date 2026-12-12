using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public record StoredFile(byte[] Bytes, string ContentType);

public interface IReportService
{
    Task<ReportDto> SubmitAsync(Actor actor, int jobId, ReportUploadForm form);
    Task<ReportDto> GetAsync(int jobId);
    Task<ReportVerificationDto> VerifyAsync(int jobId);
    Task<StoredFile> GetPhotoAsync(Actor actor, int jobId, int photoId);
    Task<StoredFile> GetSignatureAsync(Actor actor, int jobId);
}

/// <summary>Job reports: notes, checklist answers, photos and the customer signature, with a tamper-evident hash.</summary>
public class ReportService : IReportService
{
    private const int MaxPhotos = 20;
    private const int MaxNotesLength = 5000;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IReportRepository _reports;
    private readonly IJobRepository _jobs;
    private readonly IJobTypeRepository _types;
    private readonly IDutyRepository _duty;
    private readonly IFileStore _files;
    private readonly IImageProcessor _images;
    private readonly IClock _clock;
    private readonly AppOptions _options;

    public ReportService(IReportRepository reports, IJobRepository jobs, IJobTypeRepository types, IDutyRepository duty,
        IFileStore files, IImageProcessor images, IClock clock, IOptions<AppOptions> options)
    {
        _reports = reports;
        _jobs = jobs;
        _types = types;
        _duty = duty;
        _files = files;
        _images = images;
        _clock = clock;
        _options = options.Value;
    }

    // ------------------------------------------------------------------ submit

    public async Task<ReportDto> SubmitAsync(Actor actor, int jobId, ReportUploadForm form)
    {
        // A retried upload returns the earlier result and never creates a duplicate.
        if (!Guid.TryParse(form.ClientRequestId, out var requestGuid))
            throw ApiException.Field("clientRequestId", "A client request id (a GUID) is required.");
        var requestId = requestGuid.ToString("D");

        var earlier = await _reports.GetByClientRequestAsync(requestId);
        if (earlier != null)
        {
            if (earlier.JobId != jobId || earlier.SubmittedBy != actor.UserId)
                throw new ApiException(409, "REQUEST_ID_REUSED", "This request id was already used for a different report.");
            return await BuildDtoAsync(earlier);
        }

        var job = await _jobs.GetAsync(jobId) ?? throw new ApiException(404, "NOT_FOUND", "Job not found.");
        if (job.AssignedTo != actor.UserId)
            throw new ApiException(403, "FORBIDDEN", "This job is not assigned to you.");
        if (job.Status != JobStatus.Started)
            throw new ApiException(409, "INVALID_TRANSITION", $"A report can only be submitted for a started job, but this job is {job.Status}.");
        if (await _reports.GetByJobAsync(jobId) != null)
            throw new ApiException(409, "REPORT_EXISTS", "A report was already submitted for this job.");

        // ---- outcome, notes
        var outcome = string.IsNullOrWhiteSpace(form.Outcome) ? ReportOutcome.Completed : form.Outcome.Trim().ToLowerInvariant();
        if (outcome != ReportOutcome.Completed && outcome != ReportOutcome.Failed)
            throw ApiException.Field("outcome", "The outcome must be \"completed\" or \"failed\".");
        var isFailure = outcome == ReportOutcome.Failed;

        var notes = (form.Notes ?? "").Trim();
        if (notes.Length > MaxNotesLength)
            throw ApiException.Field("notes", $"Notes can be at most {MaxNotesLength} characters.");
        if (isFailure && notes.Length == 0)
            throw ApiException.Field("notes", "Enter notes describing what you found.");

        // ---- checklist: one stored answer for every item of the job type's template
        var template = await _types.ChecklistAsync(job.JobTypeId);
        var answers = ParseJson<List<ChecklistAnswerRequest>>(form.Checklist, "checklist") ?? new();
        var known = template.Select(t => t.Id).ToHashSet();
        var unknown = answers.FirstOrDefault(a => !known.Contains(a.ChecklistItemId));
        if (unknown != null)
            throw ApiException.Field("checklist", $"Checklist item {unknown.ChecklistItemId} does not belong to this job type.");

        var checkedIds = answers.Where(a => a.IsChecked).Select(a => a.ChecklistItemId).ToHashSet();
        var results = template
            .Select(t => new ChecklistResultRecord { ChecklistItemId = t.Id, IsChecked = checkedIds.Contains(t.Id) })
            .ToList();

        var photos = form.Photos ?? new List<IFormFile>();
        if (photos.Count > MaxPhotos)
            throw ApiException.Field("photos", $"At most {MaxPhotos} photos can be sent with a report.");

        if (!isFailure)
        {
            // A completion report needs every required checklist item, at least one photo and a signature.
            var missing = template.Where(t => t.IsRequired && !checkedIds.Contains(t.Id)).Select(t => t.Label).ToList();
            if (missing.Count > 0)
                throw ApiException.Field("checklist", "Tick every required checklist item: " + string.Join(", ", missing) + ".");
            if (photos.Count == 0)
                throw ApiException.Field("photos", "Add at least one photo.");
            if (form.Signature == null)
                throw ApiException.Field("signature", "The customer signature is required.");
        }

        // ---- time and position
        var received = _clock.UtcNow;
        var (resolved, _) = ClockRules.ResolveAction(form.SubmittedAt, received, job.JobDate, _clock.Offset, _options.ClockDriftMinutes);
        var submittedAt = TruncateToMilliseconds(resolved);

        decimal? latitude = null, longitude = null;
        if (form.Latitude != null && form.Longitude != null)
        {
            if (form.Latitude is < -90 or > 90) throw ApiException.Field("latitude", "Latitude must be between -90 and 90.");
            if (form.Longitude is < -180 or > 180) throw ApiException.Field("longitude", "Longitude must be between -180 and 180.");

            // The position is stored only while a duty session is open; otherwise it is left empty.
            var session = await _duty.GetCoveringAsync(actor.UserId, submittedAt, TimeSpan.FromMinutes(_options.ClockDriftMinutes));
            if (session != null)
            {
                latitude = Math.Round((decimal)form.Latitude.Value, 6);
                longitude = Math.Round((decimal)form.Longitude.Value, 6);
            }
        }

        // ---- files: checked by content, re-encoded (metadata removed), stored outside the web root, hashed
        var photoInfo = ParseJson<List<PhotoInfoRequest>>(form.PhotoInfo, "photoInfo") ?? new();
        var savedPaths = new List<string>();
        try
        {
            var newPhotos = new List<NewPhoto>();
            for (var i = 0; i < photos.Count; i++)
            {
                var image = await _images.ProcessAsync(await ReadAsync(photos[i]), asPng: false, _options.MaxFileBytes);
                var path = $"reports/{jobId}/{Guid.NewGuid():N}-photo{image.Extension}";
                await _files.SaveAsync(path, image.Bytes);
                savedPaths.Add(path);

                var info = i < photoInfo.Count ? photoInfo[i] : null;
                newPhotos.Add(new NewPhoto
                {
                    FilePath = path,
                    FileHash = image.Sha256,
                    Caption = string.IsNullOrWhiteSpace(info?.Caption) ? null : Truncate(info!.Caption!.Trim(), 255),
                    TakenAt = TruncateToMilliseconds(info?.TakenAt ?? submittedAt)
                });
            }

            string? signaturePath = null, signatureHash = null;
            if (form.Signature != null)
            {
                var signature = await _images.ProcessAsync(await ReadAsync(form.Signature), asPng: true, _options.MaxFileBytes);
                signaturePath = $"reports/{jobId}/{Guid.NewGuid():N}-signature{signature.Extension}";
                await _files.SaveAsync(signaturePath, signature.Bytes);
                savedPaths.Add(signaturePath);
                signatureHash = signature.Sha256;
            }

            // ---- tamper-evident hash (photo ids increase in upload order, so the order here is the id order)
            var hash = ReportHasher.Hash(new ReportHashInput
            {
                JobId = jobId,
                TechnicianId = actor.UserId,
                SubmittedAtUtc = submittedAt,
                Notes = notes,
                Checklist = results.Select(r => (r.ChecklistItemId, r.IsChecked)).ToList(),
                Photos = newPhotos.Select((p, index) => (index + 1, p.FileHash)).ToList(),
                SignatureHash = signatureHash,
                Latitude = latitude,
                Longitude = longitude
            });

            var id = await _reports.CreateAsync(new NewReport
            {
                JobId = jobId,
                Outcome = outcome,
                Notes = notes,
                SignaturePath = signaturePath,
                SignatureHash = signatureHash,
                ReportHash = hash,
                SubmittedAt = submittedAt,
                SubmittedBy = actor.UserId,
                SubmittedLatitude = latitude,
                SubmittedLongitude = longitude,
                ClientRequestId = requestId,
                Checklist = results,
                Photos = newPhotos
            });

            if (id == null)
            {
                // Lost a race with another upload of the same report: keep that one, drop our files.
                foreach (var path in savedPaths) _files.DeleteQuietly(path);
                var winner = await _reports.GetByClientRequestAsync(requestId);
                if (winner != null) return await BuildDtoAsync(winner);
                throw new ApiException(409, "REPORT_EXISTS", "A report was already submitted for this job.");
            }

            return await BuildDtoAsync((await _reports.GetByJobAsync(jobId))!);
        }
        catch
        {
            // Nothing is half-saved: files written before a failure are removed.
            foreach (var path in savedPaths) _files.DeleteQuietly(path);
            throw;
        }
    }

    // ------------------------------------------------------------------ read and verify

    public async Task<ReportDto> GetAsync(int jobId)
    {
        await RequireJobAsync(jobId);
        var report = await _reports.GetByJobAsync(jobId)
                     ?? throw new ApiException(404, "NOT_FOUND", "No report was submitted for this job.");
        return await BuildDtoAsync(report);
    }

    /// <summary>Recomputes the hash from the database and from the files on disk and compares it with the stored hash.</summary>
    public async Task<ReportVerificationDto> VerifyAsync(int jobId)
    {
        await RequireJobAsync(jobId);
        var report = await _reports.GetByJobAsync(jobId)
                     ?? throw new ApiException(404, "NOT_FOUND", "No report was submitted for this job.");

        var problems = new List<string>();
        var photos = await _reports.ListPhotosAsync(report.Id);
        var results = await _reports.ListResultsAsync(report.Id);

        var photoHashes = new List<(int, string)>();
        foreach (var photo in photos)
        {
            var onDisk = await _files.ReadAsync(photo.FilePath);
            if (onDisk == null)
            {
                problems.Add($"Photo {photo.Id} is missing from storage.");
                photoHashes.Add((photo.Id, "missing"));
                continue;
            }
            var diskHash = ReportHasher.Sha256Hex(onDisk);
            if (!string.Equals(diskHash, photo.FileHash, StringComparison.OrdinalIgnoreCase))
                problems.Add($"Photo {photo.Id} was changed after the report was submitted.");
            photoHashes.Add((photo.Id, diskHash));
        }

        string? signatureHash = null;
        if (report.SignaturePath != null)
        {
            var onDisk = await _files.ReadAsync(report.SignaturePath);
            if (onDisk == null)
            {
                problems.Add("The signature is missing from storage.");
                signatureHash = "missing";
            }
            else
            {
                signatureHash = ReportHasher.Sha256Hex(onDisk);
                if (!string.Equals(signatureHash, report.SignatureHash, StringComparison.OrdinalIgnoreCase))
                    problems.Add("The signature was changed after the report was submitted.");
            }
        }

        var computed = ReportHasher.Hash(new ReportHashInput
        {
            JobId = report.JobId,
            TechnicianId = report.SubmittedBy,
            SubmittedAtUtc = report.SubmittedAt,
            Notes = report.Notes,
            Checklist = results.Select(r => (r.ChecklistItemId, r.IsChecked)).ToList(),
            Photos = photoHashes,
            SignatureHash = signatureHash,
            Latitude = report.SubmittedLatitude,
            Longitude = report.SubmittedLongitude
        });

        var matches = string.Equals(computed, report.ReportHash, StringComparison.OrdinalIgnoreCase);
        if (!matches && problems.Count == 0)
            problems.Add("The report content (notes, checklist, time, position or file hashes) does not match the hash stored at submission.");

        return new ReportVerificationDto
        {
            IsValid = matches && problems.Count == 0,
            StoredHash = report.ReportHash,
            ComputedHash = computed,
            CheckedAt = _clock.UtcNow,
            Problems = problems
        };
    }

    // ------------------------------------------------------------------ files

    public async Task<StoredFile> GetPhotoAsync(Actor actor, int jobId, int photoId)
    {
        await RequireAccessAsync(actor, jobId);
        var photo = await _reports.GetPhotoAsync(jobId, photoId)
                    ?? throw new ApiException(404, "NOT_FOUND", "Photo not found.");
        return await ReadStoredAsync(photo.FilePath);
    }

    public async Task<StoredFile> GetSignatureAsync(Actor actor, int jobId)
    {
        await RequireAccessAsync(actor, jobId);
        var report = await _reports.GetByJobAsync(jobId);
        if (report?.SignaturePath == null) throw new ApiException(404, "NOT_FOUND", "This report has no signature.");
        return await ReadStoredAsync(report.SignaturePath);
    }

    // ------------------------------------------------------------------ helpers

    private async Task<JobDto> RequireJobAsync(int jobId) =>
        await _jobs.GetAsync(jobId) ?? throw new ApiException(404, "NOT_FOUND", "Job not found.");

    /// <summary>Files are for the owning technician or a planner; ownership is checked on every request.</summary>
    private async Task RequireAccessAsync(Actor actor, int jobId)
    {
        var job = await RequireJobAsync(jobId);
        if (actor.IsFieldStaff && job.AssignedTo != actor.UserId)
            throw new ApiException(403, "FORBIDDEN", "This job is not assigned to you.");
    }

    private async Task<StoredFile> ReadStoredAsync(string path)
    {
        var bytes = await _files.ReadAsync(path) ?? throw new ApiException(404, "NOT_FOUND", "The file is missing from storage.");
        return new StoredFile(bytes, path.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
    }

    private async Task<ReportDto> BuildDtoAsync(ReportRecord report)
    {
        var photos = await _reports.ListPhotosAsync(report.Id);
        var checklist = await _reports.ListResultDetailsAsync(report.Id);
        return new ReportDto
        {
            Id = report.Id,
            JobId = report.JobId,
            Outcome = report.Outcome,
            Notes = report.Notes,
            SubmittedAt = report.SubmittedAt,
            SubmittedBy = report.SubmittedBy,
            SubmittedByName = await _reports.GetUserNameAsync(report.SubmittedBy) ?? "",
            HasSignature = report.SignaturePath != null,
            SignatureHash = report.SignatureHash,
            ReportHash = report.ReportHash,
            Checklist = checklist.ToList(),
            Photos = photos.Select(p => new ReportPhotoDto
            {
                Id = p.Id, Caption = p.Caption, TakenAt = p.TakenAt, FileHash = p.FileHash
            }).ToList()
        };
    }

    private async Task<byte[]> ReadAsync(IFormFile file)
    {
        if (file.Length > _options.MaxFileBytes)
            throw new ApiException(413, "PAYLOAD_TOO_LARGE", "Photos and signatures must be 10 MB or smaller.");
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory);
        return memory.ToArray();
    }

    private static T? ParseJson<T>(string? text, string field) where T : class
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            return JsonSerializer.Deserialize<T>(text, Json);
        }
        catch (JsonException)
        {
            throw ApiException.Field(field, "This field must be valid JSON in the documented shape.");
        }
    }

    /// <summary>The database keeps milliseconds; the hash must see exactly what the database will return.</summary>
    private static DateTime TruncateToMilliseconds(DateTime utc) =>
        new(utc.Ticks - utc.Ticks % TimeSpan.TicksPerMillisecond, DateTimeKind.Utc);

    private static string Truncate(string text, int max) => text.Length <= max ? text : text[..max];
}
