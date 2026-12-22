# Putting Lantern online (Vercel + Supabase)

```
phone / browser ── https ──> Vercel: one container (Dockerfile.vercel)
                               ├─ website (static files)
                               ├─ API  /api/...
                               ├─ Supabase Postgres   (players, quests, rankings; schema "lantern")
                               └─ Supabase Storage    (private proof photos, bucket "photos")
```

Accounts and sign-in stay in our own API (ASP.NET Core Identity); Supabase Auth is not used.

## 1. Supabase

1. Create a project in **Frankfurt (eu-central-1)**. It has to be near the Vercel region in `vercel.json` (`fra1`): every request
   makes several database calls, so distance is felt. If the project is elsewhere, change `regions` to match.
2. *Connect > .NET (or ADO.NET) > Transaction pooler*: copy the string (port **6543**) and put the database password in it.
3. *Settings > API Keys*: copy a **secret** key (`sb_secret_...`). It bypasses all access rules: only ever put it in Vercel.

Nothing else: the tables are created at the first start, and the private bucket when the first photo is saved.

## 2. Vercel

Import the GitHub repository. Leave build settings alone; `Dockerfile.vercel` is found by its name. Add these environment
variables (Production) **before** the first deploy:

| Name | Value |
|---|---|
| `ConnectionStrings__Default` | the string from Supabase |
| `Storage__Supabase__Url` | `https://<project-ref>.supabase.co` |
| `Storage__Supabase__SecretKey` | `sb_secret_...` |
| `Jwt__Key` | at least 32 random bytes: `openssl rand -base64 48` |
| `CRON_SECRET` | another random value: `openssl rand -hex 32` |
| `PORT` | `8080` |
| `App__FrontendUrl` | the site's address, e.g. `https://lantern.vercel.app` (used in email links) |
| `Admin__Email` | your address |
| `Email__Smtp__Host`, `__Port`, `__Username`, `__Password`, `__From` | the mail server (without it nobody can confirm an address) |
| `Anthropic__ApiKey` | for photo checks (without it photos are answered with 503) |
| `Verification__Model` | optional, `claude-haiku-5-5` is the cheap choice |
| `Authentication__Google__ClientId`, `__ClientSecret` | optional; register `https://<site>/signin-google` at Google |

Use a separate Supabase project for Preview deployments, or give them no variables: a preview pointed at the production
database would run its unfinished migrations there.

## 3. First run

1. `https://<site>/health/ready` should answer `ready`.
2. Create an account with the `Admin__Email` address (no invite code needed), confirm it from the email, sign in.
3. *Manage places > Curated Tbilisi content > Load*. Then *Profile > Invite codes* for your testers.

## Good to know

* **Container support on Vercel is in beta.** The image is an ordinary one and runs on any container host that sets `PORT`.
* **Requests over 4.5 MB are refused by Vercel.** The app shrinks photos to 1600 px before sending, far below that.
* **The container sleeps when idle** and starts again in a few seconds. Nothing may rely on a timer inside the app: the daily photo
  clean-up is a Vercel cron job (`vercel.json`) that calls `/api/cron/retention` with `CRON_SECRET`.
* **Rate limits are counted per running container**, so they are looser when several run. Account lock-out after five wrong
  passwords, three attempts per quest and the daily AI limit are counted in the database and always hold.
* **Free Supabase projects pause** after about a week without use; the daily clean-up normally keeps this one awake.
* **Never move the tables to the `public` schema**: Supabase publishes that one through its Data API.
* **The Android app** opens the address in `android/twa-manifest.json`. After a move it needs a new build with the new address.
* **Data from the Azure site** is not copied by any of this.
