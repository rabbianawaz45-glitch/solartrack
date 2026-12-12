using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/technicians")]
[Authorize(Roles = Roles.PlannerOrAdmin)]
public class TechniciansController : ControllerBase
{
    private readonly IStaffService _staff;

    public TechniciansController(IStaffService staff)
    {
        _staff = staff;
    }

    /// <summary>Read-only list of field staff, used to pick a technician when assigning a job.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TechnicianDto>>> Get()
    {
        return Ok(await _staff.ListTechniciansAsync());
    }
}
