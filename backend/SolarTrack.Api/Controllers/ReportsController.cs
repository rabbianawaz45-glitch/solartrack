using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/jobs/{jobId:int}")]
[Authorize]
public class ReportsController : ControllerBase
{
    private const long UploadLimit = 220L * 1024 * 1024;
    private readonly IReportService _reports;

    public ReportsController(IReportService reports) { _reports = reports; }

    /// <summary>
    /// Submit the report for a Started job (multipart form: notes, checklist JSON, photos, signature, outcome).
    /// A completion report needs every required checklist item, at least one photo and a signature.
    /// A failure report (outcome=failed) needs only notes. A retried upload with the same clientRequestId returns the earlier result.
    /// </summary>
    [HttpPost("report")]
    [Authorize(Roles = Roles.FieldStaff)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(UploadLimit)]
    [RequestFormLimits(MultipartBodyLengthLimit = UploadLimit)]
    public async Task<ActionResult<ReportDto>> Submit(int jobId, [FromForm] ReportUploadForm form)
        => Ok(await _reports.SubmitAsync(User.ToActor(), jobId, form));

    [HttpGet("report")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<ReportDto>> Get(int jobId) => Ok(await _reports.GetAsync(jobId));

    /// <summary>Recomputes the report hash and compares it with the one stored at submission.</summary>
    [HttpGet("report/verify")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<ReportVerificationDto>> Verify(int jobId) => Ok(await _reports.VerifyAsync(jobId));

    /// <summary>A photo file (owning technician or planner).</summary>
    [HttpGet("photos/{photoId:int}")]
    public async Task<IActionResult> Photo(int jobId, int photoId)
    {
        var file = await _reports.GetPhotoAsync(User.ToActor(), jobId, photoId);
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(file.Bytes, file.ContentType);
    }

    /// <summary>The customer's signature (owning technician or planner).</summary>
    [HttpGet("signature")]
    public async Task<IActionResult> Signature(int jobId)
    {
        var file = await _reports.GetSignatureAsync(User.ToActor(), jobId);
        Response.Headers.CacheControl = "private, max-age=3600";
        return File(file.Bytes, file.ContentType);
    }
}
