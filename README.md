# SolarTrack

**Field Force Scheduling and Tracking for Solar Installation and Maintenance Crews**
DI-322 Web Technologies, Semester Project 3.

SolarTrack helps a solar installation company plan which technician goes to which site each day.
Technicians work from their phones (jobs, checklist, photos, customer signature, location while on duty).
The office sees the day plan, a live map and a dashboard.

## Group

| Roll number | Name |
| --- | --- |
| BITF24M506 | Rabbia Nawaz |
| BITF24M521 | Laiba Hanif |
| BITF24M525 | Muhammad Raffay Khan |

## Technology

- **Frontend:** Angular, Angular Material, Leaflet (OpenStreetMap), signature_pad, Angular service worker (PWA)
- **Backend:** .NET Core Web API (C#), Dapper, FluentValidation, JWT, Swagger
- **Database:** MySQL 8

## Repository layout

```text
solartrack/
  backend/    .NET Web API (controllers, services, repositories)
  frontend/   Angular app (office web app and phone field app)
  database/   schema.sql and seed.sql
  docs/       specification, diagrams
```

The full design is in `docs/spec/` (SolarTrack Specification Document).

## Getting started

Commands are for Windows PowerShell, run from the repository root unless stated. If PowerShell blocks `npm`, type `npm.cmd`.

### 1. Requirements

- .NET 8 SDK (a newer SDK also works if the .NET 8 runtimes are installed)
- Node.js 20.19 or later, or 22.12 or later
- MySQL 8
- Git, and Chrome for the frontend tests

### 2. Database

The path below is for MySQL 8.4; change the version folder if yours differs.

```powershell
& "C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -p -e "source database/schema.sql"
& "C:\Program Files\MySQL\MySQL Server 8.4\bin\mysql.exe" -u root -p -e "source database/seed.sql"
```

### 3. Backend

```powershell
Copy-Item backend/SolarTrack.Api/appsettings.Example.json backend/SolarTrack.Api/appsettings.Local.json
```

In `appsettings.Local.json`, set your MySQL password and a random JWT key of at least 32 characters. Git ignores this file.

```powershell
dotnet run --project backend/SolarTrack.Api
```

Swagger is at `http://localhost:5080/swagger`.

### 4. Frontend

In a second terminal:

```powershell
cd frontend
npm ci
npm start
```

Open `http://localhost:4200`. The frontend expects the API at `http://localhost:5080`; change `frontend/src/environments/environment.ts` if the API runs elsewhere.

### 5. Demo accounts

The password is the `Seed:DemoPassword` value in your settings file (`Solar@2026` in the example). It is set when the API starts in development.

| Role | Email |
| --- | --- |
| Administrator | `admin@solartrack.test` |
| Planner | `planner@solartrack.test` |
| Technician | `techa@solartrack.test`, `techb@solartrack.test`, `techc@solartrack.test`, `techd@solartrack.test` |

### 6. Automated tests

```powershell
dotnet test backend/SolarTrack.Tests
cd frontend
npm test -- --watch=false
```

Manual test steps are in [docs/manual-tests.md](docs/manual-tests.md).

## Changes from the specification

> If the finished build departs from the specification, each change and its reason is recorded here.

- The backend bans creating or changing a job to a past job date. This is a backend rule
  recorded under "Changes from the specification" because the specification did not state
  the restriction.
- A site that has job history cannot be reassigned to another customer. The backend returns:
  "This site has job history, so it cannot move to another customer".
- `GET /api/jobs/{id}` is also available to the owning technician (screen F3), and
  `GET /api/jobs/mine` includes a started job dated earlier when it has not finished,
  so the technician can still complete or fail it from the phone.
- `DELETE /api/jobs/{id}` carries the version in the query string (`?version=3`),
  because a DELETE request has no body.
- Removing a job writes a status-history row with unchanged statuses and the change note
  "Job removed before it was started".
- The API error shape has one optional `details` member in addition to the specification's
  core status, code, message, field errors and correlation id fields.
- `duty_sessions.open_user_id` is a database helper column used to enforce at most one open
  duty session per technician. It is not a field in the specification entity.

## Team workflow

See [CONTRIBUTING.md](CONTRIBUTING.md).

## Speed test (specification section 9)

Measured on 28 December 2026 on a local machine: 13th Gen Intel Core i7-1355U, 8 GB RAM, Windows, MySQL 8.4, API run with `dotnet run` (Debug build).

Data: 10,000 generated jobs and 50 staff in a separate database, `solartrack_bench`.

| Request              | Runs                   | Median | Fastest | Slowest |
| -------------------- | ---------------------: | -----: | ------: | ------: |
| `GET /api/dashboard` | 10 (after one warm-up) | 39 ms  | 27 ms   | 40 ms   |

Times are full HTTP request times seen by the client, not database time alone.

To repeat it:

1. Run `database/benchmark/setup.sql` in MySQL (it only reads the `solartrack` database).
2. In `appsettings.Local.json`, set `Database=solartrack_bench` and start the API.
3. Run `powershell -ExecutionPolicy Bypass -File database/benchmark/measure.ps1`.
4. Set the database name back to `solartrack`.

## Manual test: 12-month cleanup

Use a local development database only. Run `database/manual-tests/cleanup-setup.sql`, restart the API, then run `database/manual-tests/cleanup-check.sql`. The expected result is written at the top of the check script.
