# Manual tests

Start the API and the frontend first (see the README). Use a local development database only. Sign in as `planner@solartrack.test` unless stated.

| # | Feature | Steps | Expected result |
|---|---|---|---|
| 1 | Overlap warning | Assign Technician A two jobs on the same date, 09:00–11:00 and 10:00–12:00. | The second save succeeds and shows a warning that stays until closed. |
| 2 | Arrival warning | Run `powershell -ExecutionPolicy Bypass -File database/manual-tests/make-failed-job.ps1` and open the printed link. | The status trail shows distance, GPS accuracy and a warning, with no coordinates. |
| 3 | Report verification | On the same job, select **Verify report**. | "Verified" is shown. |
| 4 | Follow-up job | On the same job, select **Create follow-up job**. | A new job opens for editing with the same site and type. |
| 5 | Empty day view | Open the day view on a date with no jobs. | A message and a **Create a job** button are shown. |
| 6 | Offline opening | In `frontend`, run `npm run build`, then `npx http-server@14.1.1 dist/frontend/browser -p 4300 -a 127.0.0.1`. Open the page, wait 40 seconds, set DevTools Network to Offline and refresh. | The login page still opens. |
| 7 | 12-month cleanup | Run `database/manual-tests/cleanup-setup.sql`, restart the API, then run `cleanup-check.sql`. | As written at the top of the check script. |

## Not covered yet

Phone tests for the field screens (photos, signature, offline sync) are waiting for those screens.
