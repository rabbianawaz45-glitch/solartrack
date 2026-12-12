using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/jobs")]
[Authorize]
public class JobsController : ControllerBase
{
    private readonly IJobService _jobs;
    private readonly IValidator<CreateJobRequest> _create;
    private readonly IValidator<UpdateJobRequest> _update;
    private readonly IValidator<AssignJobRequest> _assign;
    private readonly IValidator<StartJobRequest> _start;
    private readonly IValidator<CompleteJobRequest> _complete;
    private readonly IValidator<FailJobRequest> _fail;

    public JobsController(IJobService jobs, IValidator<CreateJobRequest> create, IValidator<UpdateJobRequest> update,
        IValidator<AssignJobRequest> assign, IValidator<StartJobRequest> start,
        IValidator<CompleteJobRequest> complete, IValidator<FailJobRequest> fail)
    {
        _jobs = jobs;
        _create = create;
        _update = update;
        _assign = assign;
        _start = start;
        _complete = complete;
        _fail = fail;
    }

    // ---------------------------------------------------------------- queries

    /// <summary>Planner list for the day and week views and for the dashboard cards (filter=overdue|atrisk|unassigned|inprogress|completedtoday).</summary>
    [HttpGet]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<JobDto>>> List([FromQuery] JobQuery query)
        => Ok(await _jobs.ListAsync(query));

    /// <summary>The signed-in technician's jobs for a date (default today), in the order they should be done.</summary>
    [HttpGet("mine")]
    [Authorize(Roles = Roles.FieldStaff)]
    public async Task<ActionResult<IReadOnlyList<JobDto>>> Mine([FromQuery] DateOnly? date)
        => Ok(await _jobs.ListMineAsync(User.ToActor(), date));

    /// <summary>One job. A technician can read only their own jobs.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<JobDto>> Get(int id) => Ok(await _jobs.GetAsync(User.ToActor(), id));

    /// <summary>The status trail (screen O9). Shows arrival distance, accuracy and warning, never coordinates.</summary>
    [HttpGet("{id:int}/history")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<HistoryEntryDto>>> History(int id)
        => Ok(await _jobs.GetHistoryAsync(id));

    // ---------------------------------------------------------------- planner actions

    /// <summary>Create a job. Add assignedTo to create and assign in one save.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<JobSaveResponse>> Create([FromBody] CreateJobRequest request)
    {
        await _create.ValidateOrThrowAsync(request);
        var saved = await _jobs.CreateAsync(User.ToActor(), request);
        return Created($"/api/jobs/{saved.Job.Id}", saved);
    }

    /// <summary>Edit a job that is still Created or Assigned. Carries the version; 409 if someone else changed it.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<JobSaveResponse>> Update(int id, [FromBody] UpdateJobRequest request)
    {
        await _update.ValidateOrThrowAsync(request);
        return Ok(await _jobs.UpdateAsync(User.ToActor(), id, request));
    }

    /// <summary>Remove a job before it is started (Created or Assigned). The job is flagged, not erased. Example: DELETE /api/jobs/5?version=3</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<IActionResult> Delete(int id, [FromQuery] int version)
    {
        if (version <= 0) throw ApiException.Field("version", "The job version is required.");
        await _jobs.DeleteAsync(User.ToActor(), id, version);
        return NoContent();
    }

    /// <summary>Assign a Created job or reassign an Assigned one (different technician and/or date).</summary>
    [HttpPost("{id:int}/assign")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<JobSaveResponse>> Assign(int id, [FromBody] AssignJobRequest request)
    {
        await _assign.ValidateOrThrowAsync(request);
        return Ok(await _jobs.AssignAsync(User.ToActor(), id, request));
    }

    /// <summary>Create a follow-up job from a Failed job (copies the site and type and links to the failed job).</summary>
    [HttpPost("{id:int}/follow-up")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<JobSaveResponse>> FollowUp(int id, [FromBody] FollowUpRequest? request)
    {
        var saved = await _jobs.FollowUpAsync(User.ToActor(), id, request ?? new FollowUpRequest());
        return Created($"/api/jobs/{saved.Job.Id}", saved);
    }

    // ---------------------------------------------------------------- status changes

    /// <summary>Start a job. Needs an open duty session (409 DUTY_REQUIRED) and the job's date to be today (409 NOT_JOB_DATE).</summary>
    [HttpPost("{id:int}/start")]
    [Authorize(Roles = Roles.FieldStaff)]
    public async Task<ActionResult<JobDto>> Start(int id, [FromBody] StartJobRequest request)
    {
        await _start.ValidateOrThrowAsync(request);
        return Ok(await _jobs.StartAsync(User.ToActor(), id, request));
    }

    /// <summary>Complete a Started job. The completion report must already be submitted.</summary>
    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = Roles.FieldStaff)]
    public async Task<ActionResult<JobDto>> Complete(int id, [FromBody] CompleteJobRequest request)
    {
        await _complete.ValidateOrThrowAsync(request);
        return Ok(await _jobs.CompleteAsync(User.ToActor(), id, request));
    }

    /// <summary>Fail a Started job with a written reason. A planner or administrator may do this on the technician's behalf.</summary>
    [HttpPost("{id:int}/fail")]
    public async Task<ActionResult<JobDto>> Fail(int id, [FromBody] FailJobRequest request)
    {
        await _fail.ValidateOrThrowAsync(request);
        return Ok(await _jobs.FailAsync(User.ToActor(), id, request));
    }
}
