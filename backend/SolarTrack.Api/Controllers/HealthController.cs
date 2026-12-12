using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/health")]
[AllowAnonymous]
public class HealthController : ControllerBase
{
    private readonly IHealthService _health;

    public HealthController(IHealthService health)
    {
        _health = health;
    }

    /// <summary>Checks that the API is running and can reach MySQL.</summary>
    [HttpGet]
    public async Task<ActionResult<HealthResponse>> Get()
    {
        return Ok(await _health.CheckAsync());
    }
}
