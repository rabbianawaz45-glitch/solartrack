using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/duty")]
[Authorize(Roles = Roles.FieldStaff)]
public class DutyController : ControllerBase
{
    private readonly IDutyService _duty;

    public DutyController(IDutyService duty) { _duty = duty; }

    /// <summary>Go on duty. Needs a job for today (409 NO_JOB_TODAY). Replaces a session that is already open.</summary>
    [HttpPost("start")]
    public async Task<ActionResult<DutyStateDto>> Start() => Ok(await _duty.StartAsync(User.ToActor()));

    /// <summary>Go off duty. Ending a session that is already ended is success.</summary>
    [HttpPost("end")]
    public async Task<ActionResult<DutyStateDto>> End([FromBody] EndDutyRequest? request)
        => Ok(await _duty.EndAsync(User.ToActor(), request ?? new EndDutyRequest()));

    /// <summary>Current duty state (screens F2 and F5).</summary>
    [HttpGet("current")]
    public async Task<ActionResult<DutyStateDto>> Current() => Ok(await _duty.CurrentAsync(User.ToActor()));

    /// <summary>Screen F5: the location data held about the signed-in technician.</summary>
    [HttpGet("my-data")]
    public async Task<ActionResult<MyDataDto>> MyData() => Ok(await _duty.MyDataAsync(User.ToActor()));
}
