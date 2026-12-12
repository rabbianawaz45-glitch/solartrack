using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

/// <summary>Staff management. Administrator only. There is no DELETE: users are deactivated so job history stays intact.</summary>
[ApiController]
[Route("api/users")]
[Authorize(Roles = Roles.Administrator)]
public class UsersController : ControllerBase
{
    private readonly IUserService _users;
    private readonly IValidator<CreateUserRequest> _create;
    private readonly IValidator<UpdateUserRequest> _update;
    private readonly IValidator<ResetPasswordRequest> _reset;

    public UsersController(IUserService users, IValidator<CreateUserRequest> create,
        IValidator<UpdateUserRequest> update, IValidator<ResetPasswordRequest> reset)
    {
        _users = users;
        _create = create;
        _update = update;
        _reset = reset;
    }

    /// <summary>All users, optionally filtered by role (planner, field_staff, administrator) or active state.</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UserAdminDto>>> List([FromQuery] string? role, [FromQuery] bool? isActive)
        => Ok(await _users.ListAsync(role, isActive));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<UserAdminDto>> Get(int id) => Ok(await _users.GetAsync(id));

    [HttpPost]
    public async Task<ActionResult<UserAdminDto>> Create([FromBody] CreateUserRequest request)
    {
        await _create.ValidateOrThrowAsync(request);
        var created = await _users.CreateAsync(request);
        return Created($"/api/users/{created.Id}", created);
    }

    /// <summary>A role change takes effect on the user's next request (the role is read from the database).</summary>
    [HttpPut("{id:int}")]
    public async Task<ActionResult<UserAdminDto>> Update(int id, [FromBody] UpdateUserRequest request)
    {
        await _update.ValidateOrThrowAsync(request);
        return Ok(await _users.UpdateAsync(User.ToActor(), id, request));
    }

    /// <summary>Activate or deactivate. Refused (409, with the jobs listed in "details") while the user has Assigned or Started jobs.</summary>
    [HttpPatch("{id:int}/active")]
    public async Task<ActionResult<UserAdminDto>> SetActive(int id, [FromBody] SetActiveRequest request)
        => Ok(await _users.SetActiveAsync(User.ToActor(), id, request.IsActive));

    /// <summary>Sets a new password and invalidates the user's existing tokens (use for a lost phone).</summary>
    [HttpPost("{id:int}/reset-password")]
    public async Task<IActionResult> ResetPassword(int id, [FromBody] ResetPasswordRequest request)
    {
        await _reset.ValidateOrThrowAsync(request);
        await _users.ResetPasswordAsync(id, request.NewPassword);
        return NoContent();
    }
}
