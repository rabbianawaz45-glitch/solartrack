# Manual tests

Start the API and frontend first (see the README). Use a local development database only. Sign in
as `planner@solartrack.test` unless stated.

| # | Feature | Steps | Expected result |
|---|---|---|---|
| 1 | Overlap warning | Assign Technician A two jobs on the same date, 09:00–11:00 and 10:00–12:00. | The second save succeeds and shows a warning that stays until closed. |
| 2 | Arrival warning | Run `powershell -ExecutionPolicy Bypass -File database/manual-tests/make-failed-job.ps1` and open the printed link. | The status trail shows distance, GPS accuracy, and a warning, with no coordinates. |
| 3 | Report verification | On the same job, select **Verify report**. | "Verified" is shown. |
| 4 | Follow-up job | On the same job, select **Create follow-up job**. | A new job opens for editing with the same site and type. |
| 5 | Empty day view | Open the day view on a date with no jobs. | A message and a **Create a job** button are shown. |
| 6 | Offline opening | In `frontend`, run `npm ci`, `npm run build`, then `npx http-server@14.1.1 dist/frontend/browser -p 4300 -a 127.0.0.1`. Open the page, wait 40 seconds, set DevTools Network to Offline, and refresh. | The application shell and login page still open. |
| 7 | 12-month cleanup | Run `database/manual-tests/cleanup-setup.sql`, restart the API, then run `database/manual-tests/cleanup-check.sql`. | The results match the expectations at the top of the check script. |
| 8 | Field duty and live location | Sign in as a technician with a job today, go on duty, and allow location. In a planner session, open the live map. End duty on the phone. | The map shows the technician's latest position while on duty and removes the live marker after duty ends. |
| 9 | Offline field completion | As a technician, open today's jobs online once so jobs and checklists are cached. Go on duty, set the network offline, start a job, then submit a completion report with required checklist items, a photo, and signature. Restore the network. | Start, report, and completion sync in order; the job becomes completed and the queue clears. |
| 10 | Rejected offline action | Cache a job as Technician A, go on duty, then queue Start while offline. Before reconnecting, have a planner reassign that still-assigned job to Technician B. Restore the network on Technician A's phone. | The rejected Start and server reason are shown, it is not retried automatically, and the technician can dismiss the item. |
| 11 | Technician location data | As a technician, start a job and submit a report with location available, then open **My location data**. | The technician sees the latest ping, saved Start/report positions, what the office can see, and retention information. |

## Device-only verification

Run field checks on a phone or a browser with camera and location access as well as a desktop
browser. Automated frontend tests run in Chrome but do not validate device permissions, camera
behavior, or real GPS readings.
