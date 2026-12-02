# Works out the next release version: yy.Mdd.N of today (Europe/Berlin), for example 26.1202.0 for 2 December 2026.
# N starts at 0 and counts further releases on the same day (26.1202.1, 26.1202.2, ...).
# Why this shape: Flow Launcher compares plugin versions as semantic versions (exactly 3 numeric parts, no leading zeros)
# and falls back to a plain text comparison otherwise, which gets "26.12.9.1" vs "26.12.10" wrong. yy.Mdd.N is valid
# semver and sorts correctly across days, months and years (Mdd = month * 100 + day).
# Prints the version; with -GitHubEnv it is also written as VERSION to $env:GITHUB_ENV.

param(
    [switch]$GitHubEnv
)

$ErrorActionPreference = 'Stop'

$zone = [TimeZoneInfo]::FindSystemTimeZoneById('W. Europe Standard Time')
$today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone)
$base = '{0}.{1}' -f $today.ToString('yy'), ($today.Month * 100 + $today.Day)

git fetch --tags --force --quiet 2>$null
$counters = @(git tag --list "v$base.*" | ForEach-Object { if ($_ -match "^v$([Regex]::Escape($base))\.(\d+)$") { [int]$Matches[1] } })
$counter = if ($counters.Count -gt 0) { ($counters | Measure-Object -Maximum).Maximum + 1 } else { 0 }
$version = "$base.$counter"

if ($version -notmatch '^(0|[1-9]\d*)\.(0|[1-9]\d*)\.(0|[1-9]\d*)$') { throw "Version $version is not a valid semantic version" }

if ($GitHubEnv) { "VERSION=$version" | Out-File -FilePath $env:GITHUB_ENV -Encoding utf8 -Append }
Write-Output $version