using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/locations")]
[Authorize]
public class LocationsController : ControllerBase
{
    private readonly ILocationService _locations;
    private readonly IValidator<PingRequest> _validator;

    public LocationsController(ILocationService locations, IValidator<PingRequest> validator)
    {
        _locations = locations;
        _validator = validator;
    }

    /// <summary>One ping. 403 NO_DUTY_SESSION (and nothing stored) when the technician is not on duty. Pings are never queued offline.</summary>
    [HttpPost]
    [Authorize(Roles = Roles.FieldStaff)]
    public async Task<IActionResult> Post([FromBody] PingRequest request)
    {
        await _validator.ValidateOrThrowAsync(request);
        await _locations.RecordAsync(User.ToActor(), request);
        return NoContent();
    }

    /// <summary>Live map (O8): each on-duty technician's latest position and the Started job they are on. The request is logged.</summary>
    [HttpGet("current")]
    [Authorize(Roles = Roles.PlannerOrAdmin)]
    public async Task<ActionResult<IReadOnlyList<CurrentLocationDto>>> Current()
        => Ok(await _locations.CurrentAsync(User.ToActor()));
}
