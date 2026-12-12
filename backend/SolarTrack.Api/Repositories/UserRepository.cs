using Dapper;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public class UserRepository : IUserRepository
{
    private const string UserColumns = "id, name, email, password_hash, role, is_active";
    private const string AdminColumns = "id, name, email, role, is_active, created_at";
    private readonly IDbConnectionFactory _db;

    public UserRepository(IDbConnectionFactory db)
    {
        _db = db;
    }

    public async Task<UserRecord?> GetByEmailAsync(string email)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<UserRecord>(
            $"SELECT {UserColumns} FROM users WHERE email = @Email",
            new { Email = email });
    }

    public async Task<UserRecord?> GetByIdAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<UserRecord>(
            $"SELECT {UserColumns} FROM users WHERE id = @Id",
            new { Id = id });
    }

    public async Task<IReadOnlyList<TechnicianDto>> ListTechniciansAsync()
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<TechnicianDto>(
            "SELECT id, name, is_active FROM users WHERE role = 'field_staff' ORDER BY name");
        return rows.ToList();
    }

    public async Task<IReadOnlyList<UserRecord>> ListWithPendingPasswordAsync()
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<UserRecord>(
            $"SELECT {UserColumns} FROM users WHERE password_hash = '!pending'");
        return rows.ToList();
    }

    public async Task SetPasswordHashAsync(int id, string passwordHash)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            "UPDATE users SET password_hash = @PasswordHash, updated_at = UTC_TIMESTAMP(3) WHERE id = @Id",
            new { PasswordHash = passwordHash, Id = id });
    }

    public async Task<IReadOnlyList<UserAdminDto>> ListAsync(string? role, bool? isActive)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<UserAdminDto>(
            $@"SELECT {AdminColumns} FROM users
               WHERE (@Role IS NULL OR role = @Role) AND (@IsActive IS NULL OR is_active = @IsActive)
               ORDER BY name, id",
            new { Role = role, IsActive = isActive });
        return rows.ToList();
    }

    public async Task<UserAdminDto?> GetAdminDtoAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<UserAdminDto>(
            $"SELECT {AdminColumns} FROM users WHERE id = @Id", new { Id = id });
    }

    public async Task<bool> EmailInUseAsync(string email, int? exceptUserId)
    {
        await using var connection = await _db.OpenAsync();
        var count = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM users WHERE email = @Email AND (@ExceptId IS NULL OR id <> @ExceptId)",
            new { Email = email, ExceptId = exceptUserId });
        return count > 0;
    }

    public async Task<int> CreateAsync(string name, string email, string passwordHash, string role)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO users (name, email, password_hash, role, is_active)
              VALUES (@Name, @Email, @PasswordHash, @Role, 1);
              SELECT LAST_INSERT_ID();",
            new { Name = name, Email = email, PasswordHash = passwordHash, Role = role });
    }

    public async Task UpdateAsync(int id, string name, string email, string role)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            @"UPDATE users SET name = @Name, email = @Email, role = @Role, updated_at = UTC_TIMESTAMP(3)
              WHERE id = @Id",
            new { Id = id, Name = name, Email = email, Role = role });
    }

    public async Task SetActiveAsync(int id, bool isActive)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            "UPDATE users SET is_active = @IsActive, updated_at = UTC_TIMESTAMP(3) WHERE id = @Id",
            new { Id = id, IsActive = isActive });
    }

    public async Task<IReadOnlyList<OpenJobRef>> ListOpenJobsAsync(int userId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<OpenJobRef>(
            @"SELECT id, title, status, job_date FROM jobs
              WHERE assigned_to = @UserId AND status IN ('assigned','started') AND is_deleted = 0
              ORDER BY job_date, window_start, id",
            new { UserId = userId });
        return rows.ToList();
    }

    public async Task<int> AnonymiseFormerUsersAsync(DateTime cutoffUtc)
    {
        // A deactivated user whose last job (assigned to or created by them) is older than the cutoff.
        // With no jobs at all, the time the account was last changed is used instead.
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteAsync(
            @"UPDATE users u
              SET u.name = 'Former user',
                  u.email = CONCAT('former-', REPLACE(UUID(), '-', ''), '@removed.invalid'),
                  u.password_hash = '!removed',
                  u.updated_at = UTC_TIMESTAMP(3)
              WHERE u.is_active = 0
                AND u.name <> 'Former user'
                AND COALESCE(
                      (SELECT MAX(j.updated_at) FROM jobs j WHERE j.assigned_to = u.id OR j.created_by = u.id),
                      u.updated_at) < @Cutoff",
            new { Cutoff = cutoffUtc });
    }
}
