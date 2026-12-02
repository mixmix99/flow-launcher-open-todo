# Package script for Flow.Launcher.Plugin.OpenTodo: zips the publish folder into the release asset.
# The zip holds the files at its root (plugin.json, the DLL, Images\), as Flow Launcher and its plugin manifest expect.

param(
    [ValidateSet('Release', 'Debug')]
    [string]$Configuration = 'Release',

    # Writes this version into the published plugin.json before zipping (CI passes the release version).
    [string]$Version = ''
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $ProjectRoot

$PluginName = 'Flow.Launcher.Plugin.OpenTodo'
$PublishPath = "$ProjectRoot\$PluginName\bin\$Configuration\win-x64\publish"
$PackagePath = "$ProjectRoot\$PluginName\bin\$PluginName.zip"

if (-not (Test-Path $PublishPath)) { Write-Host "Publish directory not found. Run Publish.ps1 first." -ForegroundColor Red; exit 1 }

if ($Version) {
    $pluginJson = Join-Path $PublishPath 'plugin.json'
    $content = Get-Content -Raw -Path $pluginJson
    $updated = [Regex]::Replace($content, '"Version"\s*:\s*"[^"]*"', '"Version": "' + $Version + '"')
    Set-Content -Path $pluginJson -Value $updated -Encoding utf8NoBOM -NoNewline
    Write-Host "plugin.json version set to $Version" -ForegroundColor Yellow
}

if (Test-Path $PackagePath) { Remove-Item $PackagePath -Force }
Compress-Archive -Path "$PublishPath\*" -DestinationPath $PackagePath -Force

Write-Host "Package created: $PackagePath" -ForegroundColor Green
