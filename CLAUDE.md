# Lantern

Gamified city-exploration web app, Tbilisi only for now (Rustavi and Batumi were removed from the city lists on purpose; to bring them back add them to `Cities` in `Domain/Rules.cs` AND `src/data/cities.ts`, and give them places): daily map quests at three difficulties, photo proof, streaks, badges, leaderboard.

## Stack

- Frontend: TanStack Start, React, TypeScript, Tailwind, shadcn/ui, MapLibre.
- Backend (`backend/`): C# / ASP.NET Core 10 Web API (Minimal APIs), EF Core 10, ASP.NET Core Identity, JWT, SQL Server (LocalDB in development).
- Supabase was removed completely; do not reintroduce it.

## Commands

- `npm run dev` — frontend dev server (picks the next free port if 3000 is taken; the API allows 3000 and 3001 via `Cors:Origins`)
- `npm run dev:api` — the API on http://localhost:5080 (creates/migrates the `Lantern` database in LocalDB on startup in Development)
- `npm run test:api` — backend integration tests (279 tests, each class uses a throwaway `Lantern_Test_<guid>` LocalDB database that is deleted afterwards)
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
- `Data/`: `LanternDbContext` (Identity + `PlayerProfile` + `Completion` + `Place` + `DailyQuest`), `Entities/`, `Migrations/`. `PlayerProfile.CityId` holds the city id; `Points`/`Streak`/`Km`/`LastCompletedDate` are written by the server only. Nickname is unique ignoring case (filtered unique index; relies on SQL Server's case-insensitive default collation).
- `Auth/`: short-lived JWT access token (`Jwt:ExpiryMinutes`, 15) + a rotating refresh token in an httpOnly cookie (`lantern.rt`, `Path=/api/auth`, `SameSite=Lax`, `Secure` on https). `RefreshService` stores only the SHA-256 of each token (`RefreshTokens` table), rotates it on every `POST /api/auth/refresh`, allows a 20 s grace for a second tab, and ends all of a player's sessions if an old token is replayed later or the password is reset. `POST /api/auth/logout` revokes the current one; refresh/logout refuse a request whose `Origin` is not in `Cors:Origins`; CORS allows credentials. Register/login/confirm/Google all start a session. Google flow: the callback sets the cookie and redirects to `{frontend}/auth/callback` (no token in the URL; the page calls refresh); `returnUrl` must be one of `Cors:Origins`. Refresh lifetime `Auth:RefreshDays` (30). In production the cookie needs https and the app and API on the same site (e.g. app.x.com + api.x.com).
- Privacy (M3): `GET /api/me/export` (JSON of everything held), `DELETE /api/me` (body `{confirm:"DELETE", password}`; deletes rows, sessions and stored photos), `RetentionWorker` clears photos and raw GPS of submissions older than `Retention:PhotoDays` (90). Frontend pages `/privacy` and `/terms` are drafts with `[contact email to be added]` placeholders and need a lawyer's review.
- Email (M3): `Services/Email` (`IEmailSender`: `SmtpEmailSender` via MailKit when `Email:Smtp:Host` is set, else `LoggingEmailSender` writes the email and its link to the API log; `AccountMailer` builds the confirm/reset mails, links point at `App:FrontendUrl` or the first `Cors:Origins`). `Auth:RequireConfirmedEmail` is true by default (register answers 202 `{confirmationRequired}`, login answers 403 `code: email_not_confirmed` until confirmed) and false in `appsettings.Development.json`; to try the real flow locally run the API with `Auth__RequireConfirmedEmail=true` and copy the link from the log. Endpoints: `/api/auth/{confirm-email,resend-confirmation,forgot-password,reset-password}` (the last two always answer 204 for unknown addresses); frontend pages `/auth/confirm`, `/forgot`, `/auth/reset`. Auth endpoints are rate limited per IP (`RateLimit:AuthPerMinute`, 20). Email text is English only. In production the ASP.NET data-protection keys must be persisted or links die on restart (M6).
- Invite codes (M3): `InviteCode` rows (`XXXX-XXXX`, `MaxUses`, optional expiry, `IsActive`), `Services/InviteService` (atomic redeem with one `ExecuteUpdate`, released again if the account cannot be created). `Auth:RequireInviteCode` is true by default (register answers 400 `code: invite_invalid` without a valid code; `GET /api/auth/options` tells the app whether to show the field) and false in `appsettings.Development.json`; Google sign-up carries the code via `?inviteCode=` (new accounts only; failure redirects to `/login#error=invite`, not covered by an automated test). Admin: `GET/POST /api/admin/invites`, `DELETE /api/admin/invites/{id}` (switch off), page `/admin/invites`. The very first admin has no code to create codes with: set `Admin:Email`, then either register while `RequireInviteCode` is off or insert one row into `InviteCodes` with sqlcmd.
- `Endpoints/`: `/api/me` (GET), `/api/me/settings` (PUT: city + onboarded only), `/api/me/nickname` (PUT), `/api/quests/{id}/submit` (POST multipart, the only way to earn points), `/api/submissions/{id}/photo` (GET, owner/admin), `/api/leaderboard` (GET, public), `/api/quests/today` (GET), `/api/admin/places` (CRUD + `/import-osm`, Admin only).
- Quests are real: `Place` rows (curated by hand, or imported from OpenStreetMap) and `DailyQuest` rows. `Services/QuestService` chooses each player's 3 quests (easy ~0.5 km, medium ~2 km, hard ~4.5 km from the player; curated preferred; no repeat within 14 days) on the first call of the Georgian day (fixed UTC+4) and then freezes them (unique index on user/date/difficulty). The player's position is used to choose and never stored.
- Proof photos (M2): `Services/SubmissionService` runs cheap checks first (quest is the player's, today's, open, max 3 attempts; GPS fix accurate enough; distance <= radius + min(accuracy, 100 m)), then `Services/Photos/PhotoProcessor` (decode, strip EXIF/GPS, resize <= 1280, SHA-256 + dHash), reuse detection (same/similar photo by anyone within 30 days), a daily AI cap, and `IPhotoVerifier` (`AnthropicPhotoVerifier` when `Anthropic:ApiKey` is set; `GpsOnlyPhotoVerifier` when `Verification:AllowGpsOnly` is true, on in Development; otherwise `Unconfigured` answers 503). Approval awards points/streak/km in one transaction. Photos are stored via `IPhotoStore` (`LocalDiskPhotoStore` in `App_Data/photos`, git-ignored; Azure Blob planned) and are only readable through the API. Per-user rate limit `RateLimit:SubmitPerHour` (20). Model: `Verification:Model` (default `claude-opus-5-5`; `claude-haiku-5-5` is far cheaper, tune with real photos). Rejection messages come from the server in English only.
- `Services/OsmImporter`: Overpass import per city, tries several public servers in turn (they are often busy and can answer `200` with a plain-text error), skips memorial plaques, never overwrites curated places or places an admin edited (`EditedByAdmin`). Run it from the admin page (`/admin/places`) or `POST /api/admin/places/import-osm?city=...`; the dev database already holds ~600 Tbilisi places.
- Admin: the account whose email equals `Admin:Email` (user-secrets: `dotnet user-secrets set "Admin:Email" "you@example.com"`, case-insensitive) gets the `Admin` role at its next sign-in; the role travels in the JWT (`role` claim) and `GET /api/me` returns `isAdmin`. Outside Development the email must be confirmed.
- Curated content (M5): `Data/Seed/tbilisi.json` (embedded in the app) holds 38 hand-picked Tbilisi places (English and Georgian title/description/photo hint, radius, coordinates taken from the OpenStreetMap data) and 6 free tours (`Tour`/`TourStop` tables). `ContentSeeder` loads it: `POST /api/admin/content/tbilisi` or the Load button on `/admin/places`; safe to repeat (places are matched by `Place.SeedKey`; places an admin edited are skipped; the imported copy of each place, listed by `osmId`/`extraOsmIds`, is switched off and marked edited so the OSM import never revives it; tours are overwritten from the file). Public `GET /api/tours` and `GET /api/tours/{slug}` (stops in order, `visited` = the player has an approved photo at that place); frontend `/explorer` (list) and `/tour/$slug`. Tours are a guide only: points still come from daily quests. `QuestService` now uses a hand-picked place whenever one is within `CuratedFitMeters(target)` of the difficulty's distance (400 m / 800 m / 1.8 km), else falls back to imported places. `ContentFileTests` guards the file (coordinates inside Tbilisi, both languages present, no two places within 25 m, tours only use known places, walking tours have no hop over 4.5 km). The Georgian text was drafted by the assistant and has NOT been reviewed by a native speaker.
- Rankings (M4): `Services/LeaderboardService`. `GET /api/leaderboard?scope=all|week|season` (public, top 100): `all` uses the player's stored total; `week` (Monday to Sunday, Georgian dates) and `season` are summed from `Completions` by Georgian date (`CompletedAt` is UTC, Georgia is UTC+4), only players with a nickname and points in the period; `season` answers 404 when no season is running. `GET /api/leaderboard/info` gives today, this week's dates and the running season. `Season` rows (name, first and last day inclusive, optional prize text; no overlaps) are managed by admins at `/api/admin/seasons` and `/admin/seasons`. No server cache yet (cheap at beta size). The ranking screen shows a Season tab and the prize only when an admin created them, so nothing invented is shown.
- `Domain/Rules.cs`: cities (centres and bounding boxes), nickname and quest-id rules. Keep `Cities.All` in sync with `src/data/cities.ts`. `Domain/Geo.cs`: haversine distance, bounding box, `GeorgiaTime`.
- JwtBearer is the DEFAULT auth scheme so unauthenticated calls get 401 (not a login redirect). Tests assert exact status codes.

## Frontend wiring

- `src/lib/api.ts`: `apiFetch` (sends the session cookie, keeps the access token in memory only, never in storage; on a 401 it calls `refreshSession()` once and retries), `ApiError`. `VITE_API_URL` in `.env` (default http://localhost:5080).
- `src/state/{auth,progress,me,nickname,leaderboard}.ts(x)` talk to the API; `progress` only keeps city + onboarded (synced via `PUT /api/me/settings`), points/streak/km/completed come from `useMe()`. `QuestSheet` takes a fresh GPS fix, uploads multipart via `apiFetch(..., { form })` and shows the server's verdict. A 401 clears the token; a network error keeps it and retries.
- `src/routes/auth.callback.tsx` handles the Google return (`#token=...`).
- `src/state/quests.ts` (`useTodayQuests`) loads today's quests from the API after the GPS answer; `src/data/quests.ts` only holds the `Quest` type and the API mapper. Quests need an account (signed-out players see a sign-in card).
- `src/routes/admin.places.tsx` (+ `PlacePicker` map) is the admin tool for places; Profile shows a "Manage places" link for admins.

## Conventions

- Windows checkout uses CRLF while git stores LF; Prettier is set to `endOfLine: "auto"` so lint stays clean.
- UI is English-first with Georgian (`ka`) translations in `src/i18n`.
- Run `dotnet`/`sqlcmd` from PowerShell, not Git Bash (backslashes and `(localdb)\MSSQLLocalDB` get mangled). `sqlcmd` needs `-I` (quoted identifiers) to modify tables with filtered indexes.
- Write C# and JSON with a file-writing tool, not shell heredocs.

## Status / TODO

- Verified end to end in a real browser against the real API and LocalDB: sign up, complete a quest with a photo, choose a nickname, ranking, sign out and back in.
- Google sign-in is wired and tested up to the redirect, but has not been run against real Google credentials.
- Roadmap to a closed beta: M0 (honesty cleanup), M1 (real places + server-chosen daily quests + admin + OSM import) and M2 (server-side GPS + photo check + scoring; verified in a real browser with spoofed GPS: too far rejected, at the spot approved, reused photo caught) are done. M3 is in progress: email confirmation + password reset + SMTP sender + auth rate limit are done and verified in a real browser. M3 is complete (email, invite codes, cookie sessions, export/delete, privacy/terms drafts). M4 is done too (Tbilisi-only week, season and all-time rankings from completions, admin-managed seasons). M5 is done in code (curated Tbilisi content + tours; needs the owner's review of places and a native Georgian review). Next: M6 Azure deploy, M7 PWA for phones.
- The live AI check has not been run yet (needs `dotnet user-secrets set "Anthropic:ApiKey" "..."`); until then dev mode accepts any photo taken within range. Tune `Verification:MinConfidence`/model with a few real and bad photos once a key exists.
- Quest titles come from OpenStreetMap names: when a place has no English name the Georgian name shows in the English UI.
- Not done yet: deployment-level hardening (persist ASP.NET data-protection keys, https, Azure), a real Georgian review of the new auth/legal texts, the Google callback invite path has no automated test, and the e2e browser scripts used so far live outside the repo.
- Production needs a real SQL Server (or Azure SQL) and a host for the API: change the connection string, `Cors:Origins` and secrets only.
- The old Supabase project can be paused/deleted in its dashboard; `claude mcp remove supabase` removes the local connector.
