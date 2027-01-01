# SolarTrack — Team Contribution Statement

**Course:** DI-322 Web Technologies · **Project:** Semester Project 3

## M Raffay Khan (BITF24M525)

- Built the Angular application foundation, including the app shell, login, JWT handling, API authorization, role-based route guards, and environment setup.
- Implemented customer/site management with a map coordinate picker, job list/detail/edit screens, administrator staff management, and day/week planning views.
- Built the technician-facing job, duty, location, and report screens. Connected field reporting to offline caching and synchronization, and handled rejected actions and recovery in the frontend.
- Added frontend tests and backend MySQL integration coverage; fixed production API URL configuration and replaced the vulnerable backend image processor. Updated setup and manual-test documentation.
- Used GitHub Copilot as an AI coding assistant; selected GitHub commits record Copilot as co-author.

## Rabbia Nawaz (BITF24M506)

- Established the repository structure, secret/upload ignore rules, and initial README. Designed the MySQL schema with 12 tables, constraints, indexes, append-only job-history triggers, and seed data.
- Built the .NET Web API with 46 endpoints using controller, service, and repository layers with Dapper and a consistent error format. Implemented Argon2id password hashing, JWT authentication, server-side role checks, login-attempt limiting, and version-checked job status transitions.
- Implemented backend duty/location rules, including the 200 m arrival check and accepting location only while on duty; scheduled 12-hour duty expiry, 30-day ping cleanup, 12-month session retention, and former-user anonymisation; report processing with photo metadata removal and edit-detection hashes; and server-calculated dashboard data.
- Added 40 backend unit tests; established the initial local MySQL/.NET test environment and manually checked database setup, API connectivity, and planner login. Documented the database and backend, added the specification PDF, and described endpoints in Swagger.
- Used Claude as an AI coding assistant.

## Laiba Hanif (BITF24M521)

- Built office-facing dashboard and live-map screens, including stale/low-accuracy location markers and job-status colours on day/week views. Added report verification, follow-up jobs, arrival and schedule-overlap warnings, loading timeouts, and empty-state actions.
- Implemented the installable PWA shell, shared offline action queue with action timestamps and automatic sync, photo picker/resizing, signature component, sync status, and field-use guide. Fixed a server error affecting job reports.
- Added frontend tests and manual test scripts; checked 12-month cleanup/anonymisation and ran the 10,000-job performance test. Set up and ran the integrated stack for browser checks and tested installation and field workflows on a phone, finding and verifying fixes for offline sign-in, lost duty status, and duplicate Start actions.
- Prepared setup instructions and documented speed-test results.
- Used Claude as an AI coding assistant.
