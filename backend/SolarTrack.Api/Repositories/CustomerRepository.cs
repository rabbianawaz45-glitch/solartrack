using Dapper;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public class CustomerRepository : ICustomerRepository
{
    private const string Select =
        @"SELECT c.id, c.name, c.phone, c.email,
                 (SELECT COUNT(*) FROM sites s WHERE s.customer_id = c.id) AS site_count
          FROM customers c";
    private readonly IDbConnectionFactory _db;

    public CustomerRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<IReadOnlyList<CustomerDto>> ListAsync(string? search)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<CustomerDto>(
            Select + @" WHERE (@Search IS NULL OR c.name LIKE @Pattern OR c.phone LIKE @Pattern OR c.email LIKE @Pattern)
                        ORDER BY c.name, c.id",
            new { Search = search, Pattern = search == null ? null : "%" + EscapeLike(search) + "%" });
        return rows.ToList();
    }

    public async Task<CustomerDto?> GetAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<CustomerDto>(Select + " WHERE c.id = @Id", new { Id = id });
    }

    public async Task<int> CreateAsync(CustomerRequest request)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO customers (name, phone, email) VALUES (@Name, @Phone, @Email);
              SELECT LAST_INSERT_ID();", request);
    }

    public async Task UpdateAsync(int id, CustomerRequest request)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            @"UPDATE customers SET name = @Name, phone = @Phone, email = @Email, updated_at = UTC_TIMESTAMP(3)
              WHERE id = @Id",
            new { Id = id, request.Name, request.Phone, request.Email });
    }

    public async Task DeleteAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync("DELETE FROM customers WHERE id = @Id", new { Id = id });
    }

    public async Task<int> CountSitesAsync(int customerId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM sites WHERE customer_id = @Id", new { Id = customerId });
    }

    public async Task<int> CountJobsAsync(int customerId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"SELECT COUNT(*) FROM jobs j JOIN sites s ON s.id = j.site_id WHERE s.customer_id = @Id",
            new { Id = customerId });
    }

    internal static string EscapeLike(string text) =>
        text.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}

public class SiteRepository : ISiteRepository
{
    private const string Select =
        @"SELECT s.id, s.customer_id, c.name AS customer_name, s.address, s.latitude, s.longitude
          FROM sites s JOIN customers c ON c.id = s.customer_id";
    private readonly IDbConnectionFactory _db;

    public SiteRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<IReadOnlyList<SiteDto>> ListAsync(int? customerId, string? search)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<SiteDto>(
            Select + @" WHERE (@CustomerId IS NULL OR s.customer_id = @CustomerId)
                          AND (@Search IS NULL OR s.address LIKE @Pattern OR c.name LIKE @Pattern)
                        ORDER BY c.name, s.id",
            new
            {
                CustomerId = customerId,
                Search = search,
                Pattern = search == null ? null : "%" + CustomerRepository.EscapeLike(search) + "%"
            });
        return rows.ToList();
    }

    public async Task<SiteDto?> GetAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<SiteDto>(Select + " WHERE s.id = @Id", new { Id = id });
    }

    public async Task<int> CreateAsync(SiteRequest request)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO sites (customer_id, address, latitude, longitude)
              VALUES (@CustomerId, @Address, @Latitude, @Longitude);
              SELECT LAST_INSERT_ID();", request);
    }

    public async Task UpdateAsync(int id, SiteRequest request)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync(
            @"UPDATE sites SET customer_id = @CustomerId, address = @Address, latitude = @Latitude,
                               longitude = @Longitude, updated_at = UTC_TIMESTAMP(3)
              WHERE id = @Id",
            new { Id = id, request.CustomerId, request.Address, request.Latitude, request.Longitude });
    }

    public async Task DeleteAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        await connection.ExecuteAsync("DELETE FROM sites WHERE id = @Id", new { Id = id });
    }

    public async Task<int> CountJobsAsync(int siteId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM jobs WHERE site_id = @Id", new { Id = siteId });
    }
}

public class JobTypeRepository : IJobTypeRepository
{
    private readonly IDbConnectionFactory _db;

    public JobTypeRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<IReadOnlyList<JobTypeDto>> ListAsync(bool includeInactive)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<JobTypeDto>(
            "SELECT id, name, is_active FROM job_types WHERE (@All = 1 OR is_active = 1) ORDER BY id",
            new { All = includeInactive ? 1 : 0 });
        return rows.ToList();
    }

    public async Task<JobTypeDto?> GetAsync(int id)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<JobTypeDto>(
            "SELECT id, name, is_active FROM job_types WHERE id = @Id", new { Id = id });
    }

    public async Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(int jobTypeId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<ChecklistItemDto>(
            @"SELECT id, label, sort_order, is_required FROM checklist_items
              WHERE job_type_id = @Id ORDER BY sort_order",
            new { Id = jobTypeId });
        return rows.ToList();
    }
}
