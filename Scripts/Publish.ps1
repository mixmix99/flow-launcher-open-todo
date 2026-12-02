# Publish script for Flow.Launcher.Plugin.OpenTodo.
# Outside CI the csproj target "PostPublish" also copies the output to %APPDATA%\FlowLauncher\Plugins\OpenTodo
# (close Flow Launcher first, or use -StopFlow, because Flow locks the loaded DLL).

param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Release',

    # Date version yy.Mdd.N (for example 26.1202.0); empty uses today with N = 0 (see the csproj).
    [string]$Version = '',

    # Stops a running Flow Launcher before publishing, so the local install can overwrite the plugin.
    [switch]$StopFlow
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $ProjectRoot

$PluginName = 'Flow.Launcher.Plugin.OpenTodo'
$Runtime = 'win-x64'
$OutputPath = "$ProjectRoot\$PluginName\bin\$Configuration\$Runtime\publish"
$versionArgs = @()
if ($Version) { $versionArgs += "-p:Version=$Version" }

if ($StopFlow) {
    Get-Process -Name 'Flow.Launcher' -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep -Milliseconds 500
}

if (Test-Path $OutputPath) { Remove-Item $OutputPath -Recurse -Force }

Write-Host "Publishing $PluginName ($Configuration) to $OutputPath..." -ForegroundColor Cyan
dotnet publish $PluginName -c $Configuration -r $Runtime --self-contained false -o $OutputPath @versionArgs
if ($LASTEXITCODE -ne 0) { Write-Host "Publish failed!" -ForegroundColor Red; exit 1 }

Write-Host "Publish completed: $OutputPath" -ForegroundColor Green
