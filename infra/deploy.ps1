<#
.SYNOPSIS
  Builds the website, publishes the API with the website inside it and uploads it to the Azure web app.

.EXAMPLE
  ./infra/deploy.ps1 -Name lanterndg

.NOTES
  Needs: Node, the .NET 10 SDK and the Azure CLI signed in to the right subscription. Run infra/provision.ps1 once before this.
#>
[CmdletBinding()]
param(
  [Parameter(Mandatory)] [ValidatePattern('^[a-z][a-z0-9]{2,13}$')] [string] $Name,
  # Skip the website build when only the API changed and wwwroot is already fresh.
  [switch] $SkipWebsite
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$rg = "rg-$Name"
$url = "https://$Name.azurewebsites.net"
$publish = Join-Path $env:TEMP "lantern-publish-$([guid]::NewGuid().ToString('N'))"
$zip = "$publish.zip"

function Step($text) { Write-Host "`n$text" -ForegroundColor Cyan }

Push-Location $repo
try {
  if (-not $SkipWebsite) {
    Step '[1/4] Building the website'
    if (-not (Test-Path node_modules)) { npm ci; if ($LASTEXITCODE -ne 0) { throw 'npm ci failed' } }
    npm run build:web
    if ($LASTEXITCODE -ne 0) { throw 'The website build failed' }
  }

  Step '[2/4] Publishing the API (Release, Linux)'
  dotnet publish backend/Lantern.Api --configuration Release --runtime linux-x64 --self-contained false --output $publish
  if ($LASTEXITCODE -ne 0) { throw 'dotnet publish failed' }
  if (-not (Test-Path (Join-Path $publish 'wwwroot/_shell.html'))) { throw 'The website is missing from the publish folder. Run without -SkipWebsite.' }

  Step '[3/4] Packing and uploading'
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  if (Test-Path $zip) { Remove-Item $zip -Force }
  [IO.Compression.ZipFile]::CreateFromDirectory($publish, $zip, [IO.Compression.CompressionLevel]::Optimal, $false)
  az webapp deploy -g $rg -n $Name --src-path $zip --type zip --only-show-errors
  if ($LASTEXITCODE -ne 0) { throw 'az webapp deploy failed' }

  Step '[4/4] Waiting for the app to start (the database may be waking up, this can take a minute)'
  $ready = $false
  foreach ($i in 1..24) {
    try {
      $response = Invoke-WebRequest -UseBasicParsing "$url/health/ready" -TimeoutSec 30
      if ($response.StatusCode -eq 200) { $ready = $true; break }
    } catch { }
    Start-Sleep -Seconds 10
  }
  if ($ready) { Write-Host "`nLive: $url" -ForegroundColor Green }
  else { Write-Warning "The app did not report ready in 4 minutes. Check the logs: az webapp log tail -g $rg -n $Name" }
} finally {
  Pop-Location
  Remove-Item $publish -Recurse -Force -ErrorAction SilentlyContinue
  Remove-Item $zip -Force -ErrorAction SilentlyContinue
}
