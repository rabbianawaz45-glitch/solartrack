# Backend (.NET Core Web API)

Layers (each depends only on the one below, through interfaces):

1. **Controllers** - accept requests, check roles, return responses. No business rules, no SQL.
2. **Services** - login, job status flow, assignment, duty-session rules, report hashing, arrival check.
3. **Repositories** - Dapper implementations. The only place SQL exists, always parameterised.
4. **MySQL**

Project folders: `backend/SolarTrack.Api/` (the API) and `backend/SolarTrack.Tests/` (unit tests).

## First-time setup

1. Create the database first (see `database/README.md`).
2. In `backend/SolarTrack.Api/`, copy `appsettings.Example.json` to `appsettings.Local.json` and set:
   - `ConnectionStrings:Default` - your MySQL user and password
   - `Jwt:Key` - any random text of at least 32 characters

   `appsettings.Local.json` is ignored by Git. Never commit it.
3. Run: `dotnet run` (from `backend/SolarTrack.Api/`). Swagger opens at http://localhost:5080/swagger
4. Tests: `dotnet test` (from `backend/`).

## MySQL integration tests

The integration tests require MySQL 8.0.16 or newer and a connection string for a MySQL account
allowed to create and drop databases. Set `SOLARTRACK_TEST_CONNECTION_STRING` in the test process;
the tests ignore its configured database, create a uniquely named `solartrack_it_*` database, load
`database/schema.sql` and `database/seed.sql` into it, and remove only that generated database when
the test fixture finishes. The scripts' hardcoded `solartrack` database directives are rewritten for
the disposable database before execution. The API host and uploaded test files are isolated too.

From the repository root in PowerShell:

```powershell
$env:SOLARTRACK_TEST_CONNECTION_STRING = 'Server=localhost;Port=3306;User ID=root;Password=YOUR_MYSQL_PASSWORD;DateTimeKind=Utc'
dotnet test .\backend\SolarTrack.Tests\SolarTrack.Tests.csproj --logger "console;verbosity=normal"
Remove-Item Env:\SOLARTRACK_TEST_CONNECTION_STRING
```

Do not set the connection string to a test-specific database name: the fixture provisions its own
database. The account needs permission to create and drop databases as well as full access to the
database it creates.

NuGet packages used (see `SolarTrack.Api/SolarTrack.Api.csproj.example`): Dapper, MySqlConnector,
FluentValidation.DependencyInjectionExtensions, Isopoh.Cryptography.Argon2,
Microsoft.AspNetCore.Authentication.JwtBearer, Swashbuckle.AspNetCore, SixLabors.ImageSharp.

Photos and signatures are written to `backend/storage/` (outside the web root, ignored by Git).
Settings that can be changed live in the `App` section of `appsettings.json`
(arrival threshold, 30-day ping retention, 12-hour session limit, clock drift, upload limit, time zone offset).

## Demo accounts (development only)

On start-up in development, the demo users from `seed.sql` get the password `Solar@2026`
(change it with `Seed:DemoPassword`).

| Role | Email |
| --- | --- |
| Administrator | admin@solartrack.test |
| Planner | planner@solartrack.test |
| Field staff | techa@solartrack.test, techb@, techc@, techd@ (same domain) |

## Endpoints

All endpoints return JSON and need a bearer token except login. Roles are enforced on the server; the role is
read from the database on every request. The full, testable list is in Swagger.

| Area | Endpoints | Who |
| --- | --- | --- |
| Auth | `POST /api/auth/login`, `GET /api/auth/me` | anyone / signed in |
| Users | `GET/POST/PUT /api/users`, `PATCH /api/users/{id}/active`, `POST /api/users/{id}/reset-password` | administrator |
| Technicians | `GET /api/technicians` | planner, administrator |
| Customers, sites | `GET/POST/PUT/DELETE /api/customers`, `/api/sites` | planner, administrator |
| Reference | `GET /api/jobtypes`, `GET /api/jobtypes/{id}/checklist` | signed in |
| Jobs | `GET/POST /api/jobs`, `GET/PUT/DELETE /api/jobs/{id}`, `GET /api/jobs/{id}/history`, `POST /api/jobs/{id}/assign`, `POST /api/jobs/{id}/follow-up` | planner, administrator |
| Field jobs | `GET /api/jobs/mine?date=`, `POST /api/jobs/{id}/start`, `/complete` | field staff (own jobs) |
| Fail | `POST /api/jobs/{id}/fail` | field staff (own), planner, administrator |
| Reports | `POST /api/jobs/{id}/report` (multipart), `GET .../report`, `GET .../report/verify`, `GET .../photos/{photoId}`, `GET .../signature` | field staff submit; planner view/verify; files also to the owning technician |
| Duty | `POST /api/duty/start`, `/end`, `GET /api/duty/current`, `/my-data` | field staff |
| Location | `POST /api/locations`, `GET /api/locations/current` | field staff post; planner read |
| Dashboard | `GET /api/dashboard` | planner, administrator |

### Notes for the Angular developers

- **Times**: instants are UTC ISO strings (`...Z`). `jobDate` is `"2026-12-11"`, `windowStart`/`windowEnd` are `"09:00"`
  (`"09:00:00"` is accepted too). Show instants in local time (UTC+5).
- **Version**: `PUT`, `assign` and `DELETE` carry the job's `version` (`DELETE /api/jobs/5?version=3`). A stale version gives
  `409 VERSION_CONFLICT` with the current job in `details`.
- **Client request id**: `start`, `complete`, `fail` and the report upload carry a GUID `clientRequestId`, generated once on
  the phone and reused on every retry. A retry returns the earlier result.
- **Start body**: `{ clientRequestId, clientActionAt, latitude, longitude, accuracyM }`. Only the first is needed.
- **Report upload** (`multipart/form-data`): `clientRequestId`, `outcome` (`completed` default, or `failed`), `notes`,
  `submittedAt` (phone time), `latitude`, `longitude`, `checklist` (JSON text `[{"checklistItemId":1,"isChecked":true}]`),
  `photoInfo` (optional JSON text `[{"caption":"Roof","takenAt":"..."}]`, same order as the photos), `photos` (one or more
  files), `signature` (one PNG/JPEG file). Submit the report first, then call `complete`.
- **Status codes**: 400 validation (with `fieldErrors`), 401, 403, 404, 409 (`INVALID_TRANSITION`, `VERSION_CONFLICT`,
  `DUTY_REQUIRED`, `NO_JOB_TODAY`, `NOT_JOB_DATE`, `REPORT_REQUIRED`, ...), 413, 415, 429.
- **Live map**: `GET /api/locations/current` every 15 seconds. `isStale` is true after 2 minutes; `ageSeconds` is the age.

## Error shape

Every error looks like this, so Angular can show it on the right field:

```json
{ "status": 400, "code": "VALIDATION_FAILED", "message": "Some fields are invalid.",
  "fieldErrors": [ { "field": "email", "message": "Enter a valid email address." } ],
  "correlationId": "...", "details": null }
```

`details` carries extra data when useful (the open jobs that block deactivating a user; the current job on a version conflict).

## Where the rules live

| Rule | Place |
| --- | --- |
| Status flow (who may do which transition, 409 / 403) | `Services/JobStatusFlow.cs` (unit tested) |
| Clock rules for phone times | `Services/ClockRules.cs` (unit tested) |
| Arrival distance and threshold | `Services/GeoMath.cs` (unit tested) |
| Report hash | `Services/ReportHasher.cs` (unit tested) |
| Dashboard definitions | `Services/JobRules.cs` (C#) and `Repositories/JobFilters.cs` (SQL, shared by dashboard cards and filtered lists) |
| Job version check and history in one transaction | `Repositories/JobRepository.cs` (`ApplyChangeAsync`) |
| No pings off duty, `NO_JOB_TODAY`, 12-hour limit | `Services/DutyService.cs`, `LocationService.cs`, `MaintenanceService.cs` |
| 30-day ping cleanup, 12-month session cleanup, former users | `Services/MaintenanceService.cs` |

## Changes from the specification (copy into the main README)

- `GET /api/jobs/{id}` is also available to the owning technician (screen F3), and `GET /api/jobs/mine` also lists a job the
  technician started on an earlier day and never finished, so it can still be completed or failed from the phone.
- `DELETE /api/jobs/{id}` carries the version in the query string (`?version=3`), because a DELETE has no body.
- Removing a job also writes a history row (statuses equal, note "Job removed before it was started").
- The error shape has one extra optional member, `details`.
- `duty_sessions.open_user_id` (a helper column in `schema.sql`) is not an entity field in the specification.
