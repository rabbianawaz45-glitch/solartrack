using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Dapper;
using Microsoft.Extensions.Configuration;
using MySqlConnector;
using SolarTrack.Api.Infrastructure;
using SolarTrack.Api.Models;
using SolarTrack.Api.Repositories;
using Xunit;

namespace SolarTrack.Tests;

public sealed class MySqlIntegrationTests : IClassFixture<MySqlApiFixture>
{
    private readonly MySqlApiFixture _fixture;

    public MySqlIntegrationTests(MySqlApiFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Database_constraints_history_and_job_transaction_are_enforced()
    {
        await using var connection = await _fixture.OpenDatabaseAsync();

        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "INSERT INTO sites (customer_id, address, latitude, longitude) VALUES (-1, 'bad FK', 0, 0)"));
        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "INSERT INTO sites (customer_id, address, latitude, longitude) VALUES (1, 'bad latitude', 91, 0)"));
        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "INSERT INTO sites (customer_id, address, latitude, longitude) VALUES (1, 'bad longitude', 0, 181)"));

        var invalidWindowJob = await InsertJobAsync(connection, "invalid-window");
        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "UPDATE jobs SET window_start = '12:00:00', window_end = '11:59:59' WHERE id = @Id",
            new { Id = invalidWindowJob }));

        var sessionStart = DateTime.UtcNow;
        await connection.ExecuteAsync(
            "INSERT INTO duty_sessions (user_id, started_at) VALUES (3, @StartedAt)",
            new { StartedAt = sessionStart });
        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "INSERT INTO duty_sessions (user_id, started_at) VALUES (3, @StartedAt)",
            new { StartedAt = sessionStart.AddSeconds(1) }));

        var reportJob = await InsertJobAsync(connection, "one-report");
        await InsertReportAsync(connection, reportJob, Guid.NewGuid().ToString("D"));
        await Assert.ThrowsAsync<MySqlException>(() =>
            InsertReportAsync(connection, reportJob, Guid.NewGuid().ToString("D")));

        var reportRequestId = Guid.NewGuid().ToString("D");
        var otherReportJob = await InsertJobAsync(connection, "unique-report-request");
        await InsertReportAsync(connection, otherReportJob, reportRequestId);
        var secondReportJob = await InsertJobAsync(connection, "duplicate-report-request");
        await Assert.ThrowsAsync<MySqlException>(() =>
            InsertReportAsync(connection, secondReportJob, reportRequestId));

        var requestId = Guid.NewGuid().ToString("D");
        var historyJob = await InsertJobAsync(connection, "unique-request");
        await InsertHistoryAsync(connection, historyJob, requestId);
        await Assert.ThrowsAsync<MySqlException>(() =>
            InsertHistoryAsync(connection, historyJob, requestId));

        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "UPDATE job_status_history SET change_note = 'mutated' WHERE client_request_id = @RequestId",
            new { RequestId = requestId }));
        await Assert.ThrowsAsync<MySqlException>(() => connection.ExecuteAsync(
            "DELETE FROM job_status_history WHERE client_request_id = @RequestId",
            new { RequestId = requestId }));
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE client_request_id = @RequestId",
            new { RequestId = requestId }));

        var rollbackJob = await InsertJobAsync(connection, "atomic-rollback", assigned: true);
        var duplicateId = Guid.NewGuid().ToString("D");
        await InsertHistoryAsync(connection, rollbackJob, duplicateId, "assigned", assignedTo: 3);
        var historyCountBefore = await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE job_id = @Id", new { Id = rollbackJob });

        var repository = new JobRepository(new DbConnectionFactory(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _fixture.DatabaseConnectionString
            })
            .Build()));

        var result = await repository.ApplyChangeAsync(new JobChange
        {
            Id = rollbackJob,
            ExpectedVersion = 1,
            Title = "atomic-rollback",
            Description = "",
            JobTypeId = 1,
            JobDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)),
            WindowStart = new TimeOnly(9, 0),
            WindowEnd = new TimeOnly(10, 0),
            Priority = "normal",
            AssignedTo = 3,
            Status = "started",
            History =
            [
                new HistoryRow
                {
                    OldStatus = "assigned",
                    NewStatus = "started",
                    ChangedBy = 3,
                    AssignedTo = 3,
                    ClientActionAt = DateTime.UtcNow,
                    ReceivedAt = DateTime.UtcNow,
                    ClientRequestId = duplicateId
                }
            ]
        });

        Assert.Equal(ChangeResult.DuplicateRequest, result);
        Assert.Equal("assigned", await connection.ExecuteScalarAsync<string>(
            "SELECT status FROM jobs WHERE id = @Id", new { Id = rollbackJob }));
        Assert.Equal(1, await connection.ExecuteScalarAsync<int>(
            "SELECT version FROM jobs WHERE id = @Id", new { Id = rollbackJob }));
        Assert.Equal(historyCountBefore, await connection.ExecuteScalarAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE job_id = @Id", new { Id = rollbackJob }));
    }

    [Fact]
    public async Task Api_workflows_persist_customer_job_report_duty_location_and_dashboard_data()
    {
        using var planner = _fixture.CreateClient();
        using var technician = _fixture.CreateClient();
        var plannerToken = await LoginAsync(planner, "planner@solartrack.test");
        var technicianToken = await LoginAsync(technician, "techa@solartrack.test");
        planner.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", plannerToken);
        technician.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", technicianToken);

        var suffix = Guid.NewGuid().ToString("N");
        var customerResponse = await planner.PostAsJsonAsync("/api/customers", new
        {
            name = $"Integration customer {suffix}",
            phone = "0300 1234567",
            email = $"{suffix}@integration.test"
        });
        var customer = await ReadSuccessfulAsync<CustomerDto>(customerResponse, HttpStatusCode.Created);

        var siteResponse = await planner.PostAsJsonAsync("/api/sites", new
        {
            customerId = customer.Id,
            address = $"Integration site {suffix}",
            latitude = 31.5128,
            longitude = 74.348
        });
        var site = await ReadSuccessfulAsync<SiteDto>(siteResponse, HttpStatusCode.Created);
        Assert.Equal(customer.Id, site.CustomerId);

        await AssertStatusAsync(await planner.PutAsJsonAsync($"/api/customers/{customer.Id}", new
        {
            name = $"Updated customer {suffix}",
            phone = "0300 7654321",
            email = $"{suffix}@updated.test"
        }), HttpStatusCode.OK);
        await AssertStatusAsync(await planner.PutAsJsonAsync($"/api/sites/{site.Id}", new
        {
            customerId = customer.Id,
            address = $"Updated site {suffix}",
            latitude = 31.5129,
            longitude = 74.3481
        }), HttpStatusCode.OK);

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5));
        var createJobResponse = await planner.PostAsJsonAsync("/api/jobs", new
        {
            title = $"Complete {suffix}",
            description = "Integration workflow",
            siteId = site.Id,
            jobTypeId = 1,
            jobDate = today,
            windowStart = "09:00",
            windowEnd = "10:00",
            priority = "high"
        });
        var created = await ReadSuccessfulAsync<JobSaveResponse>(createJobResponse, HttpStatusCode.Created);
        Assert.Equal("created", created.Job.Status);
        Assert.Null(created.Job.AssignedTo);

        await AssertStatusAsync(await planner.GetAsync($"/api/customers/{customer.Id}"), HttpStatusCode.OK);
        await AssertStatusAsync(await planner.GetAsync($"/api/sites/{site.Id}"), HttpStatusCode.OK);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM customers WHERE id = @Id AND name = @Name",
            new { Id = customer.Id, Name = $"Updated customer {suffix}" }, 1);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM sites WHERE id = @Id AND address = @Address AND latitude = 31.512900",
            new { Id = site.Id, Address = $"Updated site {suffix}" }, 1);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE job_id = @Id AND new_status = 'created'",
            new { Id = created.Job.Id }, 1);

        var assignedResponse = await planner.PostAsJsonAsync($"/api/jobs/{created.Job.Id}/assign", new
        {
            version = created.Job.Version,
            technicianId = 3
        });
        var assigned = await ReadSuccessfulAsync<JobSaveResponse>(assignedResponse, HttpStatusCode.OK);
        Assert.Equal("assigned", assigned.Job.Status);
        Assert.Equal(3, assigned.Job.AssignedTo);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM jobs WHERE id = @Id AND status = 'assigned' AND assigned_to = 3 AND version = @Version",
            new { Id = created.Job.Id, Version = assigned.Job.Version }, 1);

        var dutyStartedResponse = await technician.PostAsync("/api/duty/start", content: null);
        var dutyStarted = await ReadSuccessfulAsync<DutyStateDto>(dutyStartedResponse, HttpStatusCode.OK);
        Assert.True(dutyStarted.IsOnDuty);
        Assert.NotNull(dutyStarted.SessionId);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM duty_sessions WHERE id = @Id AND user_id = 3 AND ended_at IS NULL",
            new { Id = dutyStarted.SessionId }, 1);

        var pingResponse = await technician.PostAsJsonAsync("/api/locations", new
        {
            latitude = 31.5128,
            longitude = 74.348,
            accuracyM = 10,
            recordedAt = DateTime.UtcNow
        });
        await AssertStatusAsync(pingResponse, HttpStatusCode.NoContent);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM location_pings WHERE user_id = 3 AND duty_session_id = @SessionId",
            new { SessionId = dutyStarted.SessionId }, 1);
        var locationsResponse = await planner.GetAsync("/api/locations/current");
        var locations = await ReadSuccessfulAsync<List<CurrentLocationDto>>(locationsResponse, HttpStatusCode.OK);
        Assert.Contains(locations, location =>
            location.UserId == 3 && location.Latitude == 31.5128 && location.Longitude == 74.348);

        var startResponse = await technician.PostAsJsonAsync($"/api/jobs/{created.Job.Id}/start", new
        {
            clientRequestId = Guid.NewGuid(),
            latitude = 31.5129,
            longitude = 74.3481,
            accuracyM = 10
        });
        var started = await ReadSuccessfulAsync<JobDto>(startResponse, HttpStatusCode.OK);
        Assert.Equal("started", started.Status);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE job_id = @Id AND new_status = 'started'",
            new { Id = created.Job.Id }, 1);

        var checklistResponse = await planner.GetAsync("/api/jobtypes/1/checklist");
        var checklist = await ReadSuccessfulAsync<List<ChecklistItemDto>>(checklistResponse, HttpStatusCode.OK);
        using var reportContent = new MultipartFormDataContent();
        reportContent.Add(new StringContent(Guid.NewGuid().ToString("D")), "clientRequestId");
        reportContent.Add(new StringContent("completed"), "outcome");
        reportContent.Add(new StringContent("Integration report notes"), "notes");
        reportContent.Add(new StringContent(DateTime.UtcNow.ToString("O")), "submittedAt");
        reportContent.Add(new StringContent("31.5129"), "latitude");
        reportContent.Add(new StringContent("74.3481"), "longitude");
        reportContent.Add(new StringContent(JsonSerializer.Serialize(checklist.Select(item => new
        {
            checklistItemId = item.Id,
            isChecked = item.IsRequired
        }))), "checklist");
        AddPng(reportContent, "photos", "panel.png");
        AddPng(reportContent, "signature", "signature.png");
        var reportResponse = await technician.PostAsync($"/api/jobs/{created.Job.Id}/report", reportContent);
        var report = await ReadSuccessfulAsync<ReportDto>(reportResponse, HttpStatusCode.OK);
        Assert.Equal("completed", report.Outcome);
        Assert.True(report.HasSignature);
        Assert.Single(report.Photos);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM job_reports WHERE job_id = @Id AND outcome = 'completed' AND signature_path IS NOT NULL",
            new { Id = created.Job.Id }, 1);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM report_checklist_results WHERE report_id = @Id",
            new { Id = report.Id }, checklist.Count);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM report_photos WHERE report_id = @Id",
            new { Id = report.Id }, 1);

        var verifyResponse = await planner.GetAsync($"/api/jobs/{created.Job.Id}/report/verify");
        var verification = await ReadSuccessfulAsync<ReportVerificationDto>(verifyResponse, HttpStatusCode.OK);
        Assert.True(verification.IsValid);

        var completeResponse = await technician.PostAsJsonAsync($"/api/jobs/{created.Job.Id}/complete", new
        {
            clientRequestId = Guid.NewGuid()
        });
        var completed = await ReadSuccessfulAsync<JobDto>(completeResponse, HttpStatusCode.OK);
        Assert.Equal("completed", completed.Status);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM jobs WHERE id = @Id AND status = 'completed' AND completed_at IS NOT NULL",
            new { Id = created.Job.Id }, 1);

        var failureCreateResponse = await planner.PostAsJsonAsync("/api/jobs", new
        {
            title = $"Fail {suffix}",
            description = "Failure workflow",
            siteId = site.Id,
            jobTypeId = 1,
            jobDate = today,
            windowStart = "10:00",
            windowEnd = "11:00",
            priority = "normal",
            assignedTo = 3
        });
        var failureCreated = await ReadSuccessfulAsync<JobSaveResponse>(
            failureCreateResponse, HttpStatusCode.Created);
        Assert.Equal("assigned", failureCreated.Job.Status);

        var currentDutyResponse = await technician.GetAsync("/api/duty/current");
        var currentDuty = await ReadSuccessfulAsync<DutyStateDto>(currentDutyResponse, HttpStatusCode.OK);
        Assert.True(currentDuty.IsOnDuty);
        var failureStartResponse = await technician.PostAsJsonAsync(
            $"/api/jobs/{failureCreated.Job.Id}/start", new { clientRequestId = Guid.NewGuid() });
        var failureStarted = await ReadSuccessfulAsync<JobDto>(failureStartResponse, HttpStatusCode.OK);
        Assert.Equal("started", failureStarted.Status);

        using var failureReportContent = new MultipartFormDataContent();
        failureReportContent.Add(new StringContent(Guid.NewGuid().ToString("D")), "clientRequestId");
        failureReportContent.Add(new StringContent("failed"), "outcome");
        failureReportContent.Add(new StringContent("Equipment fault found"), "notes");
        var failureReportResponse = await technician.PostAsync(
            $"/api/jobs/{failureCreated.Job.Id}/report", failureReportContent);
        var failureReport = await ReadSuccessfulAsync<ReportDto>(failureReportResponse, HttpStatusCode.OK);
        Assert.Equal("failed", failureReport.Outcome);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM job_reports WHERE job_id = @Id AND outcome = 'failed'",
            new { Id = failureCreated.Job.Id }, 1);

        var failureResponse = await technician.PostAsJsonAsync(
            $"/api/jobs/{failureCreated.Job.Id}/fail", new
            {
                clientRequestId = Guid.NewGuid(),
                reason = "Equipment fault"
            });
        var failed = await ReadSuccessfulAsync<JobDto>(failureResponse, HttpStatusCode.OK);
        Assert.Equal("failed", failed.Status);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM job_status_history WHERE job_id = @Id AND new_status = 'failed' AND reason = 'Equipment fault'",
            new { Id = failureCreated.Job.Id }, 1);

        var unassignedResponse = await planner.PostAsJsonAsync("/api/jobs", new
        {
            title = $"Unassigned {suffix}",
            description = "Dashboard row",
            siteId = site.Id,
            jobTypeId = 1,
            jobDate = today,
            windowStart = "11:00",
            windowEnd = "12:00",
            priority = "low"
        });
        var unassigned = await ReadSuccessfulAsync<JobSaveResponse>(unassignedResponse, HttpStatusCode.Created);
        Assert.Equal("created", unassigned.Job.Status);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM jobs WHERE id = @Id AND status = 'created' AND assigned_to IS NULL",
            new { Id = unassigned.Job.Id }, 1);

        var dashboardResponse = await planner.GetAsync("/api/dashboard");
        var dashboard = await ReadSuccessfulAsync<DashboardDto>(dashboardResponse, HttpStatusCode.OK);
        Assert.True(dashboard.CompletedToday >= 1);
        await using (var connection = await _fixture.OpenDatabaseAsync())
        {
            var unassignedRows = await connection.ExecuteScalarAsync<int>(
                "SELECT COUNT(*) FROM jobs WHERE is_deleted = 0 AND status = 'created'");
            Assert.Equal(unassignedRows, dashboard.Unassigned);
        }
        Assert.Equal(today, dashboard.Today);

        var dutyEndedResponse = await technician.PostAsJsonAsync("/api/duty/end", new { });
        var dutyEnded = await ReadSuccessfulAsync<DutyStateDto>(dutyEndedResponse, HttpStatusCode.OK);
        Assert.False(dutyEnded.IsOnDuty);
        await AssertDatabaseValueAsync<int>(
            "SELECT COUNT(*) FROM duty_sessions WHERE id = @Id AND ended_at IS NOT NULL AND end_reason = 'manual'",
            new { Id = dutyStarted.SessionId }, 1);
    }

    private async Task AssertDatabaseValueAsync<T>(string sql, object parameters, T expected)
    {
        await using var connection = await _fixture.OpenDatabaseAsync();
        Assert.Equal(expected, await connection.ExecuteScalarAsync<T>(sql, parameters));
    }

    private static async Task<int> InsertJobAsync(MySqlConnection connection, string title, bool assigned = false)
    {
        return await connection.ExecuteScalarAsync<int>(
            @"INSERT INTO jobs
                (title, description, site_id, job_type_id, job_date, window_start, window_end,
                 priority, assigned_to, status, version, created_by)
              VALUES
                (@Title, '', 1, 1, @JobDate, '09:00:00', '10:00:00',
                 'normal', @AssignedTo, @Status, 1, 1);
              SELECT LAST_INSERT_ID();",
            new
            {
                Title = title,
                JobDate = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(5)),
                AssignedTo = assigned ? 3 : (int?)null,
                Status = assigned ? "assigned" : "created"
            });
    }

    private static Task<int> InsertHistoryAsync(
        MySqlConnection connection, int jobId, string requestId, string newStatus = "created", int? assignedTo = null)
        => connection.ExecuteAsync(
            @"INSERT INTO job_status_history
                (job_id, new_status, changed_by, assigned_to, client_action_at, received_at, client_request_id)
              VALUES (@JobId, @NewStatus, 1, @AssignedTo, UTC_TIMESTAMP(3), UTC_TIMESTAMP(3), @RequestId)",
            new { JobId = jobId, NewStatus = newStatus, AssignedTo = assignedTo, RequestId = requestId });

    private static Task<int> InsertReportAsync(MySqlConnection connection, int jobId, string requestId)
        => connection.ExecuteAsync(
            @"INSERT INTO job_reports
                (job_id, outcome, notes, report_hash, submitted_at, submitted_by, client_request_id)
              VALUES (@JobId, 'completed', '', @Hash, UTC_TIMESTAMP(3), 1, @RequestId)",
            new { JobId = jobId, Hash = new string('a', 64), RequestId = requestId });

    private static async Task<string> LoginAsync(HttpClient client, string email)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email,
            password = MySqlApiFixture.DemoPassword
        });
        var login = await ReadSuccessfulAsync<LoginResponse>(response, HttpStatusCode.OK);
        Assert.Equal(email, login.User.Email);
        return login.Token;
    }

    private static async Task<T> ReadSuccessfulAsync<T>(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected,
            $"Expected HTTP {(int)expected}, got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            PropertyNameCaseInsensitive = true
        })!;
    }

    private static async Task AssertStatusAsync(HttpResponseMessage response, HttpStatusCode expected)
    {
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == expected,
            $"Expected HTTP {(int)expected}, got {(int)response.StatusCode}: {body}");
    }

    private static void AddPng(MultipartFormDataContent content, string fieldName, string fileName)
    {
        var image = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+jWZkAAAAASUVORK5CYII=");
        var file = new ByteArrayContent(image);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/png");
        content.Add(file, fieldName, fileName);
    }
}

public sealed class MySqlApiFixture : IAsyncLifetime
{
    public const string DemoPassword = "Solar@2026";
    private const string ConnectionStringEnvironmentVariable = "SOLARTRACK_TEST_CONNECTION_STRING";
    private readonly ConcurrentQueue<string> _apiOutput = new();
    private Process? _apiProcess;
    private HttpClient? _apiClient;
    private string? _storageDirectory;
    private string? _hostWorkingDirectory;
    private MySqlConnectionStringBuilder? _serverConnection;

    public string DatabaseName { get; private set; } = "";
    public string DatabaseConnectionString { get; private set; } = "";

    public async Task InitializeAsync()
    {
        var suppliedConnectionString = Environment.GetEnvironmentVariable(ConnectionStringEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(suppliedConnectionString))
        {
            throw new InvalidOperationException(
                $"{ConnectionStringEnvironmentVariable} must contain a MySQL server connection string " +
                "with permission to CREATE and DROP databases. Tests never use the configured database; " +
                "they create and remove a uniquely named solartrack_it_* database.");
        }

        _serverConnection = new MySqlConnectionStringBuilder(suppliedConnectionString)
        {
            Database = ""
        };
        DatabaseName = $"solartrack_it_{Guid.NewGuid():N}";
        if (!Regex.IsMatch(DatabaseName, @"^solartrack_it_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Refusing to use a database name outside the integration-test prefix.");

        var databaseBuilder = new MySqlConnectionStringBuilder(_serverConnection.ConnectionString)
        {
            Database = DatabaseName
        };
        DatabaseConnectionString = databaseBuilder.ConnectionString;

        await using (var connection = new MySqlConnection(_serverConnection.ConnectionString))
        {
            await connection.OpenAsync();
            await connection.ExecuteAsync(
                $"CREATE DATABASE `{DatabaseName}` CHARACTER SET utf8mb4 COLLATE utf8mb4_0900_ai_ci");
        }

        try
        {
            var repositoryRoot = FindRepositoryRoot();
            await using (var connection = new MySqlConnection(DatabaseConnectionString))
            {
                await connection.OpenAsync();
                await ExecuteScriptAsync(connection, Path.Combine(repositoryRoot, "database", "schema.sql"), rewriteCreate: true);
                await ExecuteScriptAsync(connection, Path.Combine(repositoryRoot, "database", "seed.sql"), rewriteCreate: false);
            }

            await StartApiAsync();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public HttpClient CreateClient() => new(new HttpClientHandler())
    {
        BaseAddress = _apiClient?.BaseAddress
            ?? throw new InvalidOperationException("The integration-test API has not started.")
    };

    public async Task<MySqlConnection> OpenDatabaseAsync()
    {
        var connection = new MySqlConnection(DatabaseConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    public async Task DisposeAsync()
    {
        _apiClient?.Dispose();
        _apiClient = null;

        if (_apiProcess is { HasExited: false })
        {
            _apiProcess.Kill(entireProcessTree: true);
            await _apiProcess.WaitForExitAsync();
        }
        _apiProcess?.Dispose();
        _apiProcess = null;

        if (_serverConnection != null && Regex.IsMatch(DatabaseName, @"^solartrack_it_[a-f0-9]{32}$"))
        {
            await using var connection = new MySqlConnection(_serverConnection.ConnectionString);
            await connection.OpenAsync();
            await connection.ExecuteAsync($"DROP DATABASE IF EXISTS `{DatabaseName}`");
        }

        if (_storageDirectory != null && Directory.Exists(_storageDirectory))
            Directory.Delete(_storageDirectory, recursive: true);
        if (_hostWorkingDirectory != null && Directory.Exists(_hostWorkingDirectory))
            Directory.Delete(_hostWorkingDirectory, recursive: true);
    }

    private async Task StartApiAsync()
    {
        var baseAddress = new Uri($"http://127.0.0.1:{GetFreePort()}/");
        var assemblyPath = Path.Combine(AppContext.BaseDirectory, "SolarTrack.Api.dll");
        if (!File.Exists(assemblyPath))
            throw new FileNotFoundException("The referenced SolarTrack API assembly was not copied to the test output.", assemblyPath);

        _storageDirectory = Path.Combine(Path.GetTempPath(), $"solartrack_it_files_{Guid.NewGuid():N}");
        _hostWorkingDirectory = Path.Combine(Path.GetTempPath(), $"solartrack_it_host_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_hostWorkingDirectory);
        var startInfo = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = _hostWorkingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        startInfo.ArgumentList.Add(assemblyPath);
        startInfo.Environment["ASPNETCORE_URLS"] = baseAddress.ToString().TrimEnd('/');
        startInfo.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        startInfo.Environment["DOTNET_ENVIRONMENT"] = "Development";
        startInfo.Environment["ConnectionStrings__Default"] = DatabaseConnectionString;
        startInfo.Environment["Jwt__Key"] = "Integration-Test-Key-Only-Do-Not-Use-In-Production";
        startInfo.Environment["Jwt__Issuer"] = "SolarTrack";
        startInfo.Environment["Jwt__Audience"] = "SolarTrack";
        startInfo.Environment["Seed__DemoPassword"] = DemoPassword;
        startInfo.Environment["App__StoragePath"] = _storageDirectory;
        startInfo.Environment["App__MaintenanceEnabled"] = "false";

        _apiProcess = Process.Start(startInfo)
            ?? throw new InvalidOperationException("Could not start the SolarTrack API integration-test host.");
        _apiProcess.OutputDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data != null) _apiOutput.Enqueue(eventArgs.Data);
        };
        _apiProcess.ErrorDataReceived += (_, eventArgs) =>
        {
            if (eventArgs.Data != null) _apiOutput.Enqueue(eventArgs.Data);
        };
        _apiProcess.BeginOutputReadLine();
        _apiProcess.BeginErrorReadLine();

        _apiClient = new HttpClient { BaseAddress = baseAddress, Timeout = TimeSpan.FromSeconds(30) };
        var deadline = DateTime.UtcNow.AddSeconds(60);
        Exception? lastError = null;
        while (DateTime.UtcNow < deadline)
        {
            if (_apiProcess.HasExited)
                break;
            try
            {
                using var response = await _apiClient.GetAsync("/api/health");
                if (response.IsSuccessStatusCode)
                    return;
                lastError = new InvalidOperationException(
                    $"The API health endpoint returned HTTP {(int)response.StatusCode}.");
            }
            catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
            {
                lastError = ex;
            }
            await Task.Delay(250);
        }

        var output = string.Join(Environment.NewLine, _apiOutput);
        throw new InvalidOperationException(
            $"The integration-test API did not become healthy. Last error: {lastError?.Message}{Environment.NewLine}{output}");
    }

    private static async Task ExecuteScriptAsync(MySqlConnection connection, string path, bool rewriteCreate)
    {
        if (!File.Exists(path))
            throw new FileNotFoundException($"Required database setup script was not found: {path}", path);

        var script = await File.ReadAllTextAsync(path);
        if (rewriteCreate)
        {
            var createPattern = new Regex(
                @"CREATE\s+DATABASE\s+IF\s+NOT\s+EXISTS\s+solartrack\b[\s\S]*?;",
                RegexOptions.IgnoreCase,
                TimeSpan.FromSeconds(1));
            if (createPattern.Matches(script).Count != 1)
                throw new InvalidOperationException("schema.sql no longer has the expected database creation directive.");
            script = createPattern.Replace(script, "");
        }

        var usePattern = new Regex(@"(?im)^\s*USE\s+solartrack\s*;", RegexOptions.IgnoreCase);
        if (usePattern.Matches(script).Count != 1)
            throw new InvalidOperationException($"{Path.GetFileName(path)} must contain exactly one 'USE solartrack;' directive.");
        script = usePattern.Replace(script, $"USE `{GetDatabaseName(connection)}`;");
        script = Regex.Replace(script, @"(?m)^[ \t]*--.*(?:\r?\n|$)", "");

        var delimiter = ";";
        var statement = new StringBuilder();
        using var reader = new StringReader(script);
        string? line;
        while ((line = await reader.ReadLineAsync()) != null)
        {
            var delimiterMatch = Regex.Match(line, @"^\s*DELIMITER\s+(\S+)\s*$", RegexOptions.IgnoreCase);
            if (delimiterMatch.Success)
            {
                delimiter = delimiterMatch.Groups[1].Value;
                continue;
            }

            statement.AppendLine(line);
            while (true)
            {
                var text = statement.ToString();
                var end = text.IndexOf(delimiter, StringComparison.Ordinal);
                if (end < 0) break;
                var sql = text[..end].Trim();
                statement.Clear();
                statement.Append(text[(end + delimiter.Length)..]);
                if (sql.Length > 0)
                    await connection.ExecuteAsync(sql);
            }
        }

        if (statement.ToString().Trim().Length > 0)
            throw new InvalidOperationException($"The SQL script has an unterminated statement: {Path.GetFileName(path)}");
    }

    private static string GetDatabaseName(MySqlConnection connection)
    {
        var database = connection.Database;
        if (!Regex.IsMatch(database, @"^solartrack_it_[a-f0-9]{32}$"))
            throw new InvalidOperationException("Refusing to run setup scripts outside the disposable integration database.");
        return database;
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "database", "schema.sql")))
                return directory.FullName;
            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException(
            "Could not locate database/schema.sql from the test output. Run tests from a repository checkout.");
    }

    private static int GetFreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }
}
