# Lantern

Gamified city-exploration web app for Georgian cities (Tbilisi, Rustavi, Batumi): daily map quests at three difficulties, photo proof, streaks, badges, leaderboard.

## Stack

- Frontend: TanStack Start, React, TypeScript, Tailwind, shadcn/ui, MapLibre.
- Backend (`backend/`): C# / ASP.NET Core 10 Web API (Minimal APIs), EF Core 10, ASP.NET Core Identity, JWT, SQL Server (LocalDB in development).
- Supabase was removed completely; do not reintroduce it.

## Commands

- `npm run dev` — frontend dev server (picks the next free port if 3000 is taken; the API allows 3000 and 3001 via `Cors:Origins`)
- `npm run dev:api` — the API on http://localhost:5080 (creates/migrates the `Lantern` database in LocalDB on startup in Development)
- `npm run test:api` — backend integration tests (49 tests, each class uses a throwaway `Lantern_Test_<guid>` LocalDB database that is deleted afterwards)
- `npm run lint` — should report 0 errors (11 harmless fast-refresh warnings are expected)
- `npx tsc --noEmit` — type check
- New migration: `dotnet tool run dotnet-ef migrations add <Name> --project backend/Lantern.Api --output-dir Data/Migrations` (run `dotnet tool restore` once on a new machine)

## First-time setup on a new machine

1. Install Node, the .NET 10 SDK and SQL Server LocalDB; run `npm install` and `dotnet tool restore`.
2. Give the API a JWT signing key (>= 32 bytes, never committed):
   `cd backend/Lantern.Api` then `dotnet user-secrets set "Jwt:Key" "<random text>"`. A strong key from PowerShell:
   `$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b)`
3. Optional, Google sign-in: create a Web OAuth client in Google Cloud Console (Credentials), add the authorized redirect URI `http://localhost:5080/signin-google`, then
   `dotnet user-secrets set "Authentication:Google:ClientId" "..."` and `dotnet user-secrets set "Authentication:Google:ClientSecret" "..."`.
   Without these, email + password still works and `/api/auth/google` answers 501 "not set up".
4. `npm run dev:api` and `npm run dev`.

## Backend layout (`backend/Lantern.Api`)

- `Program.cs` wires everything. Settings are read lazily (inside option callbacks), so user secrets, environment and test overrides all work.
- `Data/`: `LanternDbContext` (Identity + `PlayerProfile` + `Completion`), `Entities/`, `Migrations/`. `PlayerProfile.CityId` holds the city id; `Days`/`Unlocked` are JSON columns. Nickname is unique ignoring case (filtered unique index; relies on SQL Server's case-insensitive default collation).
- `Auth/`: JWT issuing, register/login, Google flow (token returned in the URL fragment of `{frontend}/auth/callback`; `returnUrl` must be one of `Cors:Origins`).
- `Endpoints/`: `/api/me` (GET), `/api/me/progress` (PUT), `/api/me/nickname` (PUT), `/api/me/completions` (POST), `/api/leaderboard` (GET, public).
- `Domain/Rules.cs`: cities, nickname and quest-id rules. Keep `Cities.Known` in sync with `src/data/cities.ts`.
- JwtBearer is the DEFAULT auth scheme so unauthenticated calls get 401 (not a login redirect). Tests assert exact status codes.

## Frontend wiring

- `src/lib/api.ts`: `apiFetch`, token storage (`localStorage["lantern.token"]`, guarded for SSR), `ApiError`. `VITE_API_URL` in `.env` (default http://localhost:5080).
- `src/state/{auth,progress,nickname,leaderboard}.ts(x)` talk to the API. A 401 clears the token; a network error keeps it and retries.
- `src/routes/auth.callback.tsx` handles the Google return (`#token=...`).

## Conventions

- Windows checkout uses CRLF while git stores LF; Prettier is set to `endOfLine: "auto"` so lint stays clean.
- UI is English-first with Georgian (`ka`) translations in `src/i18n`.
- Run `dotnet`/`sqlcmd` from PowerShell, not Git Bash (backslashes and `(localdb)\MSSQLLocalDB` get mangled). `sqlcmd` needs `-I` (quoted identifiers) to modify tables with filtered indexes.
- Write C# and JSON with a file-writing tool, not shell heredocs.

## Status / TODO

- Verified end to end in a real browser against the real API and LocalDB: sign up, complete a quest with a photo, choose a nickname, ranking, sign out and back in.
- Google sign-in is wired and tested up to the redirect, but has not been run against real Google credentials.
- Points are still client-reported (prototype trade-off). Moving scoring server-side, plus GPS checks and stored proof photos, is the next integrity step.
- Not done yet: refresh tokens (access token lasts 7 days), email confirmation / password reset, login rate limiting, httpOnly-cookie auth (the JWT is in localStorage).
- Production needs a real SQL Server (or Azure SQL) and a host for the API: change the connection string, `Cors:Origins` and secrets only.
- The old Supabase project can be paused/deleted in its dashboard; `claude mcp remove supabase` removes the local connector.
