using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public interface IReportRepository
{
    Task<ReportRecord?> GetByJobAsync(int jobId);
    Task<ReportRecord?> GetByClientRequestAsync(string clientRequestId);
    /// <summary>
    /// Saves the report, its checklist answers and its photos in one transaction. Returns the report id, or null when
    /// the job already has a report or the client request id was already used (nothing is saved then).
    /// </summary>
    Task<int?> CreateAsync(NewReport report);
    Task<IReadOnlyList<PhotoRecord>> ListPhotosAsync(int reportId);
    Task<PhotoRecord?> GetPhotoAsync(int jobId, int photoId);
    Task<IReadOnlyList<ChecklistResultRecord>> ListResultsAsync(int reportId);
    Task<IReadOnlyList<ReportChecklistDto>> ListResultDetailsAsync(int reportId);
    Task<string?> GetUserNameAsync(int userId);
}
