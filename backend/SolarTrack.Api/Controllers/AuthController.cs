using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Services;

namespace SolarTrack.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _auth;
    private readonly IValidator<LoginRequest> _loginValidator;

    public AuthController(IAuthService auth, IValidator<LoginRequest> loginValidator)
    {
        _auth = auth;
        _loginValidator = loginValidator;
    }

    /// <summary>Sign in. Returns a token and the landing page for the user's role.</summary>
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting("login")]
    public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
    {
        await _loginValidator.ValidateOrThrowAsync(request);
        return Ok(await _auth.LoginAsync(request));
    }

    /// <summary>The signed-in user (the role is read from the database on every request).</summary>
    [HttpGet("me")]
    [Authorize]
    public ActionResult<UserDto> Me()
    {
        return Ok(new UserDto
        {
            Id = int.Parse(User.FindFirst("sub")?.Value ?? "0"),
            Name = User.FindFirst("name")?.Value ?? "",
            Email = User.FindFirst("email")?.Value ?? "",
            Role = User.FindFirst("role")?.Value ?? ""
        });
    }
}
