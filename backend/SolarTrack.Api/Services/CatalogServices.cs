using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface ICustomerService
{
    Task<IReadOnlyList<CustomerDto>> ListAsync(string? search);
    Task<CustomerDto> GetAsync(int id);
    Task<CustomerDto> CreateAsync(CustomerRequest request);
    Task<CustomerDto> UpdateAsync(int id, CustomerRequest request);
    Task DeleteAsync(int id);
}

public class CustomerService : ICustomerService
{
    private readonly ICustomerRepository _customers;

    public CustomerService(ICustomerRepository customers) { _customers = customers; }

    public Task<IReadOnlyList<CustomerDto>> ListAsync(string? search) =>
        _customers.ListAsync(string.IsNullOrWhiteSpace(search) ? null : search.Trim());

    public async Task<CustomerDto> GetAsync(int id) =>
        await _customers.GetAsync(id) ?? throw new ApiException(404, "NOT_FOUND", "Customer not found.");

    public async Task<CustomerDto> CreateAsync(CustomerRequest request)
    {
        var id = await _customers.CreateAsync(Clean(request));
        return await GetAsync(id);
    }

    public async Task<CustomerDto> UpdateAsync(int id, CustomerRequest request)
    {
        await GetAsync(id);
        await _customers.UpdateAsync(id, Clean(request));
        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        await GetAsync(id);

        // A customer with any job (even a removed one) keeps its history: the status trail and reports stay
        // attached to a real site and customer.
        if (await _customers.CountJobsAsync(id) > 0)
            throw new ApiException(409, "HAS_JOB_HISTORY", "This customer has job history and cannot be deleted");
        if (await _customers.CountSitesAsync(id) > 0)
            throw new ApiException(409, "HAS_SITES", "This customer still has sites");

        await _customers.DeleteAsync(id);
    }

    private static CustomerRequest Clean(CustomerRequest r) => new()
    {
        Name = r.Name.Trim(),
        Phone = r.Phone.Trim(),
        Email = r.Email.Trim()
    };
}

public interface ISiteService
{
    Task<IReadOnlyList<SiteDto>> ListAsync(int? customerId, string? search);
    Task<SiteDto> GetAsync(int id);
    Task<SiteDto> CreateAsync(SiteRequest request);
    Task<SiteDto> UpdateAsync(int id, SiteRequest request);
    Task DeleteAsync(int id);
}

public class SiteService : ISiteService
{
    private readonly ISiteRepository _sites;
    private readonly ICustomerRepository _customers;

    public SiteService(ISiteRepository sites, ICustomerRepository customers)
    {
        _sites = sites;
        _customers = customers;
    }

    public Task<IReadOnlyList<SiteDto>> ListAsync(int? customerId, string? search) =>
        _sites.ListAsync(customerId, string.IsNullOrWhiteSpace(search) ? null : search.Trim());

    public async Task<SiteDto> GetAsync(int id) =>
        await _sites.GetAsync(id) ?? throw new ApiException(404, "NOT_FOUND", "Site not found.");

    public async Task<SiteDto> CreateAsync(SiteRequest request)
    {
        await EnsureCustomerAsync(request.CustomerId);
        var id = await _sites.CreateAsync(Clean(request));
        return await GetAsync(id);
    }

    public async Task<SiteDto> UpdateAsync(int id, SiteRequest request)
    {
        var current = await GetAsync(id);
        await EnsureCustomerAsync(request.CustomerId);

        // Moving a site that has jobs to another customer would rewrite the history of those jobs.
        if (request.CustomerId != current.CustomerId && await _sites.CountJobsAsync(id) > 0)
            throw new ApiException(409, "HAS_JOB_HISTORY", "This site has job history, so it cannot move to another customer");

        await _sites.UpdateAsync(id, Clean(request));
        return await GetAsync(id);
    }

    public async Task DeleteAsync(int id)
    {
        await GetAsync(id);
        if (await _sites.CountJobsAsync(id) > 0)
            throw new ApiException(409, "HAS_JOB_HISTORY", "This site has job history and cannot be deleted");
        await _sites.DeleteAsync(id);
    }

    private async Task EnsureCustomerAsync(int customerId)
    {
        if (await _customers.GetAsync(customerId) == null)
            throw ApiException.Field("customerId", "The selected customer does not exist.");
    }

    private static SiteRequest Clean(SiteRequest r) => new()
    {
        CustomerId = r.CustomerId,
        Address = r.Address.Trim(),
        Latitude = Math.Round(r.Latitude, 6),
        Longitude = Math.Round(r.Longitude, 6)
    };
}

public interface IReferenceService
{
    Task<IReadOnlyList<JobTypeDto>> JobTypesAsync(bool includeInactive);
    Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(int jobTypeId);
}

public class ReferenceService : IReferenceService
{
    private readonly IJobTypeRepository _types;

    public ReferenceService(IJobTypeRepository types) { _types = types; }

    public Task<IReadOnlyList<JobTypeDto>> JobTypesAsync(bool includeInactive) => _types.ListAsync(includeInactive);

    public async Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(int jobTypeId)
    {
        if (await _types.GetAsync(jobTypeId) == null)
            throw new ApiException(404, "NOT_FOUND", "Job type not found.");
        return await _types.ChecklistAsync(jobTypeId);
    }
}
