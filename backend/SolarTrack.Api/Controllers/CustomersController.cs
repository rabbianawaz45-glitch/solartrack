using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/customers")]
[Authorize(Roles = Roles.PlannerOrAdmin)]
public class CustomersController : ControllerBase
{
    private readonly ICustomerService _customers;
    private readonly IValidator<CustomerRequest> _validator;

    public CustomersController(ICustomerService customers, IValidator<CustomerRequest> validator)
    {
        _customers = customers;
        _validator = validator;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CustomerDto>>> List([FromQuery] string? search)
        => Ok(await _customers.ListAsync(search));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CustomerDto>> Get(int id) => Ok(await _customers.GetAsync(id));

    [HttpPost]
    public async Task<ActionResult<CustomerDto>> Create([FromBody] CustomerRequest request)
    {
        await _validator.ValidateOrThrowAsync(request);
        var created = await _customers.CreateAsync(request);
        return Created($"/api/customers/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CustomerDto>> Update(int id, [FromBody] CustomerRequest request)
    {
        await _validator.ValidateOrThrowAsync(request);
        return Ok(await _customers.UpdateAsync(id, request));
    }

    /// <summary>409 when the customer has job history (even removed jobs) or still has sites.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _customers.DeleteAsync(id);
        return NoContent();
    }
}

[ApiController]
[Route("api/sites")]
[Authorize(Roles = Roles.PlannerOrAdmin)]
public class SitesController : ControllerBase
{
    private readonly ISiteService _sites;
    private readonly IValidator<SiteRequest> _validator;

    public SitesController(ISiteService sites, IValidator<SiteRequest> validator)
    {
        _sites = sites;
        _validator = validator;
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SiteDto>>> List([FromQuery] int? customerId, [FromQuery] string? search)
        => Ok(await _sites.ListAsync(customerId, search));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SiteDto>> Get(int id) => Ok(await _sites.GetAsync(id));

    [HttpPost]
    public async Task<ActionResult<SiteDto>> Create([FromBody] SiteRequest request)
    {
        await _validator.ValidateOrThrowAsync(request);
        var created = await _sites.CreateAsync(request);
        return Created($"/api/sites/{created.Id}", created);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<SiteDto>> Update(int id, [FromBody] SiteRequest request)
    {
        await _validator.ValidateOrThrowAsync(request);
        return Ok(await _sites.UpdateAsync(id, request));
    }

    /// <summary>409 when any job (even a removed one) was ever done at this site.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        await _sites.DeleteAsync(id);
        return NoContent();
    }
}

[ApiController]
[Route("api/jobtypes")]
[Authorize]
public class JobTypesController : ControllerBase
{
    private readonly IReferenceService _reference;

    public JobTypesController(IReferenceService reference) { _reference = reference; }

    /// <summary>The job types available for new jobs. Add includeInactive=true to see hidden ones.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<JobTypeDto>>> List([FromQuery] bool includeInactive = false)
        => Ok(await _reference.JobTypesAsync(includeInactive));

    /// <summary>The checklist template of a job type.</summary>
    [HttpGet("{id:int}/checklist")]
    public async Task<ActionResult<IReadOnlyList<ChecklistItemDto>>> Checklist(int id)
        => Ok(await _reference.ChecklistAsync(id));
}
