# Putting Lantern online (Azure)

One Azure web app serves **both the API and the website** from a single address, `https://<name>.azurewebsites.net`.
Because the browser only ever talks to that one address there is nothing cross-site: sign-in cookies work on every phone
(including iPhone Safari), and no CORS settings are needed. It is also exactly what the phone app will wrap later.

```
phone / browser ── https ──> Azure App Service (Linux, .NET 10)
                               ├─ website (static files in wwwroot)
                               ├─ API  /api/...
                               ├─ Azure SQL Database   (players, quests, rankings)
                               ├─ Blob Storage         (private proof photos, via the app's own identity)
                               └─ Application Insights (logs, errors)
```

## Zero-cost route (what was actually used)

```
./infra/provision.ps1 -Name lanternquest -Location swedencentral -Sku F1 -FreeOnly -Yes
./infra/deploy.ps1 -Name lanternquest
```

`-Sku F1` is the permanently free web app plan (sleeps when idle, about 60 CPU minutes a day, first request after a pause takes about
half a minute); `-FreeOnly` makes the script stop instead of ever creating a paid database. Lessons from the first real run:

* **Region:** a new subscription can be refused in some regions. West Europe refused new SQL servers ("not accepting new
  customers"), and Germany West Central / North Europe had no free-plan web app quota. **Sweden Central worked** for everything.
  To probe a region: `az appservice plan create -g <rg> -n probe -l <region> --is-linux --sku F1`, then delete the probe.
* **Windows PowerShell 5.1** treats any text a program writes to stderr (warnings from Vite, "resource not found" answers from `az`)
  as an error when `$ErrorActionPreference = 'Stop'`; the scripts use `Invoke-Az`, `Invoke-AzTry` and `Invoke-Native` for that.
* **Zip files built in Windows PowerShell store `\` in folder paths** and the Linux web app then sees one odd file name; `deploy.ps1`
  builds the zip entry by entry with `/`.
* The app only looks for its website files at start-up, so the deploy script restarts it after uploading.
* **The free database only allows about 55 awake hours a month** (100,000 vCore-seconds at 0.5 vCore), it stays awake 60 minutes
  after the last query, and that delay cannot be shortened on the free offer. Anything that queries it on a timer burns the
  allowance: the first live version pointed Azure's every-minute health check at `/health/ready` (which queries the database) and
  used the whole month in about two days; the database was then paused until the next month and the app crashed at start-up.
  Now: the health check uses `/health` (no database), the daily photo clean-up only runs when players are using the app anyway,
  and the app starts (and retries the database update in the background) even when the database cannot be reached.
  Check the allowance with `az monitor metrics list --resource <db id> --metric free_amount_remaining`. When it runs out the choice is to
  wait for the next month or switch the database to "continue and bill the overage" (paid from the free trial credit while it lasts).
* Basic-auth file access (Kudu) is off on new apps; to look inside the app use a bearer token:
  `az account get-access-token --resource https://management.azure.com/` against `https://<name>.scm.azurewebsites.net/api/vfs/site/wwwroot/`.

## Cost (typical)

| Part | Cost |
|---|---|
| Web app plan B1 (always on) | about 13 USD/month |
| Azure SQL Database, free offer (serverless, pauses when idle) | 0 USD, or about 5 USD/month (Basic) if the free offer is used up |
| Storage for photos | cents |
| Application Insights / logs | free for the first 5 GB a month |
| **Total** | **about 15-20 USD/month** |

Plus the Anthropic photo checks (cents per photo with Haiku). Delete everything at any time with
`az group delete -n rg-<name>`.

## One-time setup

1. **Azure account.** Sign up at <https://azure.microsoft.com/free> (new accounts get free credit). In the portal open
   *Subscriptions* and make sure one is **Active** with a payment method.
2. **Install the Azure CLI** and sign in:
   ```
   winget install -e --id Microsoft.AzureCLI
   az login
   ```
   If you have several subscriptions: `az account set --subscription "<name or id>"`.
3. **Put fresh secrets on this machine** (never paste them into chat or commit them). The two keys that were pasted into the
   earlier conversation should be replaced first: create new ones in the Anthropic console and in Brevo, delete the old ones, then:
   ```
   cd backend/Lantern.Api
   dotnet user-secrets set "Admin:Email" "you@example.com"
   dotnet user-secrets set "Anthropic:ApiKey" "<new key>"
   dotnet user-secrets set "Verification:Model" "claude-haiku-5-5"
   dotnet user-secrets set "Email:Smtp:Host" "smtp-relay.brevo.com"
   dotnet user-secrets set "Email:Smtp:Port" "587"
   dotnet user-secrets set "Email:Smtp:Username" "<Brevo SMTP login>"
   dotnet user-secrets set "Email:Smtp:Password" "<new Brevo SMTP key>"
   dotnet user-secrets set "Email:Smtp:From" "<a sender you verified in Brevo>"
   ```
   The setup script copies these to Azure for you. Your signing key for production is generated fresh and never leaves Azure.
4. **Create everything:**
   ```
   ./infra/provision.ps1 -Name lanterndg
   ```
   Pick your own short name (lowercase letters and digits). It becomes the address, so it has to be free. The script shows what it will
   create and asks `yes/no` before it does anything that costs money.
5. **Deploy the code:**
   ```
   ./infra/deploy.ps1 -Name lanterndg
   ```
   The first start creates the database tables by itself.
6. **Let the app send email.** Brevo blocks unknown IP addresses. In Brevo go to *Security > Authorised IPs* and either deactivate
   blocking for SMTP keys or authorise the addresses the provision script printed.
7. **Become the admin.** Open the site, **Create account** with the address you set as `Admin:Email` (it needs no invite code),
   confirm it from the email, sign in. *Profile* now shows Manage places, Seasons and Invite codes.
8. **Load the content.** *Manage places > Curated Tbilisi content > Load* (38 places and 6 tours). Optionally *Import from
   OpenStreetMap* for more places.
9. **Invite friends.** *Profile > Invite codes*, create codes, send each person a code. Sign-up needs one (the beta is closed).

## Updating later

* From this machine: `./infra/deploy.ps1 -Name lanterndg`.
* From GitHub: add the repository secret `AZURE_WEBAPP_PUBLISH_PROFILE` (download it from the web app in the portal) and the
  variable `AZURE_WEBAPP_NAME` (*Settings > Secrets and variables > Actions*). From then on every push to `main` whose tests pass
  deploys by itself (the *CI* workflow calls *Deploy to Azure*), unless the push changed nothing the live app is made of (docs,
  tests, `android/`, `infra/`). Without the secret the deploy step is skipped, not failed. *Deploy to Azure* can still be run
  by hand from the Actions tab. Each deploy restarts the app and wakes the free database for about an hour, so merge in
  batches rather than one tiny change at a time. The check after a deploy calls `/health`, which does not touch the database.
* Database changes are applied automatically when the new version starts.

## Good to know

* **Google sign-in** is off until you add `Authentication__Google__ClientId` and `...ClientSecret` in Azure (the redirect address
  to register at Google is `https://<name>.azurewebsites.net/signin-google`).
* **Photos** are private, kept 90 days, then wiped automatically (the points stay).
* **Backups:** Azure SQL keeps point-in-time restore for 7 days by default.
* **First request after a quiet period** can take up to a minute because the free database sleeps while idle.
* **A custom domain** can be added later in the portal (*App Service > Custom domains*) with a free certificate; nothing in the
  code needs to change.
* **Logs:** `az webapp log tail -g rg-<name> -n <name>`, or *Application Insights > Failures* in the portal.
