using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/dashboard")]
[Authorize(Roles = Roles.PlannerOrAdmin)]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard) { _dashboard = dashboard; }

    /// <summary>Completed today, in progress, overdue, unassigned and at-risk jobs, all counted in SQL.</summary>
    [HttpGet]
    public async Task<ActionResult<DashboardDto>> Get() => Ok(await _dashboard.GetAsync());
}
