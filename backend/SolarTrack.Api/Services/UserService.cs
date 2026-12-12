using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IUserService
{
    Task<IReadOnlyList<UserAdminDto>> ListAsync(string? role, bool? isActive);
    Task<UserAdminDto> GetAsync(int id);
    Task<UserAdminDto> CreateAsync(CreateUserRequest request);
    Task<UserAdminDto> UpdateAsync(Actor actor, int id, UpdateUserRequest request);
    Task<UserAdminDto> SetActiveAsync(Actor actor, int id, bool isActive);
    Task ResetPasswordAsync(int id, string newPassword);
}

/// <summary>Staff management (administrator). Users are deactivated, never deleted, so job history stays intact.</summary>
public class UserService : IUserService
{
    private readonly IUserRepository _users;
    private readonly IDutyRepository _duty;
    private readonly IPasswordService _passwords;
    private readonly IClock _clock;
    private readonly ILogger<UserService> _logger;

    public UserService(IUserRepository users, IDutyRepository duty, IPasswordService passwords, IClock clock,
        ILogger<UserService> logger)
    {
        _users = users;
        _duty = duty;
        _passwords = passwords;
        _clock = clock;
        _logger = logger;
    }

    public Task<IReadOnlyList<UserAdminDto>> ListAsync(string? role, bool? isActive) => _users.ListAsync(role, isActive);

    public async Task<UserAdminDto> GetAsync(int id) =>
        await _users.GetAdminDtoAsync(id) ?? throw new ApiException(404, "NOT_FOUND", "User not found.");

    public async Task<UserAdminDto> CreateAsync(CreateUserRequest request)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await _users.EmailInUseAsync(email, null))
            throw ApiException.Field("email", "This email is already in use.");

        var id = await _users.CreateAsync(request.Name.Trim(), email, _passwords.Hash(request.Password), request.Role);
        _logger.LogInformation("User {UserId} created with role {Role}", id, request.Role);
        return await GetAsync(id);
    }

    public async Task<UserAdminDto> UpdateAsync(Actor actor, int id, UpdateUserRequest request)
    {
        var current = await GetAsync(id);
        var email = request.Email.Trim().ToLowerInvariant();

        if (await _users.EmailInUseAsync(email, id))
            throw ApiException.Field("email", "This email is already in use.");

        if (request.Role != current.Role)
        {
            if (actor.UserId == id)
                throw new ApiException(409, "CANNOT_CHANGE_OWN_ROLE", "You cannot change your own role.");

            // A technician who still holds open jobs cannot stop being a technician.
            if (current.Role == Roles.FieldStaff)
            {
                var open = await _users.ListOpenJobsAsync(id);
                if (open.Count > 0) throw OpenJobs(open, "change this user's role");
            }
        }

        // The role is read from the database on every request, so the change applies at the user's next request.
        await _users.UpdateAsync(id, request.Name.Trim(), email, request.Role);
        return await GetAsync(id);
    }

    public async Task<UserAdminDto> SetActiveAsync(Actor actor, int id, bool isActive)
    {
        var current = await GetAsync(id);
        if (current.IsActive == isActive) return current;

        if (!isActive)
        {
            if (actor.UserId == id)
                throw new ApiException(409, "CANNOT_DEACTIVATE_SELF", "You cannot deactivate your own account.");

            // Refused while the user holds Assigned or Started jobs; the response lists them so they can be
            // reassigned or removed (Assigned) or failed on the technician's behalf (Started) first.
            var open = await _users.ListOpenJobsAsync(id);
            if (open.Count > 0) throw OpenJobs(open, "deactivate this user");

            await _duty.EndOpenAsync(id, _clock.UtcNow, "manual");
        }

        await _users.SetActiveAsync(id, isActive);
        return await GetAsync(id);
    }

    /// <summary>A password reset ends every token the user already holds (the token carries a stamp of the old hash).</summary>
    public async Task ResetPasswordAsync(int id, string newPassword)
    {
        await GetAsync(id);
        await _users.SetPasswordHashAsync(id, _passwords.Hash(newPassword));
        _logger.LogInformation("Password reset for user {UserId}", id);
    }

    private static ApiException OpenJobs(IReadOnlyList<OpenJobRef> jobs, string what) =>
        new(409, "USER_HAS_OPEN_JOBS",
            $"You cannot {what} while they have {jobs.Count} Assigned or Started job(s). " +
            "Reassign or remove the Assigned jobs and fail the Started jobs first.",
            null, jobs);
}
