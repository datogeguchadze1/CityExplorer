# Lantern

Gamified city-exploration web app for Georgian cities (Tbilisi, Rustavi, Batumi): daily map quests at three difficulties, photo proof, streaks, badges, leaderboard.

## Stack

TanStack Start, React, TypeScript, Tailwind, shadcn/ui, MapLibre, Supabase (auth + Postgres).

## Commands

- `npm run dev` — dev server (picks the next free port if 3000 is taken)
- `npm run lint` — should report 0 errors (11 harmless fast-refresh warnings are expected)
- `npx tsc --noEmit` — type check

## Supabase

- Config lives in `.env` (`VITE_SUPABASE_URL`, `VITE_SUPABASE_PUBLISHABLE_KEY`); see `.env.example`.
- `supabase/schema.sql` is the full schema; `supabase/migrate-leaderboard.sql` upgrades an older DB. The live project is already migrated and matches `schema.sql`.
- Tables: `profiles` (private, RLS: own row only; `district_id` holds the city id) and `completions`.
- Public ranking is the `leaderboard` view (nickname, city_id, points, streak; only players with a nickname and points > 0). It is intentionally security-definer, so the advisor warning about it can be ignored.
- `handle_new_user` trigger creates a profile on signup; public RPC execute is revoked.
- Client code: `src/state/{auth,progress,nickname,leaderboard}.ts(x)`.

## Conventions

- Windows checkout uses CRLF while git stores LF; Prettier is set to `endOfLine: "auto"` so lint stays clean.
- UI is English-first with Georgian (`ka`) translations in `src/i18n`.

## Status / TODO

- Backend flow verified via API with a throwaway user (profile trigger, nickname, progress sync, completions, leaderboard, RLS). The UI flow (nickname dialog, Leaderboard tab, sign-in) has not been tested in a browser.
- Real email signup not yet tested (Supabase rejects `example.com` addresses).
- Enable leaked-password protection in the Supabase dashboard (Authentication settings); can't be done from code.
- Duplicate-nickname handling is enforced by a unique index but not exercised in testing.
