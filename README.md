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

```
solartrack/
  backend/    .NET Web API (controllers, services, repositories)
  frontend/   Angular app (office web app and phone field app)
  database/   schema.sql and seed.sql
  docs/       specification, diagrams
```

The full design is in `docs/spec/` (SolarTrack Specification Document).

## Getting started

> To be completed as the project is built. The final README must let a stranger set up the
> system on a clean machine, including how to create and seed the database.

1. Requirements: .NET SDK, Node.js LTS, Angular CLI, MySQL 8, Git
2. Database: _(steps to be added)_
3. Backend: _(steps to be added)_
4. Frontend:

   ```powershell
   cd frontend
   npm install
   npm start
   ```

   Open `http://localhost:4200`. The frontend expects the API at `http://localhost:5080`;
   change `frontend/src/environments/environment.ts` if the API runs elsewhere.
5. Demo accounts: _(to be added with the seed data)_

## Changes from the specification

> If the finished build departs from the specification, each change and its reason is recorded here.

- The backend bans creating or changing a job to a past job date. This is a backend rule
  recorded under "Changes from the specification" because the specification did not state
  the restriction.
- A site that has job history cannot be reassigned to another customer. The backend returns:
  "This site has job history, so it cannot move to another customer".

## Team workflow

See [CONTRIBUTING.md](CONTRIBUTING.md).

## Speed test (specification section 9)

Measured on 28 December 2026 on a local machine: 13th Gen Intel Core i7-1355U, 8 GB RAM, Windows, MySQL 8.4, API run with `dotnet run` (Debug build).

Data: 10,000 generated jobs and 50 staff in a separate database, `solartrack_bench`.

| Request | Runs | Median | Fastest | Slowest |
|---|---:|---:|---:|---:|
| `GET /api/dashboard` | 10 (after one warm-up) | 39 ms | 27 ms | 40 ms |

Times are full HTTP request times seen by the client, not database time alone.

To repeat it:

1. Run `database/benchmark/setup.sql` in MySQL (it only reads the `solartrack` database).
2. In `appsettings.Local.json`, set `Database=solartrack_bench` and start the API.
3. Run `powershell -ExecutionPolicy Bypass -File database/benchmark/measure.ps1`.
4. Set the database name back to `solartrack`.

## Manual test: 12-month cleanup

Use a local development database only. Run `database/manual-tests/cleanup-setup.sql`, restart the API, then run `database/manual-tests/cleanup-check.sql`. The expected result is written at the top of the check script.
