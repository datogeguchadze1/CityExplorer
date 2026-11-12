<#
.SYNOPSIS
  Creates the whole Lantern beta on Azure: one resource group with the web app (API + website), the database,
  photo storage and monitoring. Run it once. See docs/DEPLOY.md for the step by step.

.EXAMPLE
  ./infra/provision.ps1 -Name lanterndg

.NOTES
  - Needs the Azure CLI (`az`), signed in (`az login`) with the subscription you want to use selected.
  - Secrets (Anthropic key, email settings, admin address) are read from this machine's dotnet user-secrets and sent
    straight to Azure. Nothing is printed and nothing is written to the repository.
  - Safe to run again with the same -Name: existing resources are reused and the settings are refreshed.
#>
[CmdletBinding()]
param(
  # Short unique name, lowercase letters and digits. It becomes the web address: https://<Name>.azurewebsites.net
  [Parameter(Mandatory)] [ValidatePattern('^[a-z][a-z0-9]{2,13}$')] [string] $Name,
  [string] $Location = 'westeurope',
  # B1 is the smallest plan with "always on" (about 13 USD a month). F1 is free but sleeps and is slow.
  [ValidateSet('F1', 'B1', 'B2')] [string] $Sku = 'B1',
  [string] $SqlAdmin = 'lanternadmin',
  # Skip the "Continue? yes/no" question (used when someone already said yes).
  [switch] $Yes,
  # Never create anything that costs money: if the free database offer is not available, stop instead of using a paid one.
  [switch] $FreeOnly
)

$ErrorActionPreference = 'Stop'
$env:AZURE_EXTENSION_USE_DYNAMIC_INSTALL = 'yes_without_prompt'
$env:AZURE_EXTENSION_DYNAMIC_INSTALL_ALLOW_PREVIEW = 'true'
$repo = Split-Path -Parent $PSScriptRoot

function Invoke-Az {
  # Runs az, stops on failure, returns parsed JSON when there is output.
  $out = & az @args --only-show-errors -o json 2>&1
  if ($LASTEXITCODE -ne 0) { throw "az $($args -join ' ') failed:`n$out" }
  if ($out) { return ($out | Out-String | ConvertFrom-Json) }
}

function Invoke-AzTry {
  # Like Invoke-Az but never throws: for questions whose honest answer may be "no" (does it exist yet? is the offer available?).
  # Windows PowerShell turns any text a program writes to stderr into an error when ErrorActionPreference is Stop, so relax it here.
  $old = $ErrorActionPreference
  $ErrorActionPreference = 'Continue'
  try {
    $out = & az @args --only-show-errors -o json 2>&1 | ForEach-Object { "$_" }
    $ok = ($LASTEXITCODE -eq 0)
  } finally { $ErrorActionPreference = $old }
  return [pscustomobject]@{ Ok = $ok; Text = ($out -join "`n") }
}

function New-RandomSecret([int] $Bytes) {
  $b = New-Object byte[] $Bytes
  [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
  return [Convert]::ToBase64String($b)
}

function New-SqlPassword {
  # 28 letters and digits plus one of each class, no characters that need escaping in a connection string.
  $chars = 'abcdefghijkmnopqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ23456789'
  $b = New-Object byte[] 28
  [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b)
  $body = -join ($b | ForEach-Object { $chars[$_ % $chars.Length] })
  return "Aa1-$body"
}

# ---------- 0. who am I, and what will this cost ----------
$account = Invoke-Az account show
Write-Host ""
Write-Host "Subscription : $($account.name) ($($account.id))" -ForegroundColor Cyan
Write-Host "Signed in as : $($account.user.name)"
Write-Host "Region       : $Location"
Write-Host "Web address  : https://$Name.azurewebsites.net"
Write-Host ""
Write-Host "This creates (roughly): web app plan $Sku, an Azure SQL database (free offer if your subscription still has it,"
Write-Host "otherwise Basic at about 5 USD/month), a storage account for photos and Application Insights."
Write-Host "Typical total: 15-20 USD a month on B1. Delete everything any time with: az group delete -n rg-$Name"
if (-not $Yes) {
  $answer = Read-Host "Continue? (yes/no)"
  if ($answer -ne 'yes') { Write-Host 'Stopped. Nothing was created.'; return }
}

# ---------- 1. secrets from this machine ----------
$secrets = @{}
Push-Location $repo
try {
  foreach ($line in (& dotnet user-secrets list --project backend/Lantern.Api 2>$null)) {
    $i = $line.IndexOf(' = ')
    if ($i -gt 0) { $secrets[$line.Substring(0, $i)] = $line.Substring($i + 3) }
  }
} finally { Pop-Location }
foreach ($needed in 'Admin:Email', 'Anthropic:ApiKey', 'Email:Smtp:Host', 'Email:Smtp:Password') {
  if (-not $secrets.ContainsKey($needed)) { Write-Warning "Not set on this machine: $needed (the matching feature will be off until you add it in Azure)." }
}

# ---------- 2. names ----------
$rg = "rg-$Name"; $sqlServer = "$Name-sql"; $db = 'Lantern'; $storage = "st$Name"
$plan = "plan-$Name"; $law = "law-$Name"; $ai = "ai-$Name"
$url = "https://$Name.azurewebsites.net"

# ---------- 2b. a new subscription must switch on each kind of service once ----------
Write-Host "`nSwitching on the Azure services this needs (first time only, can take a few minutes)" -ForegroundColor Cyan
foreach ($provider in 'Microsoft.Web', 'Microsoft.Sql', 'Microsoft.Storage', 'Microsoft.Insights', 'Microsoft.OperationalInsights') {
  Invoke-Az provider register --namespace $provider --wait | Out-Null
}

# ---------- 3. resource group ----------
Write-Host "`n[1/7] Resource group" -ForegroundColor Cyan
Invoke-Az group create -n $rg -l $Location | Out-Null

# ---------- 4. database ----------
Write-Host "[2/7] Database (this takes a minute or two)" -ForegroundColor Cyan
$sqlPassword = New-SqlPassword
$existingServer = (Invoke-AzTry sql server show -g $rg -n $sqlServer).Ok
if (-not $existingServer) {
  Invoke-Az sql server create -g $rg -n $sqlServer -l $Location --admin-user $SqlAdmin --admin-password $sqlPassword --minimal-tls-version 1.2 | Out-Null
} else {
  # Reusing the server: set a fresh password so the settings below always match.
  Invoke-Az sql server update -g $rg -n $sqlServer --admin-password $sqlPassword | Out-Null
}
Invoke-Az sql server firewall-rule create -g $rg -s $sqlServer -n AllowAzureServices --start-ip-address 0.0.0.0 --end-ip-address 0.0.0.0 | Out-Null
$dbExists = (Invoke-AzTry sql db show -g $rg -s $sqlServer -n $db).Ok
if (-not $dbExists) {
  $created = Invoke-AzTry sql db create -g $rg -s $sqlServer -n $db --edition GeneralPurpose --family Gen5 --capacity 2 --compute-model Serverless `
      --min-capacity 0.5 --auto-pause-delay 60 --backup-storage-redundancy Local --use-free-limit --free-limit-exhaustion-behavior AutoPause
  if (-not $created.Ok) {
    Write-Host "The free database was not created. Azure said:`n$($created.Text)" -ForegroundColor Yellow
    if ($FreeOnly) {
      throw 'The free database offer is not available for this subscription or region, and -FreeOnly is set, so nothing paid was created. Try another -Location, or run without -FreeOnly to use a Basic database (about 5 USD/month).'
    }
    Write-Warning 'The free database offer is not available here; creating a Basic database (about 5 USD/month) instead.'
    Invoke-Az sql db create -g $rg -s $sqlServer -n $db --edition Basic --capacity 5 --backup-storage-redundancy Local | Out-Null
  }
}
# Retry settings because a serverless database sleeps when idle and takes a short while to wake up.
$connection = "Server=tcp:$sqlServer.database.windows.net,1433;Initial Catalog=$db;User ID=$SqlAdmin;Password=$sqlPassword;" +
              'Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;ConnectRetryCount=4;ConnectRetryInterval=10;MultipleActiveResultSets=True'

# ---------- 5. photo storage ----------
Write-Host "[3/7] Photo storage" -ForegroundColor Cyan
Invoke-Az storage account create -g $rg -n $storage -l $Location --sku Standard_LRS --kind StorageV2 `
  --allow-blob-public-access false --min-tls-version TLS1_2 --https-only true | Out-Null
$storageId = (Invoke-Az storage account show -g $rg -n $storage).id

# ---------- 6. monitoring ----------
Write-Host "[4/7] Monitoring" -ForegroundColor Cyan
Invoke-Az monitor log-analytics workspace create -g $rg -n $law -l $Location | Out-Null
$lawId = (Invoke-Az monitor log-analytics workspace show -g $rg -n $law).id
$insights = Invoke-Az monitor app-insights component create --app $ai -g $rg -l $Location --workspace $lawId --kind web --application-type web

# ---------- 7. web app ----------
Write-Host "[5/7] Web app" -ForegroundColor Cyan
Invoke-Az appservice plan create -g $rg -n $plan -l $Location --is-linux --sku $Sku | Out-Null
$appExists = (Invoke-AzTry webapp show -g $rg -n $Name).Ok
if (-not $appExists) {
  Invoke-Az webapp create -g $rg -p $plan -n $Name --runtime 'DOTNETCORE:10.0' | Out-Null
}
Invoke-Az webapp update -g $rg -n $Name --https-only true | Out-Null
Invoke-Az webapp config set -g $rg -n $Name --always-on ($Sku -ne 'F1').ToString().ToLower() --http20-enabled true `
  --min-tls-version 1.2 --ftps-state Disabled | Out-Null
$appId = (Invoke-Az webapp show -g $rg -n $Name).id
try {
  # /health, NOT /health/ready: Azure pings this every minute, and a check that touches the database keeps the free
  # serverless database awake around the clock, which uses up its monthly free allowance in about two days.
  Invoke-Az resource update --ids "$appId/config/web" --set properties.healthCheckPath=/health | Out-Null
} catch {
  Write-Warning "Could not set the health check (the free plan may not support it): $($_.Exception.Message.Split("`n")[0])"
}

Write-Host "[6/7] Letting the web app use photo storage (no keys, its own identity)" -ForegroundColor Cyan
$principal = (Invoke-Az webapp identity assign -g $rg -n $Name).principalId
$role = Invoke-AzTry role assignment create --assignee-object-id $principal --assignee-principal-type ServicePrincipal `
    --role 'Storage Blob Data Contributor' --scope $storageId
if (-not $role.Ok -and $role.Text -notmatch 'already exists') { throw "Could not give the web app access to photo storage:`n$($role.Text)" }

# ---------- 8. settings ----------
Write-Host "[7/7] Settings" -ForegroundColor Cyan
$settings = [ordered]@{
  'ASPNETCORE_ENVIRONMENT'                   = 'Production'
  'Jwt__Key'                                 = (New-RandomSecret 48)
  'ConnectionStrings__Default'               = $connection
  'Storage__Blob__Account'                   = $storage
  'Cors__Origins__0'                         = $url
  'App__FrontendUrl'                         = $url
  'APPLICATIONINSIGHTS_CONNECTION_STRING'    = $insights.connectionString
}
# Keep the signing key the same on a re-run, otherwise everyone would be signed out.
$listed = Invoke-AzTry webapp config appsettings list -g $rg -n $Name
$current = if ($listed.Ok -and $listed.Text) { $listed.Text | ConvertFrom-Json } else { $null }
if ($current) {
  $old = $current | Where-Object { $_.name -eq 'Jwt__Key' } | Select-Object -First 1
  if ($old) { $settings['Jwt__Key'] = $old.value }
}
$map = @{
  'Admin:Email' = 'Admin__Email'; 'Anthropic:ApiKey' = 'Anthropic__ApiKey'; 'Verification:Model' = 'Verification__Model'
  'Email:Smtp:Host' = 'Email__Smtp__Host'; 'Email:Smtp:Port' = 'Email__Smtp__Port'; 'Email:Smtp:Username' = 'Email__Smtp__Username'
  'Email:Smtp:Password' = 'Email__Smtp__Password'; 'Email:Smtp:From' = 'Email__Smtp__From'
  'Authentication:Google:ClientId' = 'Authentication__Google__ClientId'; 'Authentication:Google:ClientSecret' = 'Authentication__Google__ClientSecret'
}
foreach ($key in $map.Keys) { if ($secrets.ContainsKey($key)) { $settings[$map[$key]] = $secrets[$key] } }

# Written to a temporary file so special characters in secrets survive the command line, then removed.
$file = Join-Path $env:TEMP "lantern-settings-$([guid]::NewGuid().ToString('N')).json"
try {
  ($settings.GetEnumerator() | ForEach-Object { @{ name = $_.Key; value = [string]$_.Value; slotSetting = $false } } | ConvertTo-Json -Depth 3) |
    Set-Content -Path $file -Encoding UTF8
  Invoke-Az webapp config appsettings set -g $rg -n $Name --settings "@$file" | Out-Null
} finally { Remove-Item $file -Force -ErrorAction SilentlyContinue }

# ---------- done ----------
$outbound = (Invoke-Az webapp show -g $rg -n $Name).possibleOutboundIpAddresses
Write-Host ""
Write-Host "Done. The empty app is created at $url" -ForegroundColor Green
Write-Host ""
Write-Host "Next:" -ForegroundColor Cyan
Write-Host "  1. Deploy the code:   ./infra/deploy.ps1 -Name $Name"
Write-Host "  2. Email: Brevo blocks unknown IP addresses. In Brevo (Security > Authorised IPs) deactivate blocking for SMTP keys,"
Write-Host "     or authorise these addresses used by your web app:"
Write-Host "     $outbound"
Write-Host "  3. Open $url , create your account with your admin email, confirm it from the email."
Write-Host ""
Write-Host "To remove everything later: az group delete -n $rg"
