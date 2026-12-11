# Working together

Every member must be able to explain the parts they built, so everyone commits their own work
from their own account.

## Branches

- `main` always runs. Do not push half-finished work to it.
- Work on a branch named `feature/<area>-<short-name>`, for example `feature/backend-auth`,
  `feature/office-day-view`, `feature/field-report`.
- Merge into `main` when the feature works. Pull `main` into your branch first to avoid conflicts.

## Commits

- Small and often, one idea per commit.
- Message style: an imperative sentence, for example `Add job assign endpoint with version check`.
- Never commit passwords, keys, connection strings or uploaded files.
  Real settings go in `appsettings.Local.json` (ignored by Git); the committed
  `appsettings.Example.json` shows the shape.

## Areas (so we do not edit the same files)

| Area | Folder |
| --- | --- |
| Database and backend | `database/`, `backend/` |
| Office screens (O1 to O9) | `frontend/src/app/office/` |
| Field screens (F1 to F5) | `frontend/src/app/field/` |
| Shared UI, auth, interceptors | `frontend/src/app/shared/`, `frontend/src/app/core/` |

Tell the group before changing a shared file.
