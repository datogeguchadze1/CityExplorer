# Lantern

A gamified city-exploration web app for Georgian cities (Tbilisi, Rustavi, Batumi): daily map-based quests at three difficulties, photo proof, streaks, badges and a leaderboard.

## Stack

- **Frontend:** TanStack Start · React · TypeScript · Tailwind CSS · shadcn/ui · MapLibre
- **Backend:** C# · ASP.NET Core 10 · EF Core · SQL Server (LocalDB for development) · Identity + JWT, with Google sign-in

## Getting started

You need Node, the .NET 10 SDK and SQL Server LocalDB.

```bash
npm install
dotnet tool restore

# one-time: a signing key for login tokens (kept out of git)
cd backend/Lantern.Api
dotnet user-secrets set "Jwt:Key" "<at least 32 random characters>"
cd ../..

npm run dev:api   # API on http://localhost:5080 (creates the Lantern database on first run)
npm run dev       # website on http://localhost:3000
```

Google sign-in is optional. See `CLAUDE.md` for how to add the Google credentials.

## Scripts

`npm run dev` · `npm run dev:api` · `npm run test:api` · `npm run build` · `npm run lint` · `npm run format`
