# SolarTrack Frontend

## Development

Requirements:

- Node.js `^20.19.0`, `^22.12.0`, or `>=24.0.0`
- npm
- Angular CLI 20 (installed from the project dependencies)

```powershell
cd frontend
npm ci
npm start
```

Open `http://localhost:4200`. The default API base URL is `http://localhost:5080`.

Configure local API access in `src/environments/environment.ts`. Production builds use
`src/environments/environment.production.ts`.

## Build

```powershell
cd frontend
npm run build
```
