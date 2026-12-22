# Lantern

A gamified city-exploration web app for Georgian cities (Tbilisi, Rustavi, Batumi): daily map-based quests at three difficulties, photo proof, streaks, badges and a leaderboard.

## Stack

- **Frontend:** TanStack Start · React · TypeScript · Tailwind CSS · shadcn/ui · MapLibre
- **Backend:** C# · ASP.NET Core 10 · EF Core · PostgreSQL · Identity + JWT, with Google sign-in
- **Runs on:** Docker · Vercel · Supabase (Postgres and Storage)

## Getting started

The quickest way needs only Docker:

```bash
docker compose up --build   # everything on http://localhost:8080
```

To work on the code you also need Node and the .NET 10 SDK.

```bash
npm install
dotnet tool restore
docker compose up -d db   # PostgreSQL on localhost:5432

# one-time: a signing key for login tokens (kept out of git)
cd backend/Lantern.Api
dotnet user-secrets set "Jwt:Key" "<at least 32 random characters>"
cd ../..

npm run dev:api   # API on http://localhost:5080 (creates the tables on first run)
npm run dev       # website on http://localhost:3000
```

Google sign-in is optional. See `CLAUDE.md` for how to add the Google credentials.

## Putting it online

See `docs/DEPLOY.md`.

## Scripts

`npm run dev` · `npm run dev:api` · `npm run test:api` · `npm run build` · `npm run lint` · `npm run format`
