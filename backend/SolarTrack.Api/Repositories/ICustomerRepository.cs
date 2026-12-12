using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface ICustomerRepository
{
    Task<IReadOnlyList<CustomerDto>> ListAsync(string? search);
    Task<CustomerDto?> GetAsync(int id);
    Task<int> CreateAsync(CustomerRequest request);
    Task UpdateAsync(int id, CustomerRequest request);
    Task DeleteAsync(int id);
    Task<int> CountSitesAsync(int customerId);
    /// <summary>Jobs at any site of the customer, including removed ones.</summary>
    Task<int> CountJobsAsync(int customerId);
}

public interface ISiteRepository
{
    Task<IReadOnlyList<SiteDto>> ListAsync(int? customerId, string? search);
    Task<SiteDto?> GetAsync(int id);
    Task<int> CreateAsync(SiteRequest request);
    Task UpdateAsync(int id, SiteRequest request);
    Task DeleteAsync(int id);
    /// <summary>Jobs at the site, including removed ones.</summary>
    Task<int> CountJobsAsync(int siteId);
}

public interface IJobTypeRepository
{
    Task<IReadOnlyList<JobTypeDto>> ListAsync(bool includeInactive);
    Task<JobTypeDto?> GetAsync(int id);
    Task<IReadOnlyList<ChecklistItemDto>> ChecklistAsync(int jobTypeId);
}
