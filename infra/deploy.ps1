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

# Runs a program and fails only if it exits with an error code. Windows PowerShell would otherwise treat any warning text a program
# prints (Vite and npm print some) as a crash.
function Invoke-Native([string] $Description, [scriptblock] $Command) {
  $old = $ErrorActionPreference
  $ErrorActionPreference = 'Continue'
  try { & $Command 2>&1 | ForEach-Object { Write-Host $_ } } finally { $ErrorActionPreference = $old }
  if ($LASTEXITCODE -ne 0) { throw "$Description failed (exit code $LASTEXITCODE)" }
}

Push-Location $repo
try {
  if (-not $SkipWebsite) {
    Step '[1/4] Building the website'
    if (-not (Test-Path node_modules)) { Invoke-Native 'npm ci' { npm ci } }
    Invoke-Native 'The website build' { npm run build:web }
  }

  Step '[2/4] Publishing the API (Release, Linux)'
  Invoke-Native 'dotnet publish' { dotnet publish backend/Lantern.Api --configuration Release --runtime linux-x64 --self-contained false --output $publish }
  if (-not (Test-Path (Join-Path $publish 'wwwroot/_shell.html'))) { throw 'The website is missing from the publish folder. Run without -SkipWebsite.' }

  Step '[3/4] Packing and uploading'
  Add-Type -AssemblyName System.IO.Compression
  Add-Type -AssemblyName System.IO.Compression.FileSystem
  if (Test-Path $zip) { Remove-Item $zip -Force }
  # Built entry by entry with "/" in the paths. Windows PowerShell's one-line zip writes "\" and the Linux web app would then
  # treat "wwwroot\assets\app.js" as one odd file name instead of a folder.
  $archive = [IO.Compression.ZipFile]::Open($zip, [IO.Compression.ZipArchiveMode]::Create)
  try {
    $root = (Resolve-Path $publish).Path.TrimEnd('\')
    foreach ($file in Get-ChildItem -Path $root -Recurse -File) {
      $entry = $file.FullName.Substring($root.Length).TrimStart('\') -replace '\\', '/'
      [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive, $file.FullName, $entry, [IO.Compression.CompressionLevel]::Optimal)
    }
  } finally { $archive.Dispose() }
  Invoke-Native 'az webapp deploy' { az webapp deploy -g $rg -n $Name --src-path $zip --type zip --only-show-errors }

  # The running app only looks for its website files when it starts, so restart it to pick up the new ones.
  az webapp restart -g $rg -n $Name --only-show-errors | Out-Null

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
