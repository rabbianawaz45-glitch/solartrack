using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IAuthService
{
    Task<LoginResponse> LoginAsync(LoginRequest request);
}

public class AuthService : IAuthService
{
    private readonly IUserRepository _users;
    private readonly IPasswordService _passwords;
    private readonly ITokenService _tokens;
    private readonly ILogger<AuthService> _logger;

    public AuthService(IUserRepository users, IPasswordService passwords,
        ITokenService tokens, ILogger<AuthService> logger)
    {
        _users = users;
        _passwords = passwords;
        _tokens = tokens;
        _logger = logger;
    }

    public async Task<LoginResponse> LoginAsync(LoginRequest request)
    {
        var user = await _users.GetByEmailAsync(request.Email.Trim());

        // One message for every failure, so the response never reveals which emails exist.
        if (user == null || !user.IsActive || !_passwords.Verify(user.PasswordHash, request.Password))
        {
            _logger.LogWarning("Failed sign-in attempt for {Email}", request.Email);
            throw new ApiException(401, "INVALID_CREDENTIALS", "Email or password is incorrect.");
        }

        var (token, expiresAtUtc) = _tokens.Create(user);
        return new LoginResponse
        {
            Token = token,
            ExpiresAtUtc = expiresAtUtc,
            User = new UserDto { Id = user.Id, Name = user.Name, Email = user.Email, Role = user.Role },
            LandingPath = LandingPathFor(user.Role)
        };
    }

    /// <summary>The correct landing page for each role (specification screen O1).</summary>
    private static string LandingPathFor(string role) => role switch
    {
        Roles.Administrator => "/office/dashboard",
        Roles.Planner => "/office/day-view",
        _ => "/field/jobs"
    };
}
