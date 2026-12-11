# Backend (.NET Core Web API)

Layers (each depends only on the one below, through interfaces):

1. **Controllers** - accept requests, check roles, return responses. No business rules, no SQL.
2. **Services** - job status flow, assignment, duty-session rules, report hashing, arrival check.
3. **Repositories** - Dapper implementations. The only place SQL exists, always parameterised.
4. **MySQL**

Planned project folder: `backend/SolarTrack.Api/`

Settings: copy `appsettings.Example.json` to `appsettings.Local.json` and fill in your values.
