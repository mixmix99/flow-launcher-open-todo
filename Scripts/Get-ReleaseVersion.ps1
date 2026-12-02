# Works out the next release version: yy.M.d of today (Europe/Berlin), plus .1, .2, ... when a release of that day exists.
# No leading zeros: Flow Launcher compares plugin versions as semver, where "26.12.02" is invalid.
# Prints the version; with -GitHubEnv it is also written as VERSION to $env:GITHUB_ENV.

param(
    [switch]$GitHubEnv
)

$ErrorActionPreference = 'Stop'

$zone = [TimeZoneInfo]::FindSystemTimeZoneById('W. Europe Standard Time')
$today = [TimeZoneInfo]::ConvertTimeFromUtc([DateTime]::UtcNow, $zone)
$base = '{0}.{1}.{2}' -f $today.ToString('yy'), $today.Month, $today.Day

git fetch --tags --force --quiet 2>$null
$existing = @(git tag --list "v$base" "v$base.*")

$version = $base
$counter = 0
while ($existing -contains "v$version") {
    $counter++
    $version = "$base.$counter"
}

if ($GitHubEnv) { "VERSION=$version" | Out-File -FilePath $env:GITHUB_ENV -Encoding utf8 -Append }
Write-Output $version
