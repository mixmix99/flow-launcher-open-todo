# Build script for Flow.Launcher.Plugin.OpenTodo: builds the solution (plugin and tests).

param(
    [ValidateSet('Debug', 'Release')]
    [string]$Configuration = 'Debug',

    # Date version yy.Mdd.N (for example 26.1202.0); empty uses today with N = 0 (see the csproj).
    [string]$Version = '',

    [switch]$Clean
)

$ErrorActionPreference = 'Stop'
$ProjectRoot = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location $ProjectRoot

$versionArgs = @()
if ($Version) { $versionArgs += "-p:Version=$Version" }

if ($Clean) {
    Write-Host "Cleaning ($Configuration)..." -ForegroundColor Yellow
    dotnet clean OpenTodo.sln -c $Configuration
    if ($LASTEXITCODE -ne 0) { exit 1 }
}

Write-Host "Building OpenTodo.sln ($Configuration)..." -ForegroundColor Cyan
dotnet build OpenTodo.sln -c $Configuration @versionArgs
if ($LASTEXITCODE -ne 0) { Write-Host "Build failed!" -ForegroundColor Red; exit 1 }

Write-Host "Build completed successfully!" -ForegroundColor Green
