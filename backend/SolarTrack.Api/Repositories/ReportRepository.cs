using Dapper;
using MySqlConnector;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;

namespace SolarTrack.Api.Repositories;

public class ReportRepository : IReportRepository
{
    private const string ReportColumns =
        @"id, job_id, outcome, notes, signature_path, signature_hash, report_hash, submitted_at, submitted_by,
          submitted_latitude, submitted_longitude, CONCAT(client_request_id) AS client_request_id";
    private readonly IDbConnectionFactory _db;

    public ReportRepository(IDbConnectionFactory db) { _db = db; }

    public async Task<ReportRecord?> GetByJobAsync(int jobId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<ReportRecord>(
            $"SELECT {ReportColumns} FROM job_reports WHERE job_id = @JobId", new { JobId = jobId });
    }

    public async Task<ReportRecord?> GetByClientRequestAsync(string clientRequestId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<ReportRecord>(
            $"SELECT {ReportColumns} FROM job_reports WHERE client_request_id = @Id", new { Id = clientRequestId });
    }

    public async Task<int?> CreateAsync(NewReport report)
    {
        await using var connection = await _db.OpenAsync();
        await using var tx = await connection.BeginTransactionAsync();
        try
        {
            return await InsertAllAsync(connection, tx, report);
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.DuplicateKeyEntry)
        {
            // One report per job (uq_reports_job) and one per client request id (uq_reports_client_request).
            await tx.RollbackAsync();
            return null;
        }
    }

    private static async Task<int> InsertAllAsync(MySqlConnection connection, MySqlTransaction tx, NewReport report)
    {
        var reportId = await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO job_reports
                (job_id, outcome, notes, signature_path, signature_hash, report_hash, submitted_at, submitted_by,
                 submitted_latitude, submitted_longitude, client_request_id)
              VALUES
                (@JobId, @Outcome, @Notes, @SignaturePath, @SignatureHash, @ReportHash, @SubmittedAt, @SubmittedBy,
                 @SubmittedLatitude, @SubmittedLongitude, @ClientRequestId);
              SELECT LAST_INSERT_ID();",
            report, tx);

        foreach (var answer in report.Checklist)
        {
            await connection.ExecuteAsync(
                @"INSERT INTO report_checklist_results (report_id, checklist_item_id, is_checked)
                  VALUES (@ReportId, @ChecklistItemId, @IsChecked)",
                new { ReportId = reportId, answer.ChecklistItemId, answer.IsChecked }, tx);
        }

        // Photos are inserted one after another, so their ids increase in upload order. The report hash
        // sorts photo hashes by id, which is why it can be computed before the ids exist.
        foreach (var photo in report.Photos)
        {
            await connection.ExecuteAsync(
                @"INSERT INTO report_photos (report_id, file_path, file_hash, caption, taken_at)
                  VALUES (@ReportId, @FilePath, @FileHash, @Caption, @TakenAt)",
                new { ReportId = reportId, photo.FilePath, photo.FileHash, photo.Caption, photo.TakenAt }, tx);
        }

        await tx.CommitAsync();
        return reportId;
    }

    public async Task<IReadOnlyList<PhotoRecord>> ListPhotosAsync(int reportId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<PhotoRecord>(
            "SELECT id, report_id, file_path, file_hash, caption, taken_at FROM report_photos WHERE report_id = @Id ORDER BY id",
            new { Id = reportId });
        return rows.ToList();
    }

    public async Task<PhotoRecord?> GetPhotoAsync(int jobId, int photoId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.QuerySingleOrDefaultAsync<PhotoRecord>(
            @"SELECT p.id, p.report_id, p.file_path, p.file_hash, p.caption, p.taken_at
              FROM report_photos p JOIN job_reports r ON r.id = p.report_id
              WHERE p.id = @PhotoId AND r.job_id = @JobId",
            new { PhotoId = photoId, JobId = jobId });
    }

    public async Task<IReadOnlyList<ChecklistResultRecord>> ListResultsAsync(int reportId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<ChecklistResultRecord>(
            "SELECT checklist_item_id, is_checked FROM report_checklist_results WHERE report_id = @Id ORDER BY checklist_item_id",
            new { Id = reportId });
        return rows.ToList();
    }

    public async Task<IReadOnlyList<ReportChecklistDto>> ListResultDetailsAsync(int reportId)
    {
        await using var connection = await _db.OpenAsync();
        var rows = await connection.QueryAsync<ReportChecklistDto>(
            @"SELECT rc.checklist_item_id, ci.label, ci.is_required, rc.is_checked
              FROM report_checklist_results rc JOIN checklist_items ci ON ci.id = rc.checklist_item_id
              WHERE rc.report_id = @Id ORDER BY ci.sort_order",
            new { Id = reportId });
        return rows.ToList();
    }

    public async Task<string?> GetUserNameAsync(int userId)
    {
        await using var connection = await _db.OpenAsync();
        return await connection.ExecuteScalarAsync<string?>("SELECT name FROM users WHERE id = @Id", new { Id = userId });
    }
}
