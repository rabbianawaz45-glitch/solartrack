using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface IUserRepository
{
    Task<UserRecord?> GetByEmailAsync(string email);
    Task<UserRecord?> GetByIdAsync(int id);
    Task<IReadOnlyList<TechnicianDto>> ListTechniciansAsync();
    Task<IReadOnlyList<UserRecord>> ListWithPendingPasswordAsync();
    Task SetPasswordHashAsync(int id, string passwordHash);

    Task<IReadOnlyList<UserAdminDto>> ListAsync(string? role, bool? isActive);
    Task<UserAdminDto?> GetAdminDtoAsync(int id);
    Task<bool> EmailInUseAsync(string email, int? exceptUserId);
    Task<int> CreateAsync(string name, string email, string passwordHash, string role);
    Task UpdateAsync(int id, string name, string email, string role);
    Task SetActiveAsync(int id, bool isActive);
    /// <summary>Assigned or Started jobs (not removed) that still belong to this user.</summary>
    Task<IReadOnlyList<OpenJobRef>> ListOpenJobsAsync(int userId);
    /// <summary>Replaces name and email of long-deactivated users with "Former user" and a random id.</summary>
    Task<int> AnonymiseFormerUsersAsync(DateTime cutoffUtc);
}
