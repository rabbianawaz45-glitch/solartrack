using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;

namespace SolarTrack.Api.Services;

public interface IStaffService
{
    Task<IReadOnlyList<TechnicianDto>> ListTechniciansAsync();
}

public class StaffService : IStaffService
{
    private readonly IUserRepository _users;

    public StaffService(IUserRepository users)
    {
        _users = users;
    }

    public Task<IReadOnlyList<TechnicianDto>> ListTechniciansAsync() => _users.ListTechniciansAsync();
}
